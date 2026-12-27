using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Common;
using HamyarGhasst.Application.Services;
using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;
using HamyarGhasst.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HamyarGhasst.IntegrationTests;

public sealed class HamyarGhasstApiFactory : WebApplicationFactory<Program>, IDisposable
{
    private readonly SqliteConnection _connection;

    public HamyarGhasstApiFactory()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "",
                ["Jwt:SigningKey"] = "INTEGRATION_TEST_SIGNING_KEY_AT_LEAST_32_CHARS_12345",
                ["BatabJamSms:UseFakeProvider"] = "true",
                ["Otp:Pepper"] = "integration-test-pepper",
                ["Otp:ResendCooldownSeconds"] = "0",
                ["Seed:EnableDemoData"] = "false"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<HamyarGhasstDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<HamyarGhasstDbContext>>();
            services.AddDbContext<HamyarGhasstDbContext>(options =>
                options.UseSqlite(_connection));

            var sp = services.BuildServiceProvider();
            using var scope = sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HamyarGhasstDbContext>();
            db.Database.EnsureCreated();
            var seeder = scope.ServiceProvider.GetRequiredService<DemoDataSeeder>();
            seeder.SeedAsync().GetAwaiter().GetResult();
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
            _connection.Dispose();
    }
}

public class EndToEndFlowTests : IClassFixture<HamyarGhasstApiFactory>
{
    private readonly HamyarGhasstApiFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public EndToEndFlowTests(HamyarGhasstApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task HealthEndpoint_ReturnsHealthy()
    {
        var client = _factory.CreateClient();
        var res = await client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Fact]
    public async Task FullExternalPurchaseFlow_WithIdempotencyOtpAndPayrollCompletion_WorksAtomically()
    {
        var client = _factory.CreateClient();

        // 1. Login as sysadmin & create a Merchant API key
        var adminToken = await LoginAsync(client, "sysadmin", "Demo@123456");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var merchantsRes = await client.GetFromJsonAsync<List<MerchantDto>>("/api/v1/merchants", JsonOptions);
        var merchant = Assert.Single(merchantsRes!, m => m.Code == "M-TECH");

        var createKeyRes = await client.PostAsJsonAsync("/api/v1/api-keys", new CreateApiKeyRequest(
            "POS Test Key",
            ApiKeyOwnerType.Merchant,
            merchant.Id,
            null,
            RateLimitPerMinute: 100));
        createKeyRes.EnsureSuccessStatusCode();
        var createdKey = await createKeyRes.Content.ReadFromJsonAsync<ApiKeyCreatedDto>(JsonOptions);
        Assert.NotNull(createdKey);

        // 2. Call external inquiry with X-Client-Id & X-Api-Key
        var extClient = _factory.CreateClient();
        extClient.DefaultRequestHeaders.Add("X-Client-Id", createdKey!.Key.ClientId);
        extClient.DefaultRequestHeaders.Add("X-Api-Key", createdKey.RawApiKey);

        var inquiryRes = await extClient.PostAsJsonAsync("/api/v1/external/inquiry", new ExternalInquiryRequest("0013542419"));
        inquiryRes.EnsureSuccessStatusCode();
        var inquiry = await inquiryRes.Content.ReadFromJsonAsync<ExternalInquiryResponse>(JsonOptions);
        Assert.True(inquiry!.Eligible);
        Assert.Equal(100_000_000m, inquiry.AvailableCredit);

        // 3. Request OTP with Idempotency-Key
        var idempKey = "TEST-IDEM-" + Guid.NewGuid().ToString("N");
        var reqMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/external/purchase/request-otp")
        {
            Content = JsonContent.Create(new PurchaseRequestOtpRequest("0013542419", "ORG-TEH", "INV-9001", 10_000_000m, 4))
        };
        reqMsg.Headers.Add("Idempotency-Key", idempKey);

        var otpRes = await extClient.SendAsync(reqMsg);
        otpRes.EnsureSuccessStatusCode();
        var otpPayload = await otpRes.Content.ReadFromJsonAsync<PurchaseRequestOtpResponse>(JsonOptions);
        Assert.NotNull(otpPayload);

        // 4. Reusing same idempotency key with different amount must return 409 Conflict
        var conflictMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/external/purchase/request-otp")
        {
            Content = JsonContent.Create(new PurchaseRequestOtpRequest("0013542419", "ORG-TEH", "INV-9001", 12_000_000m, 4))
        };
        conflictMsg.Headers.Add("Idempotency-Key", idempKey);
        var conflictRes = await extClient.SendAsync(conflictMsg);
        Assert.Equal(HttpStatusCode.Conflict, conflictRes.StatusCode);

        // 5. Wrong OTP fails and decrements attempts
        var wrongConfirm = await extClient.PostAsJsonAsync("/api/v1/external/purchase/confirm",
            new PurchaseConfirmRequest(otpPayload!.OrderId, otpPayload.ChallengeId, "000000", "INV-9001", 10_000_000m));
        Assert.Equal(HttpStatusCode.BadRequest, wrongConfirm.StatusCode);

        // 6. Retrieve OTP from FakeSmsInbox and confirm purchase atomically
        var inbox = _factory.Services.GetRequiredService<IFakeSmsInbox>();
        var sms = inbox.GetLatestForMobile("09123456789");
        Assert.NotNull(sms);
        var actualOtp = sms!.Parameters["code"];

        var confirmRes = await extClient.PostAsJsonAsync("/api/v1/external/purchase/confirm",
            new PurchaseConfirmRequest(otpPayload.OrderId, otpPayload.ChallengeId, actualOtp, "INV-9001", 10_000_000m));
        confirmRes.EnsureSuccessStatusCode();
        var confirmed = await confirmRes.Content.ReadFromJsonAsync<PurchaseConfirmResponse>(JsonOptions);
        Assert.Equal(InstallmentOrderStatus.Approved, confirmed!.Status);
        Assert.Equal(4, confirmed.Schedules.Count);
        Assert.Equal(10_000_000m, confirmed.Schedules.Sum(s => s.Amount));

        // 7. Available credit decreased from 100M to 90M
        var postInquiry = await (await extClient.PostAsJsonAsync("/api/v1/external/inquiry", new ExternalInquiryRequest("0013542419")))
            .Content.ReadFromJsonAsync<ExternalInquiryResponse>(JsonOptions);
        Assert.Equal(90_000_000m, postInquiry!.AvailableCredit);

        // 8. External reports summary reflects merchant orders
        var extSummary = await extClient.GetFromJsonAsync<ExternalReportSummaryDto>("/api/v1/external/reports/summary", JsonOptions);
        Assert.True(extSummary!.ApprovedOrdersCount >= 1);

        // 9. Finance1 records payroll deductions for all 4 installments -> Order becomes Completed
        var finClient = _factory.CreateClient();
        var fin1Token = await LoginAsync(finClient, "finance1", "Demo@123456");
        finClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", fin1Token);

        foreach (var sched in confirmed.Schedules)
        {
            var payRes = await finClient.PostAsJsonAsync("/api/v1/installments/payroll-deduction",
                new RecordPayrollDeductionRequest(sched.Id, PayrollDeductionResult.Succeeded, sched.Amount, "PAY-TEST", "کسر شد"));
            payRes.EnsureSuccessStatusCode();
        }

        // Credit is freed back to 100M
        var finalInquiry = await (await extClient.PostAsJsonAsync("/api/v1/external/inquiry", new ExternalInquiryRequest("0013542419")))
            .Content.ReadFromJsonAsync<ExternalInquiryResponse>(JsonOptions);
        Assert.Equal(100_000_000m, finalInquiry!.AvailableCredit);
    }

    [Fact]
    public async Task MultiTenantIsolation_BlocksCrossOrganizationAccessAndUnauthorizedExports()
    {
        var client = _factory.CreateClient();

        // Get org1 ID as sysadmin
        var adminToken = await LoginAsync(client, "sysadmin", "Demo@123456");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var orgs = await client.GetFromJsonAsync<List<OrganizationDto>>("/api/v1/organizations", JsonOptions);
        var org1 = orgs!.First(o => o.Code == "ORG-TEH");
        var org1Installments = await client.GetFromJsonAsync<PagedResult<InstallmentReportItemDto>>($"/api/v1/installments?organizationId={org1.Id}", JsonOptions);
        Assert.NotEmpty(org1Installments!.Items);
        var targetScheduleId = org1Installments.Items[0].ScheduleId;

        // Login as finance2 (ORG-ISF)
        var fin2Client = _factory.CreateClient();
        var fin2Token = await LoginAsync(fin2Client, "finance2", "Demo@123456");
        fin2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", fin2Token);

        // Cross-tenant query explicitly requesting org1 -> 403
        var crossEmpRes = await fin2Client.GetAsync($"/api/v1/organizations/employees?organizationId={org1.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, crossEmpRes.StatusCode);

        // Unfiltered installments for finance2 -> only ORG-ISF rows (0 rows from ORG-TEH)
        var fin2Installments = await fin2Client.GetFromJsonAsync<PagedResult<InstallmentReportItemDto>>("/api/v1/installments", JsonOptions);
        Assert.DoesNotContain(fin2Installments!.Items, x => x.OrganizationId == org1.Id);

        // Cross-tenant payroll mutation -> 403
        var crossPayroll = await fin2Client.PostAsJsonAsync("/api/v1/installments/payroll-deduction",
            new RecordPayrollDeductionRequest(targetScheduleId, PayrollDeductionResult.Succeeded, 1_000_000m, "HACK", "test"));
        Assert.Equal(HttpStatusCode.Forbidden, crossPayroll.StatusCode);

        // Employee role cannot access org employees or CSV export, but can access own dashboard
        var empClient = _factory.CreateClient();
        var empToken = await LoginAsync(empClient, "emp1", "Demo@123456");
        empClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);

        Assert.Equal(HttpStatusCode.Forbidden, (await empClient.GetAsync("/api/v1/organizations/employees")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await empClient.GetAsync("/api/v1/installments/export-csv")).StatusCode);

        var empDash = await empClient.GetFromJsonAsync<EmployeeDashboardDto>("/api/v1/employee/dashboard", JsonOptions);
        Assert.Equal("P-1001", empDash!.EmployeeCode);
    }

    [Fact]
    public async Task ExternalApiKey_EnforcesRevocationAndRateLimiting()
    {
        var client = _factory.CreateClient();
        var adminToken = await LoginAsync(client, "sysadmin", "Demo@123456");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var merchants = await client.GetFromJsonAsync<List<MerchantDto>>("/api/v1/merchants", JsonOptions);
        var m2 = merchants!.First(m => m.Code == "M-HOME");

        var createdKey = await (await client.PostAsJsonAsync("/api/v1/api-keys", new CreateApiKeyRequest(
            "RateLimited Key",
            ApiKeyOwnerType.Merchant,
            m2.Id,
            null,
            RateLimitPerMinute: 2))).Content.ReadFromJsonAsync<ApiKeyCreatedDto>(JsonOptions);

        var ext = _factory.CreateClient();
        ext.DefaultRequestHeaders.Add("X-Client-Id", createdKey!.Key.ClientId);
        ext.DefaultRequestHeaders.Add("X-Api-Key", createdKey.RawApiKey);

        Assert.Equal(HttpStatusCode.OK, (await ext.GetAsync("/api/v1/external/reports/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ext.GetAsync("/api/v1/external/reports/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await ext.GetAsync("/api/v1/external/reports/summary")).StatusCode);

        // Revoke key -> subsequent calls fail with 401
        var revokeRes = await client.PostAsync($"/api/v1/api-keys/{createdKey.Key.Id}/revoke", null);
        revokeRes.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await ext.GetAsync("/api/v1/external/reports/summary")).StatusCode);
    }

    [Fact]
    public async Task SmsFailure_RollsBackOrderAndDoesNotLockCredit()
    {
        using var failingFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                services.AddScoped<ISmsService, FailingSmsService>();
            });
        });

        var client = failingFactory.CreateClient();
        var adminToken = await LoginAsync(client, "sysadmin", "Demo@123456");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

        var merchants = await client.GetFromJsonAsync<List<MerchantDto>>("/api/v1/merchants", JsonOptions);
        var m1 = merchants!.First(m => m.Code == "M-TECH");
        var createdKey = await (await client.PostAsJsonAsync("/api/v1/api-keys", new CreateApiKeyRequest(
            "SMS Fail Test Key",
            ApiKeyOwnerType.Merchant,
            m1.Id,
            null))).Content.ReadFromJsonAsync<ApiKeyCreatedDto>(JsonOptions);

        var ext = failingFactory.CreateClient();
        ext.DefaultRequestHeaders.Add("X-Client-Id", createdKey!.Key.ClientId);
        ext.DefaultRequestHeaders.Add("X-Api-Key", createdKey.RawApiKey);

        var idempKey = "SMS-FAIL-" + Guid.NewGuid().ToString("N");
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/external/purchase/request-otp")
        {
            Content = JsonContent.Create(new PurchaseRequestOtpRequest("0076543218", "ORG-TEH", "INV-FAIL-1", 5_000_000m, 2))
        };
        req.Headers.Add("Idempotency-Key", idempKey);

        var otpRes = await ext.SendAsync(req);
        Assert.Equal(HttpStatusCode.BadGateway, otpRes.StatusCode);

        // Credit for 0076543218 (limit 80M) remains 100% intact
        var inquiry = await (await ext.PostAsJsonAsync("/api/v1/external/inquiry", new ExternalInquiryRequest("0076543218")))
            .Content.ReadFromJsonAsync<ExternalInquiryResponse>(JsonOptions);
        Assert.Equal(80_000_000m, inquiry!.AvailableCredit);
    }

    [Fact]
    public async Task MerchantOrganizationBalancesAndStaffLogin_EnforceScopeAndAllowStoreUsers()
    {
        var m1Client = _factory.CreateClient();
        var m1Token = await LoginAsync(m1Client, "merchant1", "Demo@123456");
        m1Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m1Token);

        // Merchant1 sees balances per organization (ORG-TEH & ORG-ISF)
        var balances = await m1Client.GetFromJsonAsync<List<MerchantOrganizationBalanceDto>>("/api/v1/merchant/organization-balances", JsonOptions);
        Assert.NotNull(balances);
        Assert.Contains(balances!, b => b.OrganizationCode == "ORG-TEH" && b.RemainingBalance >= 20_000_000m);
        Assert.Contains(balances!, b => b.OrganizationCode == "ORG-ISF" && b.RemainingBalance >= 18_000_000m);

        // Merchant1 creates a new store staff user
        var staffRes = await m1Client.PostAsJsonAsync("/api/v1/users", new CreateUserAccountRequest(
            "merchant1_cashier",
            "cashier@ava-demo.local",
            "صندوقدار فروشگاه آوا",
            "09120009988",
            "Staff@12345",
            UserRole.Merchant,
            null,
            null,
            null));
        staffRes.EnsureSuccessStatusCode();

        // Store staff can immediately log in and view organization balances
        var staffClient = _factory.CreateClient();
        var staffToken = await LoginAsync(staffClient, "merchant1_cashier", "Staff@12345");
        staffClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", staffToken);
        var staffBalances = await staffClient.GetFromJsonAsync<List<MerchantOrganizationBalanceDto>>("/api/v1/merchant/organization-balances", JsonOptions);
        Assert.Equal(balances!.Count, staffBalances!.Count);

        // Merchant cannot create SystemAdmin
        var forbiddenCreate = await m1Client.PostAsJsonAsync("/api/v1/users", new CreateUserAccountRequest(
            "eviladmin", "e@x.local", "Hacker", "09120009977", "Pass@12345", UserRole.SystemAdmin, null, null, null));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenCreate.StatusCode);

        // Merchant2 does not see Merchant1's organization balances
        var m2Client = _factory.CreateClient();
        var m2Token = await LoginAsync(m2Client, "merchant2", "Demo@123456");
        m2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", m2Token);
        var m2Balances = await m2Client.GetFromJsonAsync<List<MerchantOrganizationBalanceDto>>("/api/v1/merchant/organization-balances", JsonOptions);
        Assert.Empty(m2Balances!);

        // Seeded emp2 can log in directly
        var emp2Client = _factory.CreateClient();
        var emp2Token = await LoginAsync(emp2Client, "emp2", "Demo@123456");
        emp2Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", emp2Token);
        var emp2Dash = await emp2Client.GetFromJsonAsync<EmployeeDashboardDto>("/api/v1/employee/dashboard", JsonOptions);
        Assert.Equal("P-1002", emp2Dash!.EmployeeCode);
    }

    [Fact]
    public async Task SetupEndpoints_LockMutationsWhenSystemAdminAlreadyExists()
    {
        var anon = _factory.CreateClient();
        var status = await anon.GetFromJsonAsync<SetupStatusDto>("/api/v1/setup/status", JsonOptions);
        Assert.NotNull(status);
        Assert.True(status!.IsInitialized);

        var lockedTest = await anon.PostAsJsonAsync("/api/v1/setup/test-db",
            new TestDatabaseConnectionRequest(".\\MILAD", "HamyarGhasstDb", true, null, null));
        Assert.Equal(HttpStatusCode.Forbidden, lockedTest.StatusCode);
    }

    private sealed class FailingSmsService : ISmsService
    {
        public Task<SmsSendResult> SendPurchaseOtpAsync(SmsSendOtpRequest request, CancellationToken cancellationToken = default)
            => Task.FromResult(new SmsSendResult(false, 99, null, "SMS_PROVIDER_REJECTED", "درگاه پیامک خطا داد."));
    }

    private static async Task<string> LoginAsync(HttpClient client, string username, string password)
    {
        var res = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(username, password));
        res.EnsureSuccessStatusCode();
        var login = await res.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions);
        return login!.AccessToken;
    }
}

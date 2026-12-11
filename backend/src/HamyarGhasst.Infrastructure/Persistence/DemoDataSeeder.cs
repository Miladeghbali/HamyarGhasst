using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Options;
using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HamyarGhasst.Infrastructure.Persistence;

public sealed class DemoDataSeeder
{
    private readonly HamyarGhasstDbContext _db;
    private readonly IPasswordHashingService _passwordHasher;
    private readonly ISecretCryptoService _crypto;
    private readonly InstallmentPolicyOptions _policy;
    private readonly ILogger<DemoDataSeeder> _logger;

    public DemoDataSeeder(
        HamyarGhasstDbContext db,
        IPasswordHashingService passwordHasher,
        ISecretCryptoService crypto,
        IOptions<InstallmentPolicyOptions> policy,
        ILogger<DemoDataSeeder> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _crypto = crypto;
        _policy = policy.Value;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (await _db.Organizations.IgnoreQueryFilters().AnyAsync(cancellationToken))
            return;

        var now = DateTimeOffset.UtcNow;

        // 1. Organizations
        var org1 = new Organization("ORG-TEH", "شرکت نمونه فناوری پارس", "14001234562", "02188001122", "تهران، خیابان ولیعصر");
        var org2 = new Organization("ORG-ISF", "گروه صنعتی سپهر نمونه", "10101234565", "03133004455", "اصفهان، شهرک صنعتی");
        _db.Organizations.AddRange(org1, org2);

        // 2. Units & Positions
        var unit1A = new OrganizationUnit(org1.Id, "IT", "فناوری اطلاعات");
        var unit1B = new OrganizationUnit(org1.Id, "FIN", "امور مالی و اداری");
        var unit2A = new OrganizationUnit(org2.Id, "OPS", "عملیات و تولید");
        _db.OrganizationUnits.AddRange(unit1A, unit1B, unit2A);

        var posSenior = new JobPosition(org1.Id, "SNR", "کارشناس ارشد", 120_000_000m, _policy.Currency);
        var posSpecialist = new JobPosition(org1.Id, "SPC", "کارشناس", 80_000_000m, _policy.Currency);
        var posOrg2 = new JobPosition(org2.Id, "ENG", "مهندس", 100_000_000m, _policy.Currency);
        _db.JobPositions.AddRange(posSenior, posSpecialist, posOrg2);

        // 3. Employees
        var emp1 = new Employee(org1.Id, unit1A.Id, posSenior.Id, "P-1001", "سارا محمدی", "0013542419", "09123456789", 120_000_000m, _policy.Currency);
        var emp2 = new Employee(org1.Id, unit1B.Id, posSpecialist.Id, "P-1002", "رضا کریمی", "0076543218", "09129876543", 80_000_000m, _policy.Currency);
        var emp3 = new Employee(org2.Id, unit2A.Id, posOrg2.Id, "S-2001", "مهدی حسینی", "0054321980", "09131112233", 100_000_000m, _policy.Currency);
        _db.Employees.AddRange(emp1, emp2, emp3);

        // 4. Merchants
        var merchant1 = new Merchant("M-TECH", "فروشگاه کالای دیجیتال آوا (نمونه)", "0451234561", "آوا دیجیتال", "لوازم دیجیتال", "IR820540102680020817909002", "02188990011");
        var merchant2 = new Merchant("M-HOME", "فروشگاه لوازم خانگی مهر (نمونه)", "0010537260", "مهر هوم", "لوازم خانگی", "IR120170000000100324200001", "02144556677");
        _db.Merchants.AddRange(merchant1, merchant2);

        // 5. Users across all 5 roles (Demo-only password, non-production)
        const string demoDevPass = "Demo@123456";
        var users = new[]
        {
            CreateUser("sysadmin", "sysadmin@hamyarghasst.local", "مدیر کل سامانه", "09120000001", demoDevPass, UserRole.SystemAdmin),
            CreateUser("orgadmin1", "orgadmin1@pars-demo.local", "نماینده سازمان پارس", "09120000002", demoDevPass, UserRole.OrganizationAdmin, orgId: org1.Id),
            CreateUser("finance1", "finance1@pars-demo.local", "مسئول مالی سازمان پارس", "09120000003", demoDevPass, UserRole.OrganizationFinance, orgId: org1.Id),
            CreateUser("finance2", "finance2@sepehr-demo.local", "مسئول مالی سپهر", "09130000003", demoDevPass, UserRole.OrganizationFinance, orgId: org2.Id),
            CreateUser("merchant1", "merchant1@ava-demo.local", "مدیر فروشگاه آوا", "09120000004", demoDevPass, UserRole.Merchant, merchantId: merchant1.Id),
            CreateUser("emp1", "sara@pars-demo.local", "سارا محمدی", "09123456789", demoDevPass, UserRole.Employee, orgId: org1.Id, employeeId: emp1.Id)
        };
        _db.Users.AddRange(users);

        // 6. Sample approved installment order for emp1 (3 installments, 1st deducted from payroll)
        var order1 = new InstallmentOrder(
            "HG-DEMO-10001",
            "SEED-IDEM-001",
            org1.Id,
            emp1.Id,
            merchant1.Id,
            "INV-DEMO-501",
            30_000_000m,
            3,
            _policy.Currency);

        var entries = InstallmentCalculator.GenerateSchedule(
            30_000_000m,
            3,
            now.AddMonths(-1),
            _policy.RoundingUnit,
            _policy.RemainderMode,
            _policy.DueDayOfMonth);

        var schedules = entries.Select(e =>
            new InstallmentSchedule(order1.Id, e.InstallmentNumber, e.DueDateUtc, e.Amount, _policy.Currency)).ToList();
        order1.Approve(schedules, now.AddMonths(-1));

        // Mark 1st installment as deducted from payroll so finance & employee dashboards have realistic state
        var firstSchedule = schedules[0];
        firstSchedule.RecordPayrollResult(
            PayrollDeductionResult.Succeeded,
            firstSchedule.Amount,
            "PAY-1405-08",
            "کسر موفق از لیست حقوق نمونه",
            users[2].Id,
            now.AddDays(-5));

        _db.InstallmentOrders.Add(order1);
        _db.PayrollDeductionRecords.Add(new PayrollDeductionRecord(
            org1.Id,
            firstSchedule.Id,
            now.AddDays(-5).Year,
            now.AddDays(-5).Month,
            PayrollDeductionResult.Succeeded,
            firstSchedule.Amount,
            "PAY-1405-08",
            "داده آزمایشی اولیه",
            users[2].Id,
            now.AddDays(-5)));

        // 7. Create a deterministic non-production API key ONLY hashed in DB?
        // Better: generate a random API key in dev seeder or don't hardcode raw keys;
        // admin can generate/rotate keys via UI/API at any time. Let's create a disabled/dev-only key via crypto!
        var (clientId, _, keyPrefix, keyHash) = _crypto.GenerateApiKeyPair();
        _db.ApiAccessKeys.Add(new ApiAccessKey(
            "کلید نمونه فروشگاه آوا (نیاز به چرخش در پنل)",
            clientId,
            keyHash,
            keyPrefix,
            ApiKeyOwnerType.Merchant,
            merchant1.Id,
            allowedIpCidrs: null,
            rateLimitPerMinute: 120,
            expiresAtUtc: now.AddYears(1)));

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Demo seed data created successfully for HamyarGhasst.");
    }

    private User CreateUser(
        string username,
        string email,
        string fullName,
        string mobile,
        string password,
        UserRole role,
        Guid? orgId = null,
        Guid? merchantId = null,
        Guid? employeeId = null)
    {
        var temp = new User(username, email, fullName, mobile, "PENDING_HASH", role, orgId, merchantId, employeeId);
        temp.UpdatePasswordHash(_passwordHasher.HashPassword(temp, password));
        return temp;
    }
}

using System.Net;
using System.Text;
using System.Text.Json;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Options;
using HamyarGhasst.Infrastructure.Security;
using HamyarGhasst.Infrastructure.Sms;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HamyarGhasst.UnitTests;

public class SecurityAndSmsTests
{
    [Fact]
    public void SecretCryptoService_OtpHashAndVerify_IsConstantTimeAndChallengeScoped()
    {
        var crypto = new SecretCryptoService(Options.Create(new OtpOptions { Pepper = "test-pepper-123" }));
        var challenge1 = Guid.NewGuid();
        var challenge2 = Guid.NewGuid();

        var code = crypto.GenerateNumericOtp(6);
        Assert.Equal(6, code.Length);
        Assert.True(code.All(char.IsDigit));

        var hash = crypto.HashOtp(code, challenge1);
        Assert.NotEqual(code, hash);
        Assert.True(crypto.VerifyOtp(code, challenge1, hash));
        Assert.False(crypto.VerifyOtp(code, challenge2, hash));
        Assert.False(crypto.VerifyOtp("000000", challenge1, hash));
    }

    [Fact]
    public void SecretCryptoService_ApiKeyGenerationAndVerification_Works()
    {
        var crypto = new SecretCryptoService(Options.Create(new OtpOptions { Pepper = "test-pepper" }));
        var (clientId, rawKey, prefix, hash) = crypto.GenerateApiKeyPair();

        Assert.StartsWith("hg_cli_", clientId);
        Assert.StartsWith("hg_sec_", rawKey);
        Assert.StartsWith(prefix, rawKey);
        Assert.NotEqual(rawKey, hash);
        Assert.True(crypto.VerifyApiKey(rawKey, hash));
        Assert.False(crypto.VerifyApiKey(rawKey + "x", hash));
    }

    [Theory]
    [InlineData(null, "192.168.1.5", true)]
    [InlineData("192.168.1.5", "192.168.1.5", true)]
    [InlineData("192.168.1.0/24", "192.168.1.42", true)]
    [InlineData("192.168.1.0/24", "10.0.0.1", false)]
    [InlineData("10.0.0.1, 172.16.0.0/16", "172.16.5.9", true)]
    public void IpAllowlistEvaluator_EvaluatesSingleIpsAndCidrs(string? allowlist, string remoteIp, bool expected)
    {
        var ip = IPAddress.Parse(remoteIp);
        Assert.Equal(expected, IpAllowlistEvaluator.IsAllowed(allowlist, ip));
    }

    [Fact]
    public async Task BatabJamSmsService_SucceedsOnlyWhenStatusCodeIs32()
    {
        string? capturedBody = null;
        string? capturedAuth = null;

        var handler = new StubHttpMessageHandler((req, _) =>
        {
            capturedAuth = req.Headers.TryGetValues("Authorization", out var vals) ? vals.FirstOrDefault() : null;
            capturedBody = req.Content is not null ? req.Content.ReadAsStringAsync().GetAwaiter().GetResult() : null;
            var json = JsonSerializer.Serialize(new { statusCode = 32, messageId = "MSG-123" });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("https://sms.example.invalid/api/") };
        var opts = Options.Create(new BatabJamSmsOptions
        {
            BaseUrl = "https://sms.example.invalid/api/",
            ApiToken = "secret-token",
            SenderNumber = "30001234",
            PurchaseOtpTemplateId = "TPL-99",
            SuccessStatusCode = 32
        });

        var service = new BatabJamSmsService(client, opts, NullLogger<BatabJamSmsService>.Instance);
        var res = await service.SendPurchaseOtpAsync(new SmsSendOtpRequest("09123456789", new Dictionary<string, string> { ["code"] = "123456" }, "CORR-1"));

        Assert.True(res.IsSuccess);
        Assert.Equal(32, res.ProviderStatusCode);
        Assert.Equal("MSG-123", res.MessageId);
        Assert.Equal("Bearer secret-token", capturedAuth);
        Assert.Contains("\"otpId\":\"TPL-99\"", capturedBody);
        Assert.Contains("\"senderNumber\":\"30001234\"", capturedBody);
        Assert.Contains("\"09123456789\"", capturedBody);
    }

    [Fact]
    public async Task BatabJamSmsService_Http200WithNon32StatusCode_IsRejected()
    {
        var handler = new StubHttpMessageHandler((_, _) =>
        {
            var json = JsonSerializer.Serialize(new { statusCode = 14, message = "Invalid template" });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });
        });

        var client = new HttpClient(handler) { BaseAddress = new Uri("https://sms.example.invalid/api/") };
        var opts = Options.Create(new BatabJamSmsOptions
        {
            BaseUrl = "https://sms.example.invalid/api/",
            ApiToken = "secret-token",
            SenderNumber = "30001234",
            PurchaseOtpTemplateId = "TPL-99",
            SuccessStatusCode = 32
        });

        var service = new BatabJamSmsService(client, opts, NullLogger<BatabJamSmsService>.Instance);
        var res = await service.SendPurchaseOtpAsync(new SmsSendOtpRequest("09123456789", new Dictionary<string, string> { ["code"] = "123456" }, "CORR-2"));

        Assert.False(res.IsSuccess);
        Assert.Equal(14, res.ProviderStatusCode);
        Assert.Equal("SMS_PROVIDER_REJECTED", res.ErrorCode);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;
        public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) => _handler = handler;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => _handler(request, cancellationToken);
    }
}

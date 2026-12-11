using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.Application.Options;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "HamyarGhasst.Api";
    public string Audience { get; set; } = "HamyarGhasst.Clients";
    public string SigningKey { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 60;
}

public sealed class BatabJamSmsOptions
{
    public const string SectionName = "BatabJamSms";
    public bool UseFakeProvider { get; set; }
    public string BaseUrl { get; set; } = string.Empty;
    public string SendOtpEndpoint { get; set; } = "SendOtp/Messages";
    public string AuthHeaderName { get; set; } = "Authorization";
    public string AuthHeaderScheme { get; set; } = "Bearer";
    public string ApiToken { get; set; } = string.Empty;
    public string SenderNumber { get; set; } = string.Empty;
    public string PurchaseOtpTemplateId { get; set; } = string.Empty;
    public int SuccessStatusCode { get; set; } = 32;
    public int TimeoutSeconds { get; set; } = 15;
}

public sealed class OtpOptions
{
    public const string SectionName = "Otp";
    public int TtlSeconds { get; set; } = 120;
    public int MaxAttempts { get; set; } = 5;
    public int ResendCooldownSeconds { get; set; } = 60;
    public int CodeLength { get; set; } = 6;
    public string Pepper { get; set; } = string.Empty;
}

public sealed class InstallmentPolicyOptions
{
    public const string SectionName = "InstallmentPolicy";
    public string Currency { get; set; } = "IRR";
    public decimal MinAmount { get; set; } = 1_000_000m;
    public decimal MaxAmount { get; set; } = 2_000_000_000m;
    public int MinInstallments { get; set; } = 2;
    public int MaxInstallments { get; set; } = 24;
    public decimal RoundingUnit { get; set; } = 1_000m;
    public RemainderAllocationMode RemainderMode { get; set; } = RemainderAllocationMode.AddToLastInstallment;
    public int DueDayOfMonth { get; set; } = 1;
}

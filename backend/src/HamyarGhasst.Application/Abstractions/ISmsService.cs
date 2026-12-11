namespace HamyarGhasst.Application.Abstractions;

public sealed record SmsSendOtpRequest(
    string RecipientMobile,
    IReadOnlyDictionary<string, string> Parameters,
    string CorrelationId);

public sealed record SmsSendResult(
    bool IsSuccess,
    int? ProviderStatusCode,
    string? MessageId,
    string? ErrorCode,
    string? ErrorMessage);

public interface ISmsService
{
    Task<SmsSendResult> SendPurchaseOtpAsync(SmsSendOtpRequest request, CancellationToken cancellationToken = default);
}

public sealed record FakeSmsMessage(
    string RecipientMobile,
    IReadOnlyDictionary<string, string> Parameters,
    string CorrelationId,
    DateTimeOffset SentAtUtc);

/// <summary>
/// Development/Test-only inbox for inspecting OTPs sent via FakeSmsService without logging secrets.
/// </summary>
public interface IFakeSmsInbox
{
    void Record(FakeSmsMessage message);
    FakeSmsMessage? GetLatestForMobile(string normalizedMobile);
    IReadOnlyList<FakeSmsMessage> GetAll();
}

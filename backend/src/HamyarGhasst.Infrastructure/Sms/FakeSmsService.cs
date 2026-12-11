using System.Collections.Concurrent;
using HamyarGhasst.Application.Abstractions;
using Microsoft.Extensions.Logging;

namespace HamyarGhasst.Infrastructure.Sms;

public sealed class InMemoryFakeSmsInbox : IFakeSmsInbox
{
    private readonly ConcurrentQueue<FakeSmsMessage> _messages = new();

    public void Record(FakeSmsMessage message)
    {
        _messages.Enqueue(message);
        while (_messages.Count > 500 && _messages.TryDequeue(out _)) { }
    }

    public FakeSmsMessage? GetLatestForMobile(string normalizedMobile)
        => _messages.LastOrDefault(m => m.RecipientMobile == normalizedMobile);

    public IReadOnlyList<FakeSmsMessage> GetAll() => _messages.ToArray();
}

/// <summary>
/// Non-production SMS provider that records OTP dispatches in memory without logging secrets.
/// </summary>
public sealed class FakeSmsService : ISmsService
{
    private readonly IFakeSmsInbox _inbox;
    private readonly ILogger<FakeSmsService> _logger;

    public FakeSmsService(IFakeSmsInbox inbox, ILogger<FakeSmsService> logger)
    {
        _inbox = inbox;
        _logger = logger;
    }

    public Task<SmsSendResult> SendPurchaseOtpAsync(SmsSendOtpRequest request, CancellationToken cancellationToken = default)
    {
        var messageId = "FAKE-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        _inbox.Record(new FakeSmsMessage(
            request.RecipientMobile,
            new Dictionary<string, string>(request.Parameters),
            request.CorrelationId,
            DateTimeOffset.UtcNow));

        // Intentionally never log OTP code or parameters.
        _logger.LogInformation(
            "FakeSmsService recorded OTP dispatch. MessageId={MessageId}, CorrelationId={CorrelationId}",
            messageId,
            request.CorrelationId);

        return Task.FromResult(new SmsSendResult(true, 32, messageId, null, null));
    }
}

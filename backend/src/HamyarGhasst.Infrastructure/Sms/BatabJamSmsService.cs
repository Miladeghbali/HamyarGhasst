using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HamyarGhasst.Infrastructure.Sms;

/// <summary>
/// BatabJam SMS provider implementation.
/// Note: Endpoint path (SendOtp/Messages), request fields (otpId, parameters, senderNumber, recipientNumbers),
/// and business success code (statusCode == 32) follow the provided documentation.
/// BaseUrl, auth header name/scheme, and exact token format are configurable until confirmed by BatabJam.
/// </summary>
public sealed class BatabJamSmsService : ISmsService
{
    private readonly HttpClient _httpClient;
    private readonly BatabJamSmsOptions _options;
    private readonly ILogger<BatabJamSmsService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public BatabJamSmsService(
        HttpClient httpClient,
        IOptions<BatabJamSmsOptions> options,
        ILogger<BatabJamSmsService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<SmsSendResult> SendPurchaseOtpAsync(SmsSendOtpRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.BaseUrl) ||
            string.IsNullOrWhiteSpace(_options.ApiToken) ||
            string.IsNullOrWhiteSpace(_options.SenderNumber) ||
            string.IsNullOrWhiteSpace(_options.PurchaseOtpTemplateId))
        {
            _logger.LogWarning("BatabJam SMS configuration is incomplete. CorrelationId={CorrelationId}", request.CorrelationId);
            return new SmsSendResult(false, null, null, "SMS_CONFIG_MISSING", "پیکربندی سرویس پیامک کامل نیست.");
        }

        var endpoint = string.IsNullOrWhiteSpace(_options.SendOtpEndpoint)
            ? "SendOtp/Messages"
            : _options.SendOtpEndpoint.TrimStart('/');

        var payload = new BatabJamSendOtpPayload(
            _options.PurchaseOtpTemplateId,
            request.Parameters,
            _options.SenderNumber,
            [request.RecipientMobile]);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(payload, options: JsonOptions)
        };

        var headerName = string.IsNullOrWhiteSpace(_options.AuthHeaderName) ? "Authorization" : _options.AuthHeaderName.Trim();
        if (!string.IsNullOrWhiteSpace(_options.AuthHeaderScheme))
        {
            httpRequest.Headers.TryAddWithoutValidation(headerName, $"{_options.AuthHeaderScheme.Trim()} {_options.ApiToken}");
        }
        else
        {
            httpRequest.Headers.TryAddWithoutValidation(headerName, _options.ApiToken);
        }

        try
        {
            using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
            var rawBody = await response.Content.ReadAsStringAsync(cancellationToken);

            BatabJamSendOtpResponse? parsed = null;
            if (!string.IsNullOrWhiteSpace(rawBody))
            {
                try
                {
                    parsed = JsonSerializer.Deserialize<BatabJamSendOtpResponse>(rawBody, JsonOptions);
                }
                catch (JsonException)
                {
                    // Handled below via parsed == null
                }
            }

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "BatabJam SMS HTTP failure. HttpStatus={HttpStatus}, ProviderStatusCode={ProviderStatusCode}, CorrelationId={CorrelationId}",
                    (int)response.StatusCode,
                    parsed?.StatusCode,
                    request.CorrelationId);

                return new SmsSendResult(
                    false,
                    parsed?.StatusCode,
                    parsed?.MessageId,
                    "SMS_HTTP_ERROR",
                    "ارسال پیامک تأیید با خطای درگاه مواجه شد.");
            }

            // Business success strictly requires statusCode == 32 (configurable SuccessStatusCode).
            if (parsed is null || parsed.StatusCode != _options.SuccessStatusCode)
            {
                _logger.LogWarning(
                    "BatabJam SMS business rejection. ProviderStatusCode={ProviderStatusCode}, CorrelationId={CorrelationId}",
                    parsed?.StatusCode,
                    request.CorrelationId);

                return new SmsSendResult(
                    false,
                    parsed?.StatusCode,
                    parsed?.MessageId,
                    "SMS_PROVIDER_REJECTED",
                    "درگاه پیامک ارسال پیامک تأیید را نپذیرفت.");
            }

            _logger.LogInformation(
                "BatabJam SMS OTP dispatched. ProviderStatusCode={ProviderStatusCode}, MessageId={MessageId}, CorrelationId={CorrelationId}",
                parsed.StatusCode,
                parsed.MessageId,
                request.CorrelationId);

            return new SmsSendResult(true, parsed.StatusCode, parsed.MessageId, null, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(ex, "BatabJam SMS transport error. CorrelationId={CorrelationId}", request.CorrelationId);
            return new SmsSendResult(false, null, null, "SMS_TRANSPORT_ERROR", "ارتباط با سرویس پیامک برقرار نشد.");
        }
    }

    private sealed record BatabJamSendOtpPayload(
        [property: JsonPropertyName("otpId")] string OtpId,
        [property: JsonPropertyName("parameters")] IReadOnlyDictionary<string, string> Parameters,
        [property: JsonPropertyName("senderNumber")] string SenderNumber,
        [property: JsonPropertyName("recipientNumbers")] IReadOnlyList<string> RecipientNumbers);

    private sealed record BatabJamSendOtpResponse(
        [property: JsonPropertyName("statusCode")] int? StatusCode,
        [property: JsonPropertyName("messageId")] string? MessageId,
        [property: JsonPropertyName("message")] string? Message);
}

using System.Collections.Concurrent;
using System.Security.Claims;
using System.Text.Encodings.Web;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Infrastructure.Persistence;
using HamyarGhasst.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HamyarGhasst.Api.Security;

public sealed class ApiKeyAuthenticationOptions : AuthenticationSchemeOptions
{
    public const string SchemeName = "ApiKey";
    public const string ClientIdHeader = "X-Client-Id";
    public const string ApiKeyHeader = "X-Api-Key";
}

public interface IApiKeyRateLimiter
{
    bool TryAcquire(string clientId, int limitPerMinute);
}

public sealed class InMemoryApiKeyRateLimiter : IApiKeyRateLimiter
{
    private sealed class WindowBucket
    {
        public long WindowMinute;
        public int Count;
    }

    private readonly ConcurrentDictionary<string, WindowBucket> _buckets = new();

    public bool TryAcquire(string clientId, int limitPerMinute)
    {
        var currentMinute = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
        var bucket = _buckets.GetOrAdd(clientId, _ => new WindowBucket { WindowMinute = currentMinute, Count = 0 });

        lock (bucket)
        {
            if (bucket.WindowMinute != currentMinute)
            {
                bucket.WindowMinute = currentMinute;
                bucket.Count = 0;
            }

            if (bucket.Count >= limitPerMinute)
                return false;

            bucket.Count++;
            return true;
        }
    }
}

public sealed class ApiKeyAuthenticationHandler : AuthenticationHandler<ApiKeyAuthenticationOptions>
{
    public const string FailureStatusItemKey = "ApiKeyFailureStatus";
    public const string FailureCodeItemKey = "ApiKeyFailureCode";
    public const string FailureMessageItemKey = "ApiKeyFailureMessage";

    private readonly HamyarGhasstDbContext _db;
    private readonly ISecretCryptoService _crypto;
    private readonly IApiKeyRateLimiter _rateLimiter;

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<ApiKeyAuthenticationOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        HamyarGhasstDbContext db,
        ISecretCryptoService crypto,
        IApiKeyRateLimiter rateLimiter)
        : base(options, logger, encoder)
    {
        _db = db;
        _crypto = crypto;
        _rateLimiter = rateLimiter;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyAuthenticationOptions.ClientIdHeader, out var clientIdValues) ||
            !Request.Headers.TryGetValue(ApiKeyAuthenticationOptions.ApiKeyHeader, out var apiKeyValues))
        {
            return SetFailure(401, "API_KEY_MISSING", "هدرهای احراز هویت X-Client-Id و X-Api-Key الزامی است.");
        }

        var clientId = clientIdValues.ToString().Trim();
        var rawApiKey = apiKeyValues.ToString().Trim();

        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(rawApiKey))
        {
            return SetFailure(401, "API_KEY_INVALID", "اطلاعات کلید API نامعتبر است.");
        }

        var keyEntity = await _db.ApiAccessKeys
            .FirstOrDefaultAsync(k => k.ClientId == clientId, Context.RequestAborted);

        var now = DateTimeOffset.UtcNow;
        if (keyEntity is null || !keyEntity.IsUsableAt(now) || !_crypto.VerifyApiKey(rawApiKey, keyEntity.KeyHash))
        {
            return SetFailure(401, "API_KEY_INVALID", "کلید API نامعتبر، غیرفعال یا منقضی شده است.");
        }

        if (!IpAllowlistEvaluator.IsAllowed(keyEntity.AllowedIpCidrs, Context.Connection.RemoteIpAddress))
        {
            return SetFailure(403, "API_KEY_IP_NOT_ALLOWED", "دسترسی از این آدرس IP مجاز نیست.");
        }

        if (!_rateLimiter.TryAcquire(keyEntity.ClientId, keyEntity.RateLimitPerMinute))
        {
            return SetFailure(429, "RATE_LIMIT_EXCEEDED", "سقف مجاز تعداد درخواست در دقیقه تکمیل شده است.");
        }

        keyEntity.MarkUsed(now);
        await _db.SaveChangesAsync(Context.RequestAborted);

        var claims = new List<Claim>
        {
            new("auth_type", "ApiKey"),
            new("api_key_id", keyEntity.Id.ToString()),
            new("client_id", keyEntity.ClientId),
            new("owner_type", keyEntity.OwnerType.ToString()),
            new("owner_id", keyEntity.OwnerId.ToString())
        };

        var identity = new ClaimsIdentity(claims, ApiKeyAuthenticationOptions.SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, ApiKeyAuthenticationOptions.SchemeName);
        return AuthenticateResult.Success(ticket);
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var status = Context.Items.TryGetValue(FailureStatusItemKey, out var s) && s is int code ? code : 401;
        var errorCode = Context.Items.TryGetValue(FailureCodeItemKey, out var ec) && ec is string ecs ? ecs : "UNAUTHORIZED";
        var message = Context.Items.TryGetValue(FailureMessageItemKey, out var msg) && msg is string m ? m : "احراز هویت کلید API ناموفق بود.";

        Response.StatusCode = status;
        Response.ContentType = "application/json; charset=utf-8";
        await Response.WriteAsJsonAsync(new
        {
            error = errorCode,
            message,
            correlationId = Context.TraceIdentifier
        });
    }

    private AuthenticateResult SetFailure(int status, string code, string message)
    {
        Context.Items[FailureStatusItemKey] = status;
        Context.Items[FailureCodeItemKey] = code;
        Context.Items[FailureMessageItemKey] = message;
        return AuthenticateResult.Fail(code);
    }
}

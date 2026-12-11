using System.Text.Json;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Domain.Entities;

namespace HamyarGhasst.Infrastructure.Auditing;

public sealed class AuditLogService : IAuditLogService
{
    private static readonly HashSet<string> ForbiddenKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "otp", "otpCode", "code", "password", "passwordHash", "apiKey", "rawApiKey", "token", "apiToken", "secret", "pepper"
    };

    private readonly IAppDbContext _db;
    private readonly ICurrentContext _current;

    public AuditLogService(IAppDbContext db, ICurrentContext current)
    {
        _db = db;
        _current = current;
    }

    public async Task WriteAsync(
        string action,
        string outcome,
        Guid? organizationId = null,
        Guid? merchantId = null,
        string? entityType = null,
        string? entityId = null,
        object? safeDetails = null,
        CancellationToken cancellationToken = default)
    {
        var (actorType, actorId) = ResolveActor();
        string? detailsJson = null;

        if (safeDetails is not null)
        {
            var sanitized = SanitizeObject(safeDetails);
            detailsJson = JsonSerializer.Serialize(sanitized);
        }

        var entry = new AuditLog(
            DateTimeOffset.UtcNow,
            _current.CorrelationId,
            action,
            actorType,
            actorId,
            outcome,
            organizationId ?? _current.UserOrganizationId,
            merchantId ?? _current.UserMerchantId,
            entityType,
            entityId,
            detailsJson,
            _current.IpAddress);

        _db.AuditLogs.Add(entry);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private (string ActorType, string ActorId) ResolveActor()
    {
        if (_current.IsUserAuthenticated && _current.UserId.HasValue)
            return ("User", _current.UserId.Value.ToString());
        if (_current.IsApiKeyAuthenticated && !string.IsNullOrWhiteSpace(_current.ApiClientId))
            return ("ApiKey", _current.ApiClientId);
        return ("System", "Anonymous");
    }

    private static Dictionary<string, object?> SanitizeObject(object obj)
    {
        var dict = new Dictionary<string, object?>();
        foreach (var prop in obj.GetType().GetProperties())
        {
            if (ForbiddenKeys.Contains(prop.Name))
            {
                dict[prop.Name] = "[REDACTED]";
            }
            else
            {
                dict[prop.Name] = prop.GetValue(obj);
            }
        }
        return dict;
    }
}

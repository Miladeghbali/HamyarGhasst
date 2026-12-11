using HamyarGhasst.Domain.Common;
using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.Domain.Entities;

public class ApiAccessKey : AuditableEntity
{
    public string Name { get; private set; } = string.Empty;
    public string ClientId { get; private set; } = string.Empty;
    public string KeyHash { get; private set; } = string.Empty;
    public string KeyPrefix { get; private set; } = string.Empty;

    public ApiKeyOwnerType OwnerType { get; private set; }
    public Guid OwnerId { get; private set; }

    /// <summary>
    /// Optional comma-separated IPv4/IPv6 addresses or CIDR ranges (e.g., "192.168.1.0/24,10.0.0.5").
    /// </summary>
    public string? AllowedIpCidrs { get; private set; }
    public int RateLimitPerMinute { get; private set; } = 60;
    public DateTimeOffset? ExpiresAtUtc { get; private set; }
    public ApiKeyStatus Status { get; private set; } = ApiKeyStatus.Active;
    public DateTimeOffset? LastUsedAtUtc { get; private set; }
    public DateTimeOffset? RevokedAtUtc { get; private set; }

    private ApiAccessKey() { }

    public ApiAccessKey(
        string name,
        string clientId,
        string keyHash,
        string keyPrefix,
        ApiKeyOwnerType ownerType,
        Guid ownerId,
        string? allowedIpCidrs = null,
        int rateLimitPerMinute = 60,
        DateTimeOffset? expiresAtUtc = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("APIKEY_NAME_REQUIRED", "نام کلید API الزامی است.");
        if (string.IsNullOrWhiteSpace(clientId))
            throw new DomainException("APIKEY_CLIENT_REQUIRED", "ClientId الزامی است.");
        if (string.IsNullOrWhiteSpace(keyHash))
            throw new DomainException("APIKEY_HASH_REQUIRED", "هش کلید الزامی است.");
        if (ownerId == Guid.Empty)
            throw new DomainException("APIKEY_OWNER_REQUIRED", "شناسه مالک کلید الزامی است.");
        if (rateLimitPerMinute <= 0)
            throw new DomainException("APIKEY_RATELIMIT_INVALID", "محدودیت نرخ باید مثبت باشد.");

        Name = name.Trim();
        ClientId = clientId.Trim();
        KeyHash = keyHash;
        KeyPrefix = keyPrefix;
        OwnerType = ownerType;
        OwnerId = ownerId;
        AllowedIpCidrs = string.IsNullOrWhiteSpace(allowedIpCidrs) ? null : allowedIpCidrs.Trim();
        RateLimitPerMinute = rateLimitPerMinute;
        ExpiresAtUtc = expiresAtUtc;
        Status = ApiKeyStatus.Active;
    }

    public bool IsUsableAt(DateTimeOffset utcNow)
    {
        if (IsDeleted || Status != ApiKeyStatus.Active)
            return false;
        if (ExpiresAtUtc.HasValue && ExpiresAtUtc.Value <= utcNow)
            return false;
        return true;
    }

    public void Revoke(DateTimeOffset utcNow)
    {
        Status = ApiKeyStatus.Revoked;
        RevokedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
    }

    public void MarkUsed(DateTimeOffset utcNow)
    {
        LastUsedAtUtc = utcNow;
    }
}

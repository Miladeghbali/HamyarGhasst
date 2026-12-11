using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Common;
using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HamyarGhasst.Application.Services;

public sealed record CreateApiKeyRequest(
    string Name,
    ApiKeyOwnerType OwnerType,
    Guid OwnerId,
    string? AllowedIpCidrs,
    int RateLimitPerMinute = 60,
    DateTimeOffset? ExpiresAtUtc = null);

public sealed record ApiKeySummaryDto(
    Guid Id,
    string Name,
    string ClientId,
    string KeyPrefix,
    ApiKeyOwnerType OwnerType,
    Guid OwnerId,
    string? AllowedIpCidrs,
    int RateLimitPerMinute,
    DateTimeOffset? ExpiresAtUtc,
    ApiKeyStatus Status,
    DateTimeOffset? LastUsedAtUtc,
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Returned ONLY once when creating or rotating an API key.
/// </summary>
public sealed record ApiKeyCreatedDto(
    ApiKeySummaryDto Key,
    string RawApiKey);

public sealed class ApiKeyService
{
    private readonly IAppDbContext _db;
    private readonly ISecretCryptoService _crypto;
    private readonly ICurrentContext _current;
    private readonly IAuditLogService _audit;

    public ApiKeyService(
        IAppDbContext db,
        ISecretCryptoService crypto,
        ICurrentContext current,
        IAuditLogService audit)
    {
        _db = db;
        _crypto = crypto;
        _current = current;
        _audit = audit;
    }

    public async Task<AppResult<IReadOnlyList<ApiKeySummaryDto>>> ListAsync(CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<IReadOnlyList<ApiKeySummaryDto>>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        var query = _db.ApiAccessKeys.AsNoTracking();

        switch (_current.UserRole.Value)
        {
            case UserRole.SystemAdmin:
                break;
            case UserRole.OrganizationAdmin:
                query = query.Where(k => k.OwnerType == ApiKeyOwnerType.Organization && k.OwnerId == _current.UserOrganizationId);
                break;
            case UserRole.Merchant:
                query = query.Where(k => k.OwnerType == ApiKeyOwnerType.Merchant && k.OwnerId == _current.UserMerchantId);
                break;
            default:
                return AppResult<IReadOnlyList<ApiKeySummaryDto>>.Failure("FORBIDDEN", "دسترسی به مدیریت کلیدهای API ندارید.", 403);
        }

        var items = await query
            .OrderByDescending(k => k.CreatedAtUtc)
            .Select(k => new ApiKeySummaryDto(
                k.Id,
                k.Name,
                k.ClientId,
                k.KeyPrefix,
                k.OwnerType,
                k.OwnerId,
                k.AllowedIpCidrs,
                k.RateLimitPerMinute,
                k.ExpiresAtUtc,
                k.Status,
                k.LastUsedAtUtc,
                k.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return AppResult<IReadOnlyList<ApiKeySummaryDto>>.Success(items);
    }

    public async Task<AppResult<ApiKeyCreatedDto>> CreateAsync(CreateApiKeyRequest request, CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<ApiKeyCreatedDto>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        if (!CanManageOwner(_current.UserRole.Value, request.OwnerType, request.OwnerId))
            return AppResult<ApiKeyCreatedDto>.Failure("FORBIDDEN", "مجاز به صدور کلید برای این مالک نیستید.", 403);

        var ownerExists = request.OwnerType switch
        {
            ApiKeyOwnerType.Merchant => await _db.Merchants.AnyAsync(m => m.Id == request.OwnerId && m.IsActive, cancellationToken),
            ApiKeyOwnerType.Organization => await _db.Organizations.AnyAsync(o => o.Id == request.OwnerId && o.IsActive, cancellationToken),
            _ => false
        };

        if (!ownerExists)
            return AppResult<ApiKeyCreatedDto>.Failure("OWNER_NOT_FOUND", "سازمان یا فروشگاه مالک فعال یافت نشد.", 404);

        var (clientId, rawKey, prefix, hash) = _crypto.GenerateApiKeyPair();
        var entity = new ApiAccessKey(
            request.Name,
            clientId,
            hash,
            prefix,
            request.OwnerType,
            request.OwnerId,
            request.AllowedIpCidrs,
            request.RateLimitPerMinute,
            request.ExpiresAtUtc);

        _db.ApiAccessKeys.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(
            "ApiKeyCreated",
            "Success",
            organizationId: request.OwnerType == ApiKeyOwnerType.Organization ? request.OwnerId : null,
            merchantId: request.OwnerType == ApiKeyOwnerType.Merchant ? request.OwnerId : null,
            entityType: "ApiAccessKey",
            entityId: entity.Id.ToString(),
            safeDetails: new { clientId, ownerType = request.OwnerType.ToString() },
            cancellationToken: cancellationToken);

        return AppResult<ApiKeyCreatedDto>.Success(new ApiKeyCreatedDto(MapSummary(entity), rawKey));
    }

    public async Task<AppResult<bool>> RevokeAsync(Guid keyId, CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<bool>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        var entity = await _db.ApiAccessKeys.FirstOrDefaultAsync(k => k.Id == keyId, cancellationToken);
        if (entity is null)
            return AppResult<bool>.Failure("APIKEY_NOT_FOUND", "کلید یافت نشد.", 404);

        if (!CanManageOwner(_current.UserRole.Value, entity.OwnerType, entity.OwnerId))
            return AppResult<bool>.Failure("FORBIDDEN", "مجاز به ابطال این کلید نیستید.", 403);

        entity.Revoke(DateTimeOffset.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(
            "ApiKeyRevoked",
            "Success",
            organizationId: entity.OwnerType == ApiKeyOwnerType.Organization ? entity.OwnerId : null,
            merchantId: entity.OwnerType == ApiKeyOwnerType.Merchant ? entity.OwnerId : null,
            entityType: "ApiAccessKey",
            entityId: entity.Id.ToString(),
            safeDetails: new { clientId = entity.ClientId },
            cancellationToken: cancellationToken);

        return AppResult<bool>.Success(true);
    }

    public async Task<AppResult<ApiKeyCreatedDto>> RotateAsync(Guid keyId, CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<ApiKeyCreatedDto>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        var oldKey = await _db.ApiAccessKeys.FirstOrDefaultAsync(k => k.Id == keyId, cancellationToken);
        if (oldKey is null)
            return AppResult<ApiKeyCreatedDto>.Failure("APIKEY_NOT_FOUND", "کلید یافت نشد.", 404);

        if (!CanManageOwner(_current.UserRole.Value, oldKey.OwnerType, oldKey.OwnerId))
            return AppResult<ApiKeyCreatedDto>.Failure("FORBIDDEN", "مجاز به چرخش این کلید نیستید.", 403);

        var now = DateTimeOffset.UtcNow;
        oldKey.Revoke(now);

        var (clientId, rawKey, prefix, hash) = _crypto.GenerateApiKeyPair();
        var newKey = new ApiAccessKey(
            oldKey.Name,
            clientId,
            hash,
            prefix,
            oldKey.OwnerType,
            oldKey.OwnerId,
            oldKey.AllowedIpCidrs,
            oldKey.RateLimitPerMinute,
            oldKey.ExpiresAtUtc);

        _db.ApiAccessKeys.Add(newKey);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(
            "ApiKeyRotated",
            "Success",
            organizationId: newKey.OwnerType == ApiKeyOwnerType.Organization ? newKey.OwnerId : null,
            merchantId: newKey.OwnerType == ApiKeyOwnerType.Merchant ? newKey.OwnerId : null,
            entityType: "ApiAccessKey",
            entityId: newKey.Id.ToString(),
            safeDetails: new { oldClientId = oldKey.ClientId, newClientId = clientId },
            cancellationToken: cancellationToken);

        return AppResult<ApiKeyCreatedDto>.Success(new ApiKeyCreatedDto(MapSummary(newKey), rawKey));
    }

    private bool CanManageOwner(UserRole role, ApiKeyOwnerType ownerType, Guid ownerId) => role switch
    {
        UserRole.SystemAdmin => true,
        UserRole.OrganizationAdmin => ownerType == ApiKeyOwnerType.Organization && _current.UserOrganizationId == ownerId,
        UserRole.Merchant => ownerType == ApiKeyOwnerType.Merchant && _current.UserMerchantId == ownerId,
        _ => false
    };

    private static ApiKeySummaryDto MapSummary(ApiAccessKey k) => new(
        k.Id,
        k.Name,
        k.ClientId,
        k.KeyPrefix,
        k.OwnerType,
        k.OwnerId,
        k.AllowedIpCidrs,
        k.RateLimitPerMinute,
        k.ExpiresAtUtc,
        k.Status,
        k.LastUsedAtUtc,
        k.CreatedAtUtc);
}

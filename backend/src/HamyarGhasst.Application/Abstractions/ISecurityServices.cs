using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.Application.Abstractions;

public interface IPasswordHashingService
{
    string HashPassword(User user, string password);
    bool VerifyPassword(User user, string password);
}

public interface ISecretCryptoService
{
    string GenerateNumericOtp(int length);
    string HashOtp(string otpCode, Guid challengeId);
    bool VerifyOtp(string otpCode, Guid challengeId, string expectedHash);

    (string ClientId, string RawApiKey, string KeyPrefix, string KeyHash) GenerateApiKeyPair();
    string HashApiKey(string rawApiKey);
    bool VerifyApiKey(string rawApiKey, string expectedHash);
}

public interface IJwtTokenService
{
    (string Token, DateTimeOffset ExpiresAtUtc) GenerateAccessToken(User user);
}

public interface ICurrentContext
{
    string CorrelationId { get; }
    string? IpAddress { get; }

    bool IsUserAuthenticated { get; }
    Guid? UserId { get; }
    string? Username { get; }
    UserRole? UserRole { get; }
    Guid? UserOrganizationId { get; }
    Guid? UserMerchantId { get; }
    Guid? UserEmployeeId { get; }

    bool IsApiKeyAuthenticated { get; }
    Guid? ApiKeyId { get; }
    string? ApiClientId { get; }
    ApiKeyOwnerType? ApiOwnerType { get; }
    Guid? ApiOwnerId { get; }
}

public interface IAuditLogService
{
    Task WriteAsync(
        string action,
        string outcome,
        Guid? organizationId = null,
        Guid? merchantId = null,
        string? entityType = null,
        string? entityId = null,
        object? safeDetails = null,
        CancellationToken cancellationToken = default);
}

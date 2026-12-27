namespace HamyarGhasst.Application.Abstractions;

public sealed record SetupStatusDto(
    bool IsDatabaseConfigured,
    bool CanConnectDatabase,
    bool IsInitialized,
    string? CurrentServer,
    string? CurrentDatabase,
    string CurrentBackendUrl,
    IReadOnlyList<string> CorsOrigins,
    string? DatabaseError);

public sealed record TestDatabaseConnectionRequest(
    string ServerInstance,
    string DatabaseName,
    bool UseIntegratedSecurity,
    string? SqlUsername,
    string? SqlPassword,
    bool TrustServerCertificate = true);

public sealed record TestDatabaseConnectionResponse(
    bool Success,
    string Message,
    string? ServerVersion,
    bool DatabaseExists);

public sealed record ApplySetupRequest(
    string ServerInstance,
    string DatabaseName,
    bool UseIntegratedSecurity,
    string? SqlUsername,
    string? SqlPassword,
    bool TrustServerCertificate,
    string? CustomDatabaseDirectory,
    string BackendHost,
    int BackendPort,
    string FrontendHost,
    int FrontendPort,
    string? JwtSigningKey,
    string? OtpPepper,
    string? AdminUsername,
    string? AdminFullName,
    string? AdminEmail,
    string? AdminMobile,
    string? AdminPassword,
    bool IncludeDemoData);

public sealed record ApplySetupResponse(
    bool Success,
    string Message,
    string BackendUrl,
    string FrontendUrl,
    string ConnectionSummary,
    bool AdminCreated,
    bool DemoDataSeeded,
    bool RequiresBackendRestart);

public interface ISetupService
{
    Task<SetupStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);
    Task<TestDatabaseConnectionResponse> TestDatabaseAsync(TestDatabaseConnectionRequest request, CancellationToken cancellationToken = default);
    Task<ApplySetupResponse> ApplySetupAsync(ApplySetupRequest request, CancellationToken cancellationToken = default);
}

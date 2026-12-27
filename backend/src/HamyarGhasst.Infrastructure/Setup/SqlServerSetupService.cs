using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Options;
using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;
using HamyarGhasst.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HamyarGhasst.Infrastructure.Setup;

public sealed partial class SqlServerSetupService : ISetupService
{
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_]{1,63}$")]
    private static partial Regex SafeDatabaseNameRegex();

    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;
    private readonly IPasswordHashingService _passwordHasher;
    private readonly string _contentRootPath;
    private readonly ILogger<SqlServerSetupService> _logger;

    public SqlServerSetupService(
        IConfiguration configuration,
        IServiceProvider serviceProvider,
        IPasswordHashingService passwordHasher,
        string contentRootPath,
        ILogger<SqlServerSetupService> logger)
    {
        _configuration = configuration;
        _serviceProvider = serviceProvider;
        _passwordHasher = passwordHasher;
        _contentRootPath = contentRootPath;
        _logger = logger;
    }

    public async Task<SetupStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var connStr = _configuration.GetConnectionString("DefaultConnection");
        var isConfigured = !string.IsNullOrWhiteSpace(connStr);
        var canConnect = false;
        var isInitialized = false;
        string? server = null;
        string? database = null;
        string? dbError = null;

        if (isConfigured)
        {
            try
            {
                var builder = new SqlConnectionStringBuilder(connStr);
                server = builder.DataSource;
                database = builder.InitialCatalog;
            }
            catch (Exception ex)
            {
                dbError = ex.Message;
            }
        }

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetService<HamyarGhasstDbContext>();
            if (db is not null && db.Database.ProviderName is not null)
            {
                isConfigured = true;
                canConnect = await db.Database.CanConnectAsync(cancellationToken);
                if (canConnect)
                {
                    isInitialized = await db.Users.IgnoreQueryFilters()
                        .AnyAsync(u => u.Role == UserRole.SystemAdmin && u.IsActive, cancellationToken);
                }
            }
        }
        catch (Exception ex)
        {
            dbError ??= ex.Message;
        }

        var backendUrl = _configuration["Kestrel:Endpoints:Http:Url"]
            ?? _configuration["ASPNETCORE_URLS"]?.Split(';').FirstOrDefault()
            ?? "http://localhost:5145";
        var corsOrigins = _configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? ["http://localhost:3000"];

        return new SetupStatusDto(
            isConfigured,
            canConnect,
            isInitialized,
            server,
            database,
            backendUrl,
            corsOrigins,
            dbError);
    }

    public async Task<TestDatabaseConnectionResponse> TestDatabaseAsync(
        TestDatabaseConnectionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.ServerInstance))
            return new TestDatabaseConnectionResponse(false, "نام اینستنس یا آدرس سرور SQL Server الزامی است.", null, false);

        if (!SafeDatabaseNameRegex().IsMatch(request.DatabaseName.Trim()))
            return new TestDatabaseConnectionResponse(false, "نام دیتابیس فقط می‌تواند شامل حروف انگلیسی، عدد و _ باشد و با حرف شروع شود.", null, false);

        if (!request.UseIntegratedSecurity &&
            (string.IsNullOrWhiteSpace(request.SqlUsername) || string.IsNullOrWhiteSpace(request.SqlPassword)))
        {
            return new TestDatabaseConnectionResponse(false, "در حالت احراز هویت SQL، نام کاربری و رمز عبور الزامی است.", null, false);
        }

        var masterConnStr = BuildConnectionString(
            request.ServerInstance,
            "master",
            request.UseIntegratedSecurity,
            request.SqlUsername,
            request.SqlPassword,
            request.TrustServerCertificate);

        try
        {
            await using var conn = new SqlConnection(masterConnStr);
            await conn.OpenAsync(cancellationToken);

            var version = conn.ServerVersion;
            var dbName = request.DatabaseName.Trim();

            await using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT CASE WHEN DB_ID(@dbName) IS NOT NULL THEN 1 ELSE 0 END";
            cmd.Parameters.AddWithValue("@dbName", dbName);
            var exists = Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken)) == 1;

            return new TestDatabaseConnectionResponse(
                true,
                exists
                    ? $"اتصال به SQL Server برقرار شد. دیتابیس '{dbName}' از قبل موجود است."
                    : $"اتصال به SQL Server برقرار شد. دیتابیس '{dbName}' در مرحلهٔ راه‌اندازی ساخته خواهد شد.",
                version,
                exists);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Database connection test failed for server {Server}", request.ServerInstance);
            return new TestDatabaseConnectionResponse(false, $"خطا در اتصال به SQL Server: {ex.Message}", null, false);
        }
    }

    public async Task<ApplySetupResponse> ApplySetupAsync(
        ApplySetupRequest request,
        CancellationToken cancellationToken = default)
    {
        var dbName = request.DatabaseName.Trim();
        if (string.IsNullOrWhiteSpace(request.ServerInstance))
            throw new InvalidOperationException("نام اینستنس یا آدرس SQL Server الزامی است.");
        if (!SafeDatabaseNameRegex().IsMatch(dbName))
            throw new InvalidOperationException("نام دیتابیس نامعتبر است (فقط حروف انگلیسی، عدد و _).");
        if (request.BackendPort is < 1024 or > 65535 || request.FrontendPort is < 1024 or > 65535)
            throw new InvalidOperationException("شماره پورت باید بین ۱۰۲۴ تا ۶۵۵۳۵ باشد.");

        var masterConnStr = BuildConnectionString(
            request.ServerInstance,
            "master",
            request.UseIntegratedSecurity,
            request.SqlUsername,
            request.SqlPassword,
            request.TrustServerCertificate);

        // Create DB on custom directory if requested and DB does not yet exist
        await EnsureDatabaseWithOptionalPathAsync(masterConnStr, dbName, request.CustomDatabaseDirectory, cancellationToken);

        var targetConnStr = BuildConnectionString(
            request.ServerInstance,
            dbName,
            request.UseIntegratedSecurity,
            request.SqlUsername,
            request.SqlPassword,
            request.TrustServerCertificate);

        var optionsBuilder = new DbContextOptionsBuilder<HamyarGhasstDbContext>();
        optionsBuilder.UseSqlServer(targetConnStr, sql =>
        {
            sql.MigrationsAssembly(typeof(HamyarGhasstDbContext).Assembly.FullName);
            sql.EnableRetryOnFailure(3);
        });

        await using var targetDb = new HamyarGhasstDbContext(optionsBuilder.Options);
        await targetDb.Database.MigrateAsync(cancellationToken);

        var hasAdmin = await targetDb.Users.IgnoreQueryFilters()
            .AnyAsync(u => u.Role == UserRole.SystemAdmin && u.IsActive, cancellationToken);

        var adminCreated = false;
        if (!hasAdmin)
        {
            if (string.IsNullOrWhiteSpace(request.AdminUsername) ||
                string.IsNullOrWhiteSpace(request.AdminFullName) ||
                string.IsNullOrWhiteSpace(request.AdminMobile) ||
                string.IsNullOrWhiteSpace(request.AdminPassword) ||
                request.AdminPassword.Length < 8)
            {
                throw new InvalidOperationException("برای راه‌اندازی اولیه، مشخصات کامل مدیر اصلی سامانه (با رمز حداقل ۸ کاراکتر) الزامی است.");
            }

            var adminUser = new User(
                request.AdminUsername.Trim().ToLowerInvariant(),
                request.AdminEmail ?? string.Empty,
                request.AdminFullName.Trim(),
                request.AdminMobile.Trim(),
                "PENDING_HASH",
                UserRole.SystemAdmin);
            adminUser.UpdatePasswordHash(_passwordHasher.HashPassword(adminUser, request.AdminPassword));
            targetDb.Users.Add(adminUser);
            await targetDb.SaveChangesAsync(cancellationToken);
            adminCreated = true;
        }

        var demoSeeded = false;
        if (request.IncludeDemoData)
        {
            using var scope = _serviceProvider.CreateScope();
            var crypto = scope.ServiceProvider.GetRequiredService<ISecretCryptoService>();
            var policy = scope.ServiceProvider.GetRequiredService<IOptions<InstallmentPolicyOptions>>();
            var seederLogger = scope.ServiceProvider.GetRequiredService<ILogger<DemoDataSeeder>>();
            var seeder = new DemoDataSeeder(targetDb, _passwordHasher, crypto, policy, seederLogger);
            await seeder.SeedAsync(cancellationToken);
            demoSeeded = true;
        }

        var backendHost = NormalizeBindHost(request.BackendHost, "localhost");
        var frontendHost = NormalizeBindHost(request.FrontendHost, "localhost");
        var backendUrl = $"http://{backendHost}:{request.BackendPort}";
        var frontendUrl = $"http://{frontendHost}:{request.FrontendPort}";

        var corsOrigins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            frontendUrl,
            $"http://localhost:{request.FrontendPort}",
            $"http://127.0.0.1:{request.FrontendPort}"
        };

        var jwtSigningKey = !string.IsNullOrWhiteSpace(request.JwtSigningKey) && request.JwtSigningKey.Trim().Length >= 32
            ? request.JwtSigningKey.Trim()
            : GenerateRandomSecret(48);
        var otpPepper = !string.IsNullOrWhiteSpace(request.OtpPepper) && request.OtpPepper.Trim().Length >= 16
            ? request.OtpPepper.Trim()
            : GenerateRandomSecret(32);

        var localConfig = new Dictionary<string, object?>
        {
            ["ConnectionStrings"] = new Dictionary<string, string>
            {
                ["DefaultConnection"] = targetConnStr
            },
            ["Kestrel"] = new Dictionary<string, object>
            {
                ["Endpoints"] = new Dictionary<string, object>
                {
                    ["Http"] = new Dictionary<string, string>
                    {
                        ["Url"] = backendUrl
                    }
                }
            },
            ["Jwt"] = new Dictionary<string, object>
            {
                ["Issuer"] = _configuration["Jwt:Issuer"] ?? "HamyarGhasst.Api",
                ["Audience"] = _configuration["Jwt:Audience"] ?? "HamyarGhasst.Clients",
                ["SigningKey"] = jwtSigningKey,
                ["AccessTokenMinutes"] = 60
            },
            ["Otp"] = new Dictionary<string, object>
            {
                ["TtlSeconds"] = 120,
                ["MaxAttempts"] = 5,
                ["ResendCooldownSeconds"] = 60,
                ["CodeLength"] = 6,
                ["Pepper"] = otpPepper
            },
            ["BatabJamSms"] = new Dictionary<string, object>
            {
                ["UseFakeProvider"] = true
            },
            ["Cors"] = new Dictionary<string, object>
            {
                ["AllowedOrigins"] = corsOrigins.ToArray()
            },
            ["Seed"] = new Dictionary<string, object>
            {
                ["EnableDemoData"] = false
            }
        };

        var configPath = Path.Combine(_contentRootPath, "appsettings.Local.json");
        var json = JsonSerializer.Serialize(localConfig, new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(configPath, json, cancellationToken);

        _logger.LogInformation("Setup configuration written to {ConfigPath}. BackendUrl={BackendUrl}", configPath, backendUrl);

        return new ApplySetupResponse(
            true,
            "تنظیمات پایگاه داده، مدیر اصلی و شبکه با موفقیت اعمال شد.",
            backendUrl,
            frontendUrl,
            $"{request.ServerInstance} / {dbName}",
            adminCreated,
            demoSeeded,
            true);
    }

    private static async Task EnsureDatabaseWithOptionalPathAsync(
        string masterConnStr,
        string dbName,
        string? customDirectory,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(customDirectory))
            return;

        var dir = customDirectory.Trim();
        if (dir.Contains('\'', StringComparison.Ordinal) || dir.Contains(';', StringComparison.Ordinal))
            throw new InvalidOperationException("مسیر پوشه دیتابیس دارای کاراکتر غیرمجاز است.");

        if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        await using var conn = new SqlConnection(masterConnStr);
        await conn.OpenAsync(cancellationToken);

        await using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = "SELECT CASE WHEN DB_ID(@dbName) IS NOT NULL THEN 1 ELSE 0 END";
        checkCmd.Parameters.AddWithValue("@dbName", dbName);
        var exists = Convert.ToInt32(await checkCmd.ExecuteScalarAsync(cancellationToken)) == 1;
        if (exists)
            return;

        var mdfPath = Path.Combine(dir, $"{dbName}.mdf");
        var ldfPath = Path.Combine(dir, $"{dbName}_log.ldf");

        // dbName is already strictly validated against ^[A-Za-z][A-Za-z0-9_]{1,63}$
        await using var createCmd = conn.CreateCommand();
        createCmd.CommandText = $@"
CREATE DATABASE [{dbName}]
ON PRIMARY (NAME = N'{dbName}', FILENAME = N'{mdfPath}')
LOG ON (NAME = N'{dbName}_log', FILENAME = N'{ldfPath}');";
        await createCmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string BuildConnectionString(
        string serverInstance,
        string databaseName,
        bool useIntegratedSecurity,
        string? sqlUsername,
        string? sqlPassword,
        bool trustServerCertificate)
    {
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = serverInstance.Trim(),
            InitialCatalog = databaseName.Trim(),
            IntegratedSecurity = useIntegratedSecurity,
            TrustServerCertificate = trustServerCertificate,
            MultipleActiveResultSets = true,
            ConnectTimeout = 10
        };

        if (!useIntegratedSecurity)
        {
            builder.UserID = sqlUsername?.Trim() ?? string.Empty;
            builder.Password = sqlPassword ?? string.Empty;
        }

        return builder.ConnectionString;
    }

    private static string NormalizeBindHost(string? host, string fallback)
    {
        if (string.IsNullOrWhiteSpace(host))
            return fallback;
        return host.Trim().Replace("http://", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("https://", string.Empty, StringComparison.OrdinalIgnoreCase)
            .TrimEnd('/');
    }

    private static string GenerateRandomSecret(int bytesLength)
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytesLength))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

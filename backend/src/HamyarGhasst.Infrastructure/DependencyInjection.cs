using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Options;
using HamyarGhasst.Infrastructure.Auditing;
using HamyarGhasst.Infrastructure.Persistence;
using HamyarGhasst.Infrastructure.Security;
using HamyarGhasst.Infrastructure.Setup;
using HamyarGhasst.Infrastructure.Sms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HamyarGhasst.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isProduction,
        string? contentRootPath = null)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<BatabJamSmsOptions>(configuration.GetSection(BatabJamSmsOptions.SectionName));
        services.Configure<OtpOptions>(configuration.GetSection(OtpOptions.SectionName));
        services.Configure<InstallmentPolicyOptions>(configuration.GetSection(InstallmentPolicyOptions.SectionName));

        services.AddDbContext<HamyarGhasstDbContext>((sp, options) =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var connStr = config.GetConnectionString("DefaultConnection");
            if (!string.IsNullOrWhiteSpace(connStr))
            {
                options.UseSqlServer(connStr, sql =>
                {
                    sql.MigrationsAssembly(typeof(HamyarGhasstDbContext).Assembly.FullName);
                    sql.EnableRetryOnFailure(3);
                });
            }
        });

        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<HamyarGhasstDbContext>());
        services.AddScoped<DemoDataSeeder>();
        services.AddScoped<ISetupService>(sp => new SqlServerSetupService(
            sp.GetRequiredService<IConfiguration>(),
            sp,
            sp.GetRequiredService<IPasswordHashingService>(),
            contentRootPath ?? Directory.GetCurrentDirectory(),
            sp.GetRequiredService<ILogger<SqlServerSetupService>>()));

        services.AddSingleton<IPasswordHashingService, PasswordHashingService>();
        services.AddSingleton<ISecretCryptoService, SecretCryptoService>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAuditLogService, AuditLogService>();

        services.AddSingleton<IFakeSmsInbox, InMemoryFakeSmsInbox>();
        services.AddScoped<FakeSmsService>();
        services.AddHttpClient<BatabJamSmsService>((sp, client) =>
        {
            var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BatabJamSmsOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(opts.BaseUrl) && Uri.TryCreate(opts.BaseUrl, UriKind.Absolute, out var baseUri))
            {
                client.BaseAddress = baseUri;
            }
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(opts.TimeoutSeconds, 3, 60));
        });

        services.AddScoped<ISmsService>(sp =>
        {
            var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<BatabJamSmsOptions>>().Value;
            // Safety safeguard: FakeSmsService is never enabled in Production.
            if (opts.UseFakeProvider && !isProduction)
            {
                return sp.GetRequiredService<FakeSmsService>();
            }
            return sp.GetRequiredService<BatabJamSmsService>();
        });

        return services;
    }
}

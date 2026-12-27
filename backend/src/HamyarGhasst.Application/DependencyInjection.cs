using HamyarGhasst.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace HamyarGhasst.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<AuthService>();
        services.AddScoped<ApiKeyService>();
        services.AddScoped<ExternalPurchaseService>();
        services.AddScoped<ExternalReportsService>();
        services.AddScoped<OrganizationManagementService>();
        services.AddScoped<InstallmentOperationsService>();
        services.AddScoped<UserManagementService>();
        return services;
    }
}

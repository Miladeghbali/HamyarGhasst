using System.Security.Claims;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.Api.Security;

public sealed class HttpCurrentContext : ICurrentContext
{
    private readonly IHttpContextAccessor _accessor;

    public HttpCurrentContext(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private HttpContext? HttpContext => _accessor.HttpContext;
    private ClaimsPrincipal? Principal => HttpContext?.User;

    public string CorrelationId =>
        HttpContext?.Items["CorrelationId"] as string
        ?? HttpContext?.TraceIdentifier
        ?? Guid.NewGuid().ToString("N");

    public string? IpAddress => HttpContext?.Connection.RemoteIpAddress?.ToString();

    public bool IsUserAuthenticated =>
        Principal?.Identity?.IsAuthenticated == true &&
        Principal.FindFirstValue("auth_type") != "ApiKey" &&
        UserId.HasValue;

    public Guid? UserId => ParseGuid(Principal?.FindFirstValue(ClaimTypes.NameIdentifier));
    public string? Username => Principal?.FindFirstValue(ClaimTypes.Name);

    public UserRole? UserRole =>
        Enum.TryParse<UserRole>(Principal?.FindFirstValue(ClaimTypes.Role), out var role) ? role : null;

    public Guid? UserOrganizationId => ParseGuid(Principal?.FindFirstValue("org_id"));
    public Guid? UserMerchantId => ParseGuid(Principal?.FindFirstValue("merchant_id"));
    public Guid? UserEmployeeId => ParseGuid(Principal?.FindFirstValue("employee_id"));

    public bool IsApiKeyAuthenticated =>
        Principal?.Identity?.IsAuthenticated == true &&
        Principal.FindFirstValue("auth_type") == "ApiKey" &&
        ApiKeyId.HasValue;

    public Guid? ApiKeyId => ParseGuid(Principal?.FindFirstValue("api_key_id"));
    public string? ApiClientId => Principal?.FindFirstValue("client_id");

    public ApiKeyOwnerType? ApiOwnerType =>
        Enum.TryParse<ApiKeyOwnerType>(Principal?.FindFirstValue("owner_type"), out var ot) ? ot : null;

    public Guid? ApiOwnerId => ParseGuid(Principal?.FindFirstValue("owner_id"));

    private static Guid? ParseGuid(string? value)
        => Guid.TryParse(value, out var parsed) ? parsed : null;
}

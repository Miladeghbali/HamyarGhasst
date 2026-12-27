using HamyarGhasst.Application.Services;
using HamyarGhasst.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HamyarGhasst.Api.Controllers;

[Route("api/v1/users")]
[Authorize(Roles = "SystemAdmin,OrganizationAdmin,Merchant")]
public sealed class UsersController : ApiControllerBase
{
    private readonly UserManagementService _service;

    public UsersController(UserManagementService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] UserRole? role,
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? merchantId,
        CancellationToken cancellationToken)
        => FromResult(await _service.GetUsersAsync(role, organizationId, merchantId, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserAccountRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.CreateUserAsync(request, cancellationToken));

    [HttpPost("{id:guid}/status")]
    public async Task<IActionResult> SetActive(Guid id, [FromBody] SetUserActiveRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.SetActiveAsync(id, request.IsActive, cancellationToken));
}

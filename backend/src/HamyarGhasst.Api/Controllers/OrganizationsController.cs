using HamyarGhasst.Application.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HamyarGhasst.Api.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class OrganizationsController : ApiControllerBase
{
    private readonly OrganizationManagementService _service;

    public OrganizationsController(OrganizationManagementService service) => _service = service;

    [HttpGet("organizations")]
    public async Task<IActionResult> GetOrganizations(CancellationToken cancellationToken)
        => FromResult(await _service.GetOrganizationsAsync(cancellationToken));

    [HttpPost("organizations")]
    [Authorize(Roles = "SystemAdmin")]
    public async Task<IActionResult> CreateOrganization([FromBody] CreateOrganizationRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.CreateOrganizationAsync(request, cancellationToken));

    [HttpGet("organizations/units")]
    public async Task<IActionResult> GetUnits([FromQuery] Guid? organizationId, CancellationToken cancellationToken)
        => FromResult(await _service.GetUnitsAsync(organizationId, cancellationToken));

    [HttpPost("organizations/units")]
    [Authorize(Roles = "SystemAdmin,OrganizationAdmin")]
    public async Task<IActionResult> CreateUnit([FromBody] CreateOrganizationUnitRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.CreateUnitAsync(request, cancellationToken));

    [HttpGet("organizations/positions")]
    public async Task<IActionResult> GetPositions([FromQuery] Guid? organizationId, CancellationToken cancellationToken)
        => FromResult(await _service.GetPositionsAsync(organizationId, cancellationToken));

    [HttpPost("organizations/positions")]
    [Authorize(Roles = "SystemAdmin,OrganizationAdmin")]
    public async Task<IActionResult> CreatePosition([FromBody] CreateJobPositionRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.CreatePositionAsync(request, cancellationToken));

    [HttpGet("organizations/employees")]
    [Authorize(Roles = "SystemAdmin,OrganizationAdmin,OrganizationFinance")]
    public async Task<IActionResult> GetEmployees(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? unitId,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
        => FromResult(await _service.GetEmployeesAsync(organizationId, unitId, search, cancellationToken));

    [HttpPost("organizations/employees")]
    [Authorize(Roles = "SystemAdmin,OrganizationAdmin")]
    public async Task<IActionResult> CreateEmployee([FromBody] CreateEmployeeRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.CreateEmployeeAsync(request, cancellationToken));

    [HttpPut("organizations/employees/{id:guid}")]
    [Authorize(Roles = "SystemAdmin,OrganizationAdmin")]
    public async Task<IActionResult> UpdateEmployee(Guid id, [FromBody] UpdateEmployeeRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.UpdateEmployeeAsync(id, request, cancellationToken));

    [HttpGet("merchants")]
    [Authorize(Roles = "SystemAdmin,Merchant")]
    public async Task<IActionResult> GetMerchants(CancellationToken cancellationToken)
        => FromResult(await _service.GetMerchantsAsync(cancellationToken));

    [HttpPost("merchants")]
    [Authorize(Roles = "SystemAdmin")]
    public async Task<IActionResult> CreateMerchant([FromBody] CreateMerchantRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.CreateMerchantAsync(request, cancellationToken));
}

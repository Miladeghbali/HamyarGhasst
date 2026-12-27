using HamyarGhasst.Application.Services;
using HamyarGhasst.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HamyarGhasst.Api.Controllers;

[Route("api/v1")]
[Authorize]
public sealed class InstallmentsController : ApiControllerBase
{
    private readonly InstallmentOperationsService _service;

    public InstallmentsController(InstallmentOperationsService service) => _service = service;

    [HttpGet("dashboard/overview")]
    public async Task<IActionResult> Overview(CancellationToken cancellationToken)
        => FromResult(await _service.GetOverviewStatsAsync(cancellationToken));

    [HttpGet("orders")]
    public async Task<IActionResult> Orders(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? merchantId,
        [FromQuery] InstallmentOrderStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => FromResult(await _service.GetOrdersAsync(organizationId, merchantId, status, page, pageSize, cancellationToken));

    [HttpGet("installments")]
    public async Task<IActionResult> Installments(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? unitId,
        [FromQuery] Guid? jobPositionId,
        [FromQuery] Guid? employeeId,
        [FromQuery] InstallmentStatus? status,
        [FromQuery] DateTimeOffset? fromDueUtc,
        [FromQuery] DateTimeOffset? toDueUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
        => FromResult(await _service.GetInstallmentsAsync(organizationId, unitId, jobPositionId, employeeId, status, fromDueUtc, toDueUtc, page, pageSize, cancellationToken));

    [HttpPost("installments/payroll-deduction")]
    [Authorize(Roles = "SystemAdmin,OrganizationAdmin,OrganizationFinance")]
    public async Task<IActionResult> RecordPayrollDeduction([FromBody] RecordPayrollDeductionRequest request, CancellationToken cancellationToken)
        => FromResult(await _service.RecordPayrollDeductionAsync(request, cancellationToken));

    [HttpGet("installments/export-csv")]
    [Authorize(Roles = "SystemAdmin,OrganizationAdmin,OrganizationFinance")]
    public async Task<IActionResult> ExportCsv(
        [FromQuery] Guid? organizationId,
        [FromQuery] Guid? unitId,
        [FromQuery] Guid? jobPositionId,
        [FromQuery] Guid? employeeId,
        [FromQuery] InstallmentStatus? status,
        [FromQuery] DateTimeOffset? fromDueUtc,
        [FromQuery] DateTimeOffset? toDueUtc,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.ExportInstallmentsCsvAsync(organizationId, unitId, jobPositionId, employeeId, status, fromDueUtc, toDueUtc, cancellationToken);
        if (!result.IsSuccess)
            return FromResult(result);

        return File(result.Value!, "text/csv; charset=utf-8", $"hamyarghasst-installments-{DateTimeOffset.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet("employee/dashboard")]
    [Authorize(Roles = "Employee")]
    public async Task<IActionResult> EmployeeDashboard(CancellationToken cancellationToken)
        => FromResult(await _service.GetMyEmployeeDashboardAsync(cancellationToken));

    [HttpGet("merchant/organization-balances")]
    [Authorize(Roles = "SystemAdmin,Merchant")]
    public async Task<IActionResult> MerchantOrganizationBalances([FromQuery] Guid? merchantId, CancellationToken cancellationToken)
        => FromResult(await _service.GetMerchantOrganizationBalancesAsync(merchantId, cancellationToken));
}

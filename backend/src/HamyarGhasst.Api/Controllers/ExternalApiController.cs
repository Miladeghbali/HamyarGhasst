using HamyarGhasst.Api.Security;
using HamyarGhasst.Application.Services;
using HamyarGhasst.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HamyarGhasst.Api.Controllers;

/// <summary>
/// External Open API endpoints for partner merchants and organization ERP systems.
/// Authenticate using X-Client-Id and X-Api-Key headers.
/// </summary>
[Route("api/v1/external")]
[Authorize(AuthenticationSchemes = ApiKeyAuthenticationOptions.SchemeName)]
public sealed class ExternalApiController : ApiControllerBase
{
    private readonly ExternalPurchaseService _purchaseService;
    private readonly ExternalReportsService _reportsService;

    public ExternalApiController(ExternalPurchaseService purchaseService, ExternalReportsService reportsService)
    {
        _purchaseService = purchaseService;
        _reportsService = reportsService;
    }

    /// <summary>
    /// Inquiries employee eligibility, available credit, and overdue installment status.
    /// </summary>
    [HttpPost("inquiry")]
    public async Task<IActionResult> Inquiry([FromBody] ExternalInquiryRequest request, CancellationToken cancellationToken)
        => FromResult(await _purchaseService.InquireAsync(request, cancellationToken));

    /// <summary>
    /// Validates a purchase request and dispatches a one-time OTP to the employee's mobile number.
    /// Supports Idempotency-Key header or request.idempotencyKey.
    /// </summary>
    [HttpPost("purchase/request-otp")]
    public async Task<IActionResult> RequestOtp(
        [FromBody] PurchaseRequestOtpRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        CancellationToken cancellationToken)
        => FromResult(await _purchaseService.RequestOtpAsync(request, idempotencyKey, cancellationToken));

    /// <summary>
    /// Verifies the OTP code and atomically approves the order and generates installment schedules.
    /// </summary>
    [HttpPost("purchase/confirm")]
    public async Task<IActionResult> Confirm([FromBody] PurchaseConfirmRequest request, CancellationToken cancellationToken)
        => FromResult(await _purchaseService.ConfirmPurchaseAsync(request, cancellationToken));

    /// <summary>
    /// Returns aggregated financial summary scoped to the API key owner (merchant or organization).
    /// </summary>
    [HttpGet("reports/summary")]
    public async Task<IActionResult> ReportSummary(
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        CancellationToken cancellationToken)
        => FromResult(await _reportsService.GetSummaryAsync(fromUtc, toUtc, cancellationToken));

    /// <summary>
    /// Returns paginated order details scoped to the API key owner (merchant or organization).
    /// </summary>
    [HttpGet("reports/details")]
    public async Task<IActionResult> ReportDetails(
        [FromQuery] DateTimeOffset? fromUtc,
        [FromQuery] DateTimeOffset? toUtc,
        [FromQuery] InstallmentOrderStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
        => FromResult(await _reportsService.GetDetailsAsync(fromUtc, toUtc, status, page, pageSize, cancellationToken));
}

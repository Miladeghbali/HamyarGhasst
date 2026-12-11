using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Common;
using HamyarGhasst.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HamyarGhasst.Application.Services;

public sealed record ExternalReportSummaryDto(
    ApiKeyOwnerType ScopeOwnerType,
    Guid ScopeOwnerId,
    string Currency,
    int TotalOrdersCount,
    int ApprovedOrdersCount,
    int CompletedOrdersCount,
    decimal TotalApprovedPrincipal,
    decimal TotalCollectedAmount,
    decimal TotalOutstandingAmount);

public sealed record ExternalReportDetailItemDto(
    Guid OrderId,
    string OrderNumber,
    string InvoiceReference,
    string OrganizationCode,
    string OrganizationName,
    string MerchantCode,
    string MerchantName,
    string EmployeeCode,
    string EmployeeFullName,
    decimal PrincipalAmount,
    int InstallmentCount,
    string Currency,
    InstallmentOrderStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ApprovedAtUtc);

public sealed class ExternalReportsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentContext _current;
    private readonly IAuditLogService _audit;

    public ExternalReportsService(IAppDbContext db, ICurrentContext current, IAuditLogService audit)
    {
        _db = db;
        _current = current;
        _audit = audit;
    }

    public async Task<AppResult<ExternalReportSummaryDto>> GetSummaryAsync(
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsApiKeyAuthenticated || !_current.ApiOwnerType.HasValue || !_current.ApiOwnerId.HasValue)
            return AppResult<ExternalReportSummaryDto>.Failure("UNAUTHORIZED", "احراز هویت کلید API الزامی است.", 401);

        var ownerType = _current.ApiOwnerType.Value;
        var ownerId = _current.ApiOwnerId.Value;

        var query = _db.InstallmentOrders
            .AsNoTracking()
            .Include(o => o.Schedules)
            .AsQueryable();

        query = ownerType == ApiKeyOwnerType.Merchant
            ? query.Where(o => o.MerchantId == ownerId)
            : query.Where(o => o.OrganizationId == ownerId);

        if (fromUtc.HasValue)
            query = query.Where(o => o.CreatedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue)
            query = query.Where(o => o.CreatedAtUtc <= toUtc.Value);

        var orders = await query.ToListAsync(cancellationToken);

        var activeOrders = orders.Where(o => o.Status is InstallmentOrderStatus.Approved or InstallmentOrderStatus.Completed).ToList();
        var totalCollected = activeOrders.SelectMany(o => o.Schedules).Sum(s => s.PaidAmount);
        var totalPrincipal = activeOrders.Sum(o => o.PrincipalAmount);

        await _audit.WriteAsync(
            "ExternalReportSummary",
            "Success",
            organizationId: ownerType == ApiKeyOwnerType.Organization ? ownerId : null,
            merchantId: ownerType == ApiKeyOwnerType.Merchant ? ownerId : null,
            cancellationToken: cancellationToken);

        return AppResult<ExternalReportSummaryDto>.Success(new ExternalReportSummaryDto(
            ownerType,
            ownerId,
            activeOrders.FirstOrDefault()?.Currency ?? "IRR",
            orders.Count,
            orders.Count(o => o.Status == InstallmentOrderStatus.Approved),
            orders.Count(o => o.Status == InstallmentOrderStatus.Completed),
            totalPrincipal,
            totalCollected,
            decimal.Max(0m, totalPrincipal - totalCollected)));
    }

    public async Task<AppResult<PagedResult<ExternalReportDetailItemDto>>> GetDetailsAsync(
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        InstallmentOrderStatus? status,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsApiKeyAuthenticated || !_current.ApiOwnerType.HasValue || !_current.ApiOwnerId.HasValue)
            return AppResult<PagedResult<ExternalReportDetailItemDto>>.Failure("UNAUTHORIZED", "احراز هویت کلید API الزامی است.", 401);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var ownerType = _current.ApiOwnerType.Value;
        var ownerId = _current.ApiOwnerId.Value;

        var query = _db.InstallmentOrders
            .AsNoTracking()
            .Include(o => o.Organization)
            .Include(o => o.Merchant)
            .Include(o => o.Employee)
            .AsQueryable();

        query = ownerType == ApiKeyOwnerType.Merchant
            ? query.Where(o => o.MerchantId == ownerId)
            : query.Where(o => o.OrganizationId == ownerId);

        if (fromUtc.HasValue)
            query = query.Where(o => o.CreatedAtUtc >= fromUtc.Value);
        if (toUtc.HasValue)
            query = query.Where(o => o.CreatedAtUtc <= toUtc.Value);
        if (status.HasValue)
            query = query.Where(o => o.Status == status.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(o => o.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(o => new ExternalReportDetailItemDto(
                o.Id,
                o.OrderNumber,
                o.InvoiceReference,
                o.Organization.Code,
                o.Organization.Name,
                o.Merchant.Code,
                o.Merchant.Name,
                o.Employee.EmployeeCode,
                o.Employee.FullName,
                o.PrincipalAmount,
                o.InstallmentCount,
                o.Currency,
                o.Status,
                o.CreatedAtUtc,
                o.ApprovedAtUtc))
            .ToListAsync(cancellationToken);

        return AppResult<PagedResult<ExternalReportDetailItemDto>>.Success(new PagedResult<ExternalReportDetailItemDto>(items, page, pageSize, total));
    }
}

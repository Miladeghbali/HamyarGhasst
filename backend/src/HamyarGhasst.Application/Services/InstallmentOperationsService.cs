using System.Globalization;
using System.Text;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Common;
using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HamyarGhasst.Application.Services;

public sealed record OrderListItemDto(
    Guid Id,
    string OrderNumber,
    string InvoiceReference,
    Guid OrganizationId,
    string OrganizationName,
    Guid MerchantId,
    string MerchantName,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeFullName,
    decimal PrincipalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    int InstallmentCount,
    string Currency,
    InstallmentOrderStatus Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ApprovedAtUtc);

public sealed record InstallmentReportItemDto(
    Guid ScheduleId,
    Guid OrderId,
    string OrderNumber,
    Guid OrganizationId,
    string OrganizationName,
    Guid OrganizationUnitId,
    string UnitName,
    Guid JobPositionId,
    string JobPositionTitle,
    Guid EmployeeId,
    string EmployeeCode,
    string EmployeeFullName,
    string MerchantName,
    int InstallmentNumber,
    int TotalInstallments,
    DateTimeOffset DueDateUtc,
    decimal Amount,
    decimal PaidAmount,
    decimal RemainingAmount,
    string Currency,
    InstallmentStatus Status,
    string? PayrollBatchRef);

public sealed record RecordPayrollDeductionRequest(
    Guid ScheduleId,
    PayrollDeductionResult Result,
    decimal DeductedAmount,
    string? PayrollReference,
    string? Notes);

public sealed record EmployeeDashboardDto(
    Guid EmployeeId,
    string EmployeeCode,
    string FullName,
    string OrganizationName,
    string UnitName,
    string JobPositionTitle,
    EmployeeStatus Status,
    decimal CreditLimit,
    decimal CommittedAmount,
    decimal AvailableCredit,
    bool HasOverdueInstallments,
    string Currency,
    IReadOnlyList<OrderListItemDto> Orders,
    IReadOnlyList<InstallmentReportItemDto> UpcomingInstallments);

public sealed record MerchantOrganizationBalanceDto(
    Guid MerchantId,
    string MerchantName,
    Guid OrganizationId,
    string OrganizationCode,
    string OrganizationName,
    int OrdersCount,
    decimal TotalSalesAmount,
    decimal SettledAmount,
    decimal RemainingBalance,
    decimal OverdueAmount,
    string Currency);

public sealed record OverviewStatsDto(
    string ScopeRole,
    string Currency,
    int OrganizationsCount,
    int MerchantsCount,
    int EmployeesCount,
    int ActiveOrdersCount,
    int PendingInstallmentsCount,
    int OverdueInstallmentsCount,
    decimal TotalPrincipalVolume,
    decimal TotalCollectedVolume,
    decimal TotalOutstandingVolume);

public sealed class InstallmentOperationsService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentContext _current;
    private readonly IAuditLogService _audit;

    public InstallmentOperationsService(IAppDbContext db, ICurrentContext current, IAuditLogService audit)
    {
        _db = db;
        _current = current;
        _audit = audit;
    }

    public async Task<AppResult<OverviewStatsDto>> GetOverviewStatsAsync(CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<OverviewStatsDto>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        var role = _current.UserRole.Value;
        var ordersQuery = _db.InstallmentOrders.AsNoTracking().Include(o => o.Schedules).AsQueryable();
        var schedulesQuery = _db.InstallmentSchedules.AsNoTracking().Include(s => s.InstallmentOrder).AsQueryable();

        int orgCount = 0, merchantCount = 0, empCount = 0;

        switch (role)
        {
            case UserRole.SystemAdmin:
                orgCount = await _db.Organizations.CountAsync(cancellationToken);
                merchantCount = await _db.Merchants.CountAsync(cancellationToken);
                empCount = await _db.Employees.CountAsync(cancellationToken);
                break;

            case UserRole.OrganizationAdmin:
            case UserRole.OrganizationFinance:
                if (!_current.UserOrganizationId.HasValue)
                    return AppResult<OverviewStatsDto>.Failure("FORBIDDEN", "سازمان نامشخص است.", 403);
                var orgId = _current.UserOrganizationId.Value;
                orgCount = 1;
                empCount = await _db.Employees.CountAsync(e => e.OrganizationId == orgId, cancellationToken);
                ordersQuery = ordersQuery.Where(o => o.OrganizationId == orgId);
                schedulesQuery = schedulesQuery.Where(s => s.InstallmentOrder.OrganizationId == orgId);
                break;

            case UserRole.Merchant:
                if (!_current.UserMerchantId.HasValue)
                    return AppResult<OverviewStatsDto>.Failure("FORBIDDEN", "فروشگاه نامشخص است.", 403);
                var mId = _current.UserMerchantId.Value;
                merchantCount = 1;
                ordersQuery = ordersQuery.Where(o => o.MerchantId == mId);
                schedulesQuery = schedulesQuery.Where(s => s.InstallmentOrder.MerchantId == mId);
                break;

            case UserRole.Employee:
                if (!_current.UserEmployeeId.HasValue)
                    return AppResult<OverviewStatsDto>.Failure("FORBIDDEN", "کارمند نامشخص است.", 403);
                var eId = _current.UserEmployeeId.Value;
                empCount = 1;
                ordersQuery = ordersQuery.Where(o => o.EmployeeId == eId);
                schedulesQuery = schedulesQuery.Where(s => s.InstallmentOrder.EmployeeId == eId);
                break;
        }

        var orders = await ordersQuery.Where(o => o.Status == InstallmentOrderStatus.Approved || o.Status == InstallmentOrderStatus.Completed).ToListAsync(cancellationToken);
        var schedules = await schedulesQuery.Where(s => s.InstallmentOrder.Status == InstallmentOrderStatus.Approved || s.InstallmentOrder.Status == InstallmentOrderStatus.Completed).ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var totalPrincipal = orders.Sum(o => o.PrincipalAmount);
        var totalCollected = schedules.Sum(s => s.PaidAmount);

        return AppResult<OverviewStatsDto>.Success(new OverviewStatsDto(
            role.ToString(),
            orders.FirstOrDefault()?.Currency ?? "IRR",
            orgCount,
            merchantCount,
            empCount,
            orders.Count(o => o.Status == InstallmentOrderStatus.Approved),
            schedules.Count(s => s.Status is InstallmentStatus.Pending or InstallmentStatus.PayrollDeductionFailed),
            schedules.Count(s => s.Status == InstallmentStatus.Overdue || (s.Status == InstallmentStatus.Pending && s.DueDateUtc < now)),
            totalPrincipal,
            totalCollected,
            decimal.Max(0m, totalPrincipal - totalCollected)));
    }

    public async Task<AppResult<PagedResult<OrderListItemDto>>> GetOrdersAsync(
        Guid? organizationId,
        Guid? merchantId,
        InstallmentOrderStatus? status,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<PagedResult<OrderListItemDto>>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.InstallmentOrders
            .AsNoTracking()
            .Include(o => o.Organization)
            .Include(o => o.Merchant)
            .Include(o => o.Employee)
            .Include(o => o.Schedules)
            .AsQueryable();

        var scopeCheck = ApplyTenantScopeToOrders(query, organizationId, merchantId);
        if (!scopeCheck.IsSuccess)
            return AppResult<PagedResult<OrderListItemDto>>.Failure(scopeCheck.Error!.Code, scopeCheck.Error.Message, scopeCheck.Error.StatusCode);

        query = scopeCheck.Value!;
        if (status.HasValue)
            query = query.Where(o => o.Status == status.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(o => o.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var dtos = items.Select(o =>
        {
            var paid = o.Schedules.Sum(s => s.PaidAmount);
            return new OrderListItemDto(
                o.Id,
                o.OrderNumber,
                o.InvoiceReference,
                o.OrganizationId,
                o.Organization.Name,
                o.MerchantId,
                o.Merchant.Name,
                o.EmployeeId,
                o.Employee.EmployeeCode,
                o.Employee.FullName,
                o.PrincipalAmount,
                paid,
                decimal.Max(0m, o.PrincipalAmount - paid),
                o.InstallmentCount,
                o.Currency,
                o.Status,
                o.CreatedAtUtc,
                o.ApprovedAtUtc);
        }).ToList();

        return AppResult<PagedResult<OrderListItemDto>>.Success(new PagedResult<OrderListItemDto>(dtos, page, pageSize, total));
    }

    public async Task<AppResult<PagedResult<InstallmentReportItemDto>>> GetInstallmentsAsync(
        Guid? organizationId,
        Guid? unitId,
        Guid? jobPositionId,
        Guid? employeeId,
        InstallmentStatus? status,
        DateTimeOffset? fromDueUtc,
        DateTimeOffset? toDueUtc,
        int page = 1,
        int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<PagedResult<InstallmentReportItemDto>>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var queryResult = BuildScopedSchedulesQuery(organizationId, unitId, jobPositionId, employeeId, status, fromDueUtc, toDueUtc);
        if (!queryResult.IsSuccess)
            return AppResult<PagedResult<InstallmentReportItemDto>>.Failure(queryResult.Error!.Code, queryResult.Error.Message, queryResult.Error.StatusCode);

        var query = queryResult.Value!;
        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderBy(s => s.DueDateUtc)
            .ThenBy(s => s.InstallmentNumber)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new InstallmentReportItemDto(
                s.Id,
                s.InstallmentOrderId,
                s.InstallmentOrder.OrderNumber,
                s.InstallmentOrder.OrganizationId,
                s.InstallmentOrder.Organization.Name,
                s.InstallmentOrder.Employee.OrganizationUnitId,
                s.InstallmentOrder.Employee.OrganizationUnit.Name,
                s.InstallmentOrder.Employee.JobPositionId,
                s.InstallmentOrder.Employee.JobPosition.Title,
                s.InstallmentOrder.EmployeeId,
                s.InstallmentOrder.Employee.EmployeeCode,
                s.InstallmentOrder.Employee.FullName,
                s.InstallmentOrder.Merchant.Name,
                s.InstallmentNumber,
                s.InstallmentOrder.InstallmentCount,
                s.DueDateUtc,
                s.Amount,
                s.PaidAmount,
                s.Amount - s.PaidAmount,
                s.Currency,
                s.Status,
                s.PayrollBatchRef))
            .ToListAsync(cancellationToken);

        return AppResult<PagedResult<InstallmentReportItemDto>>.Success(new PagedResult<InstallmentReportItemDto>(rows, page, pageSize, total));
    }

    public async Task<AppResult<InstallmentReportItemDto>> RecordPayrollDeductionAsync(
        RecordPayrollDeductionRequest request,
        CancellationToken cancellationToken = default)
    {
        if (_current.UserRole is not (UserRole.SystemAdmin or UserRole.OrganizationAdmin or UserRole.OrganizationFinance))
            return AppResult<InstallmentReportItemDto>.Failure("FORBIDDEN", "فقط امور مالی یا مدیر سازمان مجاز به ثبت کسر از حقوق است.", 403);

        var schedule = await _db.InstallmentSchedules
            .Include(s => s.InstallmentOrder)
                .ThenInclude(o => o.Schedules)
            .Include(s => s.InstallmentOrder)
                .ThenInclude(o => o.Organization)
            .Include(s => s.InstallmentOrder)
                .ThenInclude(o => o.Merchant)
            .Include(s => s.InstallmentOrder)
                .ThenInclude(o => o.Employee)
                    .ThenInclude(e => e.OrganizationUnit)
            .Include(s => s.InstallmentOrder)
                .ThenInclude(o => o.Employee)
                    .ThenInclude(e => e.JobPosition)
            .FirstOrDefaultAsync(s => s.Id == request.ScheduleId, cancellationToken);

        if (schedule is null)
            return AppResult<InstallmentReportItemDto>.Failure("SCHEDULE_NOT_FOUND", "قسط مورد نظر یافت نشد.", 404);

        if (_current.UserRole != UserRole.SystemAdmin && schedule.InstallmentOrder.OrganizationId != _current.UserOrganizationId)
            return AppResult<InstallmentReportItemDto>.Failure("FORBIDDEN_CROSS_TENANT", "دسترسی به اقساط سازمان دیگر مجاز نیست.", 403);

        if (schedule.InstallmentOrder.Status != InstallmentOrderStatus.Approved)
            return AppResult<InstallmentReportItemDto>.Failure("ORDER_NOT_APPROVED", "سفارش این قسط در وضعیت فعال نیست.", 400);

        var now = DateTimeOffset.UtcNow;
        var history = schedule.RecordPayrollResult(
            request.Result,
            request.DeductedAmount,
            request.PayrollReference,
            request.Notes,
            _current.UserId,
            now);

        _db.InstallmentStatusHistories.Add(history);
        _db.PayrollDeductionRecords.Add(new PayrollDeductionRecord(
            schedule.InstallmentOrder.OrganizationId,
            schedule.Id,
            schedule.DueDateUtc.Year,
            schedule.DueDateUtc.Month,
            request.Result,
            request.Result == PayrollDeductionResult.Succeeded ? schedule.Amount : request.DeductedAmount,
            request.PayrollReference,
            request.Notes,
            _current.UserId!.Value,
            now));

        schedule.InstallmentOrder.TryMarkCompleted(now);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(
            "PayrollDeductionRecorded",
            "Success",
            organizationId: schedule.InstallmentOrder.OrganizationId,
            entityType: "InstallmentSchedule",
            entityId: schedule.Id.ToString(),
            safeDetails: new { result = request.Result.ToString(), deductedAmount = request.DeductedAmount, payrollRef = request.PayrollReference },
            cancellationToken: cancellationToken);

        return AppResult<InstallmentReportItemDto>.Success(new InstallmentReportItemDto(
            schedule.Id,
            schedule.InstallmentOrderId,
            schedule.InstallmentOrder.OrderNumber,
            schedule.InstallmentOrder.OrganizationId,
            schedule.InstallmentOrder.Organization.Name,
            schedule.InstallmentOrder.Employee.OrganizationUnitId,
            schedule.InstallmentOrder.Employee.OrganizationUnit.Name,
            schedule.InstallmentOrder.Employee.JobPositionId,
            schedule.InstallmentOrder.Employee.JobPosition.Title,
            schedule.InstallmentOrder.EmployeeId,
            schedule.InstallmentOrder.Employee.EmployeeCode,
            schedule.InstallmentOrder.Employee.FullName,
            schedule.InstallmentOrder.Merchant.Name,
            schedule.InstallmentNumber,
            schedule.InstallmentOrder.InstallmentCount,
            schedule.DueDateUtc,
            schedule.Amount,
            schedule.PaidAmount,
            schedule.RemainingAmount,
            schedule.Currency,
            schedule.Status,
            schedule.PayrollBatchRef));
    }

    public async Task<AppResult<byte[]>> ExportInstallmentsCsvAsync(
        Guid? organizationId,
        Guid? unitId,
        Guid? jobPositionId,
        Guid? employeeId,
        InstallmentStatus? status,
        DateTimeOffset? fromDueUtc,
        DateTimeOffset? toDueUtc,
        CancellationToken cancellationToken = default)
    {
        if (_current.UserRole is not (UserRole.SystemAdmin or UserRole.OrganizationAdmin or UserRole.OrganizationFinance))
            return AppResult<byte[]>.Failure("FORBIDDEN", "خروجی فایل اقساط فقط برای نقش‌های مجاز سازمانی و مدیر سامانه فعال است.", 403);

        var res = await GetInstallmentsAsync(organizationId, unitId, jobPositionId, employeeId, status, fromDueUtc, toDueUtc, page: 1, pageSize: 200, cancellationToken);
        if (!res.IsSuccess)
            return AppResult<byte[]>.Failure(res.Error!.Code, res.Error.Message, res.Error.StatusCode);

        var sb = new StringBuilder();
        sb.AppendLine("شماره سفارش,سازمان,واحد,سمت,کد پرسنلی,نام کارمند,فروشگاه,شماره قسط,کل اقساط,سررسید UTC,مبلغ قسط,پرداخت‌شده,مانده,واحد پول,وضعیت,مرجع حقوق");
        foreach (var r in res.Value!.Items)
        {
            sb.AppendLine(string.Join(",",
                CsvCell(r.OrderNumber),
                CsvCell(r.OrganizationName),
                CsvCell(r.UnitName),
                CsvCell(r.JobPositionTitle),
                CsvCell(r.EmployeeCode),
                CsvCell(r.EmployeeFullName),
                CsvCell(r.MerchantName),
                r.InstallmentNumber.ToString(CultureInfo.InvariantCulture),
                r.TotalInstallments.ToString(CultureInfo.InvariantCulture),
                CsvCell(r.DueDateUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                r.Amount.ToString("0.##", CultureInfo.InvariantCulture),
                r.PaidAmount.ToString("0.##", CultureInfo.InvariantCulture),
                r.RemainingAmount.ToString("0.##", CultureInfo.InvariantCulture),
                CsvCell(r.Currency),
                CsvCell(r.Status.ToString()),
                CsvCell(r.PayrollBatchRef ?? string.Empty)));
        }

        await _audit.WriteAsync("InstallmentsCsvExported", "Success", organizationId: organizationId ?? _current.UserOrganizationId, safeDetails: new { rows = res.Value.Items.Count }, cancellationToken: cancellationToken);

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(sb.ToString());
        var combined = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, combined, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, combined, preamble.Length, body.Length);
        return AppResult<byte[]>.Success(combined);
    }

    public async Task<AppResult<EmployeeDashboardDto>> GetMyEmployeeDashboardAsync(CancellationToken cancellationToken = default)
    {
        if (_current.UserRole != UserRole.Employee || !_current.UserEmployeeId.HasValue)
            return AppResult<EmployeeDashboardDto>.Failure("FORBIDDEN", "این گزارش فقط برای کارمند است.", 403);

        var employee = await _db.Employees
            .AsNoTracking()
            .Include(e => e.Organization)
            .Include(e => e.OrganizationUnit)
            .Include(e => e.JobPosition)
            .Include(e => e.Orders)
                .ThenInclude(o => o.Merchant)
            .Include(e => e.Orders)
                .ThenInclude(o => o.Schedules)
            .FirstOrDefaultAsync(e => e.Id == _current.UserEmployeeId.Value, cancellationToken);

        if (employee is null)
            return AppResult<EmployeeDashboardDto>.Failure("EMP_NOT_FOUND", "پروفایل کارمند یافت نشد.", 404);

        var now = DateTimeOffset.UtcNow;
        var summary = InstallmentCalculator.ComputeCreditSummary(employee.CreditLimit, employee.Currency, employee.Orders, now);

        var orders = employee.Orders
            .OrderByDescending(o => o.CreatedAtUtc)
            .Select(o =>
            {
                var paid = o.Schedules.Sum(s => s.PaidAmount);
                return new OrderListItemDto(
                    o.Id,
                    o.OrderNumber,
                    o.InvoiceReference,
                    o.OrganizationId,
                    employee.Organization.Name,
                    o.MerchantId,
                    o.Merchant.Name,
                    employee.Id,
                    employee.EmployeeCode,
                    employee.FullName,
                    o.PrincipalAmount,
                    paid,
                    decimal.Max(0m, o.PrincipalAmount - paid),
                    o.InstallmentCount,
                    o.Currency,
                    o.Status,
                    o.CreatedAtUtc,
                    o.ApprovedAtUtc);
            }).ToList();

        var schedules = employee.Orders
            .Where(o => o.Status is InstallmentOrderStatus.Approved or InstallmentOrderStatus.Completed)
            .SelectMany(o => o.Schedules.Select(s => new InstallmentReportItemDto(
                s.Id,
                o.Id,
                o.OrderNumber,
                o.OrganizationId,
                employee.Organization.Name,
                employee.OrganizationUnitId,
                employee.OrganizationUnit.Name,
                employee.JobPositionId,
                employee.JobPosition.Title,
                employee.Id,
                employee.EmployeeCode,
                employee.FullName,
                o.Merchant.Name,
                s.InstallmentNumber,
                o.InstallmentCount,
                s.DueDateUtc,
                s.Amount,
                s.PaidAmount,
                s.RemainingAmount,
                s.Currency,
                s.Status,
                s.PayrollBatchRef)))
            .OrderBy(s => s.DueDateUtc)
            .ToList();

        return AppResult<EmployeeDashboardDto>.Success(new EmployeeDashboardDto(
            employee.Id,
            employee.EmployeeCode,
            employee.FullName,
            employee.Organization.Name,
            employee.OrganizationUnit.Name,
            employee.JobPosition.Title,
            employee.Status,
            summary.CreditLimit,
            summary.CommittedAmount,
            summary.AvailableCredit,
            summary.HasOverdueInstallments,
            employee.Currency,
            orders,
            schedules));
    }

    public async Task<AppResult<IReadOnlyList<MerchantOrganizationBalanceDto>>> GetMerchantOrganizationBalancesAsync(
        Guid? merchantId = null,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<IReadOnlyList<MerchantOrganizationBalanceDto>>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        if (_current.UserRole.Value is not (UserRole.SystemAdmin or UserRole.Merchant))
            return AppResult<IReadOnlyList<MerchantOrganizationBalanceDto>>.Failure("FORBIDDEN", "این گزارش فقط برای فروشگاه یا مدیر سامانه است.", 403);

        var query = _db.InstallmentOrders
            .AsNoTracking()
            .Include(o => o.Merchant)
            .Include(o => o.Organization)
            .Include(o => o.Schedules)
            .Where(o => o.Status == InstallmentOrderStatus.Approved || o.Status == InstallmentOrderStatus.Completed);

        if (_current.UserRole.Value == UserRole.Merchant)
        {
            if (!_current.UserMerchantId.HasValue)
                return AppResult<IReadOnlyList<MerchantOrganizationBalanceDto>>.Failure("FORBIDDEN", "فروشگاه کاربر مشخص نیست.", 403);
            if (merchantId.HasValue && merchantId.Value != _current.UserMerchantId.Value)
                return AppResult<IReadOnlyList<MerchantOrganizationBalanceDto>>.Failure("FORBIDDEN_CROSS_TENANT", "دسترسی به حساب فروشگاه دیگر مجاز نیست.", 403);

            query = query.Where(o => o.MerchantId == _current.UserMerchantId.Value);
        }
        else if (merchantId.HasValue)
        {
            query = query.Where(o => o.MerchantId == merchantId.Value);
        }

        var orders = await query.ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;

        var grouped = orders
            .GroupBy(o => new { o.MerchantId, MerchantName = o.Merchant.Name, o.OrganizationId, o.Organization.Code, OrganizationName = o.Organization.Name, o.Currency })
            .Select(g =>
            {
                var totalSales = g.Sum(x => x.PrincipalAmount);
                var settled = g.SelectMany(x => x.Schedules).Sum(s => s.PaidAmount);
                var overdue = g.SelectMany(x => x.Schedules)
                    .Where(s => !s.IsSettled && (s.Status == InstallmentStatus.Overdue || (s.Status == InstallmentStatus.Pending && s.DueDateUtc < now)))
                    .Sum(s => s.RemainingAmount);

                return new MerchantOrganizationBalanceDto(
                    g.Key.MerchantId,
                    g.Key.MerchantName,
                    g.Key.OrganizationId,
                    g.Key.Code,
                    g.Key.OrganizationName,
                    g.Count(),
                    decimal.Round(totalSales, 2, MidpointRounding.AwayFromZero),
                    decimal.Round(settled, 2, MidpointRounding.AwayFromZero),
                    decimal.Round(decimal.Max(0m, totalSales - settled), 2, MidpointRounding.AwayFromZero),
                    decimal.Round(overdue, 2, MidpointRounding.AwayFromZero),
                    g.Key.Currency);
            })
            .OrderByDescending(x => x.RemainingBalance)
            .ThenBy(x => x.OrganizationName)
            .ToList();

        return AppResult<IReadOnlyList<MerchantOrganizationBalanceDto>>.Success(grouped);
    }

    private AppResult<IQueryable<InstallmentOrder>> ApplyTenantScopeToOrders(
        IQueryable<InstallmentOrder> query,
        Guid? requestedOrgId,
        Guid? requestedMerchantId)
    {
        switch (_current.UserRole!.Value)
        {
            case UserRole.SystemAdmin:
                if (requestedOrgId.HasValue) query = query.Where(o => o.OrganizationId == requestedOrgId.Value);
                if (requestedMerchantId.HasValue) query = query.Where(o => o.MerchantId == requestedMerchantId.Value);
                return AppResult<IQueryable<InstallmentOrder>>.Success(query);

            case UserRole.OrganizationAdmin:
            case UserRole.OrganizationFinance:
                if (!_current.UserOrganizationId.HasValue)
                    return AppResult<IQueryable<InstallmentOrder>>.Failure("FORBIDDEN", "سازمان نامشخص است.", 403);
                if (requestedOrgId.HasValue && requestedOrgId.Value != _current.UserOrganizationId.Value)
                    return AppResult<IQueryable<InstallmentOrder>>.Failure("FORBIDDEN_CROSS_TENANT", "دسترسی به سفارش‌های سازمان دیگر مجاز نیست.", 403);
                query = query.Where(o => o.OrganizationId == _current.UserOrganizationId.Value);
                if (requestedMerchantId.HasValue) query = query.Where(o => o.MerchantId == requestedMerchantId.Value);
                return AppResult<IQueryable<InstallmentOrder>>.Success(query);

            case UserRole.Merchant:
                if (!_current.UserMerchantId.HasValue)
                    return AppResult<IQueryable<InstallmentOrder>>.Failure("FORBIDDEN", "فروشگاه نامشخص است.", 403);
                if (requestedMerchantId.HasValue && requestedMerchantId.Value != _current.UserMerchantId.Value)
                    return AppResult<IQueryable<InstallmentOrder>>.Failure("FORBIDDEN_CROSS_TENANT", "دسترسی به سفارش‌های فروشگاه دیگر مجاز نیست.", 403);
                query = query.Where(o => o.MerchantId == _current.UserMerchantId.Value);
                return AppResult<IQueryable<InstallmentOrder>>.Success(query);

            case UserRole.Employee:
                if (!_current.UserEmployeeId.HasValue)
                    return AppResult<IQueryable<InstallmentOrder>>.Failure("FORBIDDEN", "کارمند نامشخص است.", 403);
                query = query.Where(o => o.EmployeeId == _current.UserEmployeeId.Value);
                return AppResult<IQueryable<InstallmentOrder>>.Success(query);

            default:
                return AppResult<IQueryable<InstallmentOrder>>.Failure("FORBIDDEN", "دسترسی مجاز نیست.", 403);
        }
    }

    private AppResult<IQueryable<InstallmentSchedule>> BuildScopedSchedulesQuery(
        Guid? organizationId,
        Guid? unitId,
        Guid? jobPositionId,
        Guid? employeeId,
        InstallmentStatus? status,
        DateTimeOffset? fromDueUtc,
        DateTimeOffset? toDueUtc)
    {
        var query = _db.InstallmentSchedules
            .AsNoTracking()
            .Include(s => s.InstallmentOrder)
                .ThenInclude(o => o.Organization)
            .Include(s => s.InstallmentOrder)
                .ThenInclude(o => o.Merchant)
            .Include(s => s.InstallmentOrder)
                .ThenInclude(o => o.Employee)
                    .ThenInclude(e => e.OrganizationUnit)
            .Include(s => s.InstallmentOrder)
                .ThenInclude(o => o.Employee)
                    .ThenInclude(e => e.JobPosition)
            .Where(s => s.InstallmentOrder.Status == InstallmentOrderStatus.Approved || s.InstallmentOrder.Status == InstallmentOrderStatus.Completed);

        switch (_current.UserRole!.Value)
        {
            case UserRole.SystemAdmin:
                if (organizationId.HasValue) query = query.Where(s => s.InstallmentOrder.OrganizationId == organizationId.Value);
                break;

            case UserRole.OrganizationAdmin:
            case UserRole.OrganizationFinance:
                if (!_current.UserOrganizationId.HasValue)
                    return AppResult<IQueryable<InstallmentSchedule>>.Failure("FORBIDDEN", "سازمان نامشخص است.", 403);
                if (organizationId.HasValue && organizationId.Value != _current.UserOrganizationId.Value)
                    return AppResult<IQueryable<InstallmentSchedule>>.Failure("FORBIDDEN_CROSS_TENANT", "دسترسی به اقساط سازمان دیگر مجاز نیست.", 403);
                query = query.Where(s => s.InstallmentOrder.OrganizationId == _current.UserOrganizationId.Value);
                break;

            case UserRole.Merchant:
                if (!_current.UserMerchantId.HasValue)
                    return AppResult<IQueryable<InstallmentSchedule>>.Failure("FORBIDDEN", "فروشگاه نامشخص است.", 403);
                query = query.Where(s => s.InstallmentOrder.MerchantId == _current.UserMerchantId.Value);
                break;

            case UserRole.Employee:
                if (!_current.UserEmployeeId.HasValue)
                    return AppResult<IQueryable<InstallmentSchedule>>.Failure("FORBIDDEN", "کارمند نامشخص است.", 403);
                query = query.Where(s => s.InstallmentOrder.EmployeeId == _current.UserEmployeeId.Value);
                break;
        }

        if (unitId.HasValue) query = query.Where(s => s.InstallmentOrder.Employee.OrganizationUnitId == unitId.Value);
        if (jobPositionId.HasValue) query = query.Where(s => s.InstallmentOrder.Employee.JobPositionId == jobPositionId.Value);
        if (employeeId.HasValue) query = query.Where(s => s.InstallmentOrder.EmployeeId == employeeId.Value);
        if (status.HasValue) query = query.Where(s => s.Status == status.Value);
        if (fromDueUtc.HasValue) query = query.Where(s => s.DueDateUtc >= fromDueUtc.Value);
        if (toDueUtc.HasValue) query = query.Where(s => s.DueDateUtc <= toDueUtc.Value);

        return AppResult<IQueryable<InstallmentSchedule>>.Success(query);
    }

    /// <summary>
    /// Escapes CSV cell and mitigates spreadsheet formula injection (=, +, -, @, \t, \r).
    /// </summary>
    private static string CsvCell(string value)
    {
        if (string.IsNullOrEmpty(value))
            return "\"\"";

        var safe = value;
        if (safe[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            safe = "'" + safe;

        safe = safe.Replace("\"", "\"\"");
        return $"\"{safe}\"";
    }
}

using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Common;
using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HamyarGhasst.Application.Services;

public sealed record OrganizationDto(Guid Id, string Code, string Name, string NationalId, string? ContactPhone, string? Address, bool IsActive, DateTimeOffset CreatedAtUtc);
public sealed record CreateOrganizationRequest(string Code, string Name, string NationalId, string? ContactPhone, string? Address);

public sealed record OrganizationUnitDto(Guid Id, Guid OrganizationId, string Code, string Name, Guid? ParentUnitId, bool IsActive);
public sealed record CreateOrganizationUnitRequest(Guid? OrganizationId, string Code, string Name, Guid? ParentUnitId);

public sealed record JobPositionDto(Guid Id, Guid OrganizationId, string Code, string Title, decimal DefaultCreditLimit, string Currency, bool IsActive);
public sealed record CreateJobPositionRequest(Guid? OrganizationId, string Code, string Title, decimal DefaultCreditLimit, string Currency = "IRR");

public sealed record EmployeeDto(
    Guid Id,
    Guid OrganizationId,
    string OrganizationName,
    Guid OrganizationUnitId,
    string UnitName,
    Guid JobPositionId,
    string JobPositionTitle,
    string EmployeeCode,
    string FullName,
    string NationalCode,
    string MobileNumber,
    decimal CreditLimit,
    decimal CommittedAmount,
    decimal AvailableCredit,
    string Currency,
    EmployeeStatus Status);

public sealed record CreateEmployeeRequest(
    Guid? OrganizationId,
    Guid OrganizationUnitId,
    Guid JobPositionId,
    string EmployeeCode,
    string FullName,
    string NationalCode,
    string MobileNumber,
    decimal? CreditLimit);

public sealed record UpdateEmployeeRequest(
    Guid OrganizationUnitId,
    Guid JobPositionId,
    string FullName,
    string MobileNumber,
    decimal CreditLimit,
    EmployeeStatus Status);

public sealed record MerchantDto(Guid Id, string Code, string Name, string? TradeName, string NationalId, string? Category, string? SettlementIban, string? ContactPhone, bool IsActive);
public sealed record CreateMerchantRequest(string Code, string Name, string NationalId, string? TradeName, string? Category, string? SettlementIban, string? ContactPhone);

public sealed class OrganizationManagementService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentContext _current;
    private readonly IAuditLogService _audit;

    public OrganizationManagementService(IAppDbContext db, ICurrentContext current, IAuditLogService audit)
    {
        _db = db;
        _current = current;
        _audit = audit;
    }

    public async Task<AppResult<IReadOnlyList<OrganizationDto>>> GetOrganizationsAsync(CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<IReadOnlyList<OrganizationDto>>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        var query = _db.Organizations.AsNoTracking();

        if (_current.UserRole.Value != UserRole.SystemAdmin)
        {
            if (!_current.UserOrganizationId.HasValue)
                return AppResult<IReadOnlyList<OrganizationDto>>.Failure("FORBIDDEN", "دسترسی به سازمان‌ها مجاز نیست.", 403);
            query = query.Where(o => o.Id == _current.UserOrganizationId.Value);
        }

        var items = await query
            .OrderBy(o => o.Name)
            .Select(o => new OrganizationDto(o.Id, o.Code, o.Name, o.NationalId, o.ContactPhone, o.Address, o.IsActive, o.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return AppResult<IReadOnlyList<OrganizationDto>>.Success(items);
    }

    public async Task<AppResult<OrganizationDto>> CreateOrganizationAsync(CreateOrganizationRequest request, CancellationToken cancellationToken = default)
    {
        if (_current.UserRole != UserRole.SystemAdmin)
            return AppResult<OrganizationDto>.Failure("FORBIDDEN", "فقط مدیر سامانه مجاز به ثبت سازمان است.", 403);

        var org = new Organization(request.Code, request.Name, request.NationalId, request.ContactPhone, request.Address);
        var exists = await _db.Organizations.AnyAsync(o => o.Code == org.Code || o.NationalId == org.NationalId, cancellationToken);
        if (exists)
            return AppResult<OrganizationDto>.Failure("ORG_DUPLICATE", "سازمانی با این کد یا شناسه ملی قبلاً ثبت شده است.", 409);

        _db.Organizations.Add(org);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync("OrganizationCreated", "Success", organizationId: org.Id, entityType: "Organization", entityId: org.Id.ToString(), cancellationToken: cancellationToken);

        return AppResult<OrganizationDto>.Success(new OrganizationDto(org.Id, org.Code, org.Name, org.NationalId, org.ContactPhone, org.Address, org.IsActive, org.CreatedAtUtc));
    }

    public async Task<AppResult<IReadOnlyList<OrganizationUnitDto>>> GetUnitsAsync(Guid? organizationId, CancellationToken cancellationToken = default)
    {
        var scopedOrgId = ResolveScopedOrganizationId(organizationId);
        if (!scopedOrgId.IsSuccess)
            return AppResult<IReadOnlyList<OrganizationUnitDto>>.Failure(scopedOrgId.Error!.Code, scopedOrgId.Error.Message, scopedOrgId.Error.StatusCode);

        var query = _db.OrganizationUnits.AsNoTracking();
        if (scopedOrgId.Value.HasValue)
            query = query.Where(u => u.OrganizationId == scopedOrgId.Value.Value);

        var items = await query
            .OrderBy(u => u.Name)
            .Select(u => new OrganizationUnitDto(u.Id, u.OrganizationId, u.Code, u.Name, u.ParentUnitId, u.IsActive))
            .ToListAsync(cancellationToken);

        return AppResult<IReadOnlyList<OrganizationUnitDto>>.Success(items);
    }

    public async Task<AppResult<OrganizationUnitDto>> CreateUnitAsync(CreateOrganizationUnitRequest request, CancellationToken cancellationToken = default)
    {
        if (_current.UserRole is not (UserRole.SystemAdmin or UserRole.OrganizationAdmin))
            return AppResult<OrganizationUnitDto>.Failure("FORBIDDEN", "مجاز به ثبت واحد سازمانی نیستید.", 403);

        var orgId = _current.UserRole == UserRole.SystemAdmin
            ? request.OrganizationId ?? Guid.Empty
            : _current.UserOrganizationId ?? Guid.Empty;

        if (orgId == Guid.Empty)
            return AppResult<OrganizationUnitDto>.Failure("ORG_REQUIRED", "شناسه سازمان الزامی است.", 400);

        var orgExists = await _db.Organizations.AnyAsync(o => o.Id == orgId, cancellationToken);
        if (!orgExists)
            return AppResult<OrganizationUnitDto>.Failure("ORG_NOT_FOUND", "سازمان یافت نشد.", 404);

        var unit = new OrganizationUnit(orgId, request.Code, request.Name, request.ParentUnitId);
        if (await _db.OrganizationUnits.AnyAsync(u => u.OrganizationId == orgId && u.Code == unit.Code, cancellationToken))
            return AppResult<OrganizationUnitDto>.Failure("UNIT_DUPLICATE", "واحدی با این کد در سازمان وجود دارد.", 409);

        _db.OrganizationUnits.Add(unit);
        await _db.SaveChangesAsync(cancellationToken);
        return AppResult<OrganizationUnitDto>.Success(new OrganizationUnitDto(unit.Id, unit.OrganizationId, unit.Code, unit.Name, unit.ParentUnitId, unit.IsActive));
    }

    public async Task<AppResult<IReadOnlyList<JobPositionDto>>> GetPositionsAsync(Guid? organizationId, CancellationToken cancellationToken = default)
    {
        var scopedOrgId = ResolveScopedOrganizationId(organizationId);
        if (!scopedOrgId.IsSuccess)
            return AppResult<IReadOnlyList<JobPositionDto>>.Failure(scopedOrgId.Error!.Code, scopedOrgId.Error.Message, scopedOrgId.Error.StatusCode);

        var query = _db.JobPositions.AsNoTracking();
        if (scopedOrgId.Value.HasValue)
            query = query.Where(p => p.OrganizationId == scopedOrgId.Value.Value);

        var items = await query
            .OrderBy(p => p.Title)
            .Select(p => new JobPositionDto(p.Id, p.OrganizationId, p.Code, p.Title, p.DefaultCreditLimit, p.Currency, p.IsActive))
            .ToListAsync(cancellationToken);

        return AppResult<IReadOnlyList<JobPositionDto>>.Success(items);
    }

    public async Task<AppResult<JobPositionDto>> CreatePositionAsync(CreateJobPositionRequest request, CancellationToken cancellationToken = default)
    {
        if (_current.UserRole is not (UserRole.SystemAdmin or UserRole.OrganizationAdmin))
            return AppResult<JobPositionDto>.Failure("FORBIDDEN", "مجاز به ثبت سمت سازمانی نیستید.", 403);

        var orgId = _current.UserRole == UserRole.SystemAdmin
            ? request.OrganizationId ?? Guid.Empty
            : _current.UserOrganizationId ?? Guid.Empty;

        if (orgId == Guid.Empty)
            return AppResult<JobPositionDto>.Failure("ORG_REQUIRED", "شناسه سازمان الزامی است.", 400);

        var position = new JobPosition(orgId, request.Code, request.Title, request.DefaultCreditLimit, request.Currency);
        if (await _db.JobPositions.AnyAsync(p => p.OrganizationId == orgId && p.Code == position.Code, cancellationToken))
            return AppResult<JobPositionDto>.Failure("POS_DUPLICATE", "سمتی با این کد در سازمان وجود دارد.", 409);

        _db.JobPositions.Add(position);
        await _db.SaveChangesAsync(cancellationToken);
        return AppResult<JobPositionDto>.Success(new JobPositionDto(position.Id, position.OrganizationId, position.Code, position.Title, position.DefaultCreditLimit, position.Currency, position.IsActive));
    }

    public async Task<AppResult<IReadOnlyList<EmployeeDto>>> GetEmployeesAsync(Guid? organizationId, Guid? unitId, string? search, CancellationToken cancellationToken = default)
    {
        if (_current.UserRole is not (UserRole.SystemAdmin or UserRole.OrganizationAdmin or UserRole.OrganizationFinance))
            return AppResult<IReadOnlyList<EmployeeDto>>.Failure("FORBIDDEN", "مجاز به مشاهده فهرست کارکنان نیستید.", 403);

        var scopedOrgId = ResolveScopedOrganizationId(organizationId);
        if (!scopedOrgId.IsSuccess)
            return AppResult<IReadOnlyList<EmployeeDto>>.Failure(scopedOrgId.Error!.Code, scopedOrgId.Error.Message, scopedOrgId.Error.StatusCode);

        var query = _db.Employees
            .AsNoTracking()
            .Include(e => e.Organization)
            .Include(e => e.OrganizationUnit)
            .Include(e => e.JobPosition)
            .Include(e => e.Orders)
                .ThenInclude(o => o.Schedules)
            .AsQueryable();

        if (scopedOrgId.Value.HasValue)
            query = query.Where(e => e.OrganizationId == scopedOrgId.Value.Value);

        if (unitId.HasValue)
            query = query.Where(e => e.OrganizationUnitId == unitId.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => e.FullName.Contains(term) || e.EmployeeCode.Contains(term) || e.NationalCode.Contains(term));
        }

        var now = DateTimeOffset.UtcNow;
        var list = await query.OrderBy(e => e.FullName).ToListAsync(cancellationToken);

        var result = list.Select(e =>
        {
            var credit = InstallmentCalculator.ComputeCreditSummary(e.CreditLimit, e.Currency, e.Orders, now);
            return new EmployeeDto(
                e.Id,
                e.OrganizationId,
                e.Organization.Name,
                e.OrganizationUnitId,
                e.OrganizationUnit.Name,
                e.JobPositionId,
                e.JobPosition.Title,
                e.EmployeeCode,
                e.FullName,
                e.NationalCode,
                e.MobileNumber,
                credit.CreditLimit,
                credit.CommittedAmount,
                credit.AvailableCredit,
                e.Currency,
                e.Status);
        }).ToList();

        return AppResult<IReadOnlyList<EmployeeDto>>.Success(result);
    }

    public async Task<AppResult<EmployeeDto>> CreateEmployeeAsync(CreateEmployeeRequest request, CancellationToken cancellationToken = default)
    {
        if (_current.UserRole is not (UserRole.SystemAdmin or UserRole.OrganizationAdmin))
            return AppResult<EmployeeDto>.Failure("FORBIDDEN", "مجاز به ثبت کارمند نیستید.", 403);

        var orgId = _current.UserRole == UserRole.SystemAdmin
            ? request.OrganizationId ?? Guid.Empty
            : _current.UserOrganizationId ?? Guid.Empty;

        if (orgId == Guid.Empty)
            return AppResult<EmployeeDto>.Failure("ORG_REQUIRED", "شناسه سازمان الزامی است.", 400);

        var unit = await _db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == request.OrganizationUnitId && u.OrganizationId == orgId, cancellationToken);
        if (unit is null)
            return AppResult<EmployeeDto>.Failure("UNIT_NOT_FOUND", "واحد سازمانی در این سازمان یافت نشد.", 404);

        var position = await _db.JobPositions.FirstOrDefaultAsync(p => p.Id == request.JobPositionId && p.OrganizationId == orgId, cancellationToken);
        if (position is null)
            return AppResult<EmployeeDto>.Failure("POS_NOT_FOUND", "سمت سازمانی در این سازمان یافت نشد.", 404);

        var creditLimit = request.CreditLimit ?? position.DefaultCreditLimit;
        var employee = new Employee(
            orgId,
            unit.Id,
            position.Id,
            request.EmployeeCode,
            request.FullName,
            request.NationalCode,
            request.MobileNumber,
            creditLimit,
            position.Currency);

        var duplicate = await _db.Employees.AnyAsync(
            e => e.OrganizationId == orgId && (e.EmployeeCode == employee.EmployeeCode || e.NationalCode == employee.NationalCode),
            cancellationToken);

        if (duplicate)
            return AppResult<EmployeeDto>.Failure("EMP_DUPLICATE", "کارمندی با این کد پرسنلی یا شماره ملی در سازمان وجود دارد.", 409);

        _db.Employees.Add(employee);
        await _db.SaveChangesAsync(cancellationToken);

        var org = await _db.Organizations.AsNoTracking().FirstAsync(o => o.Id == orgId, cancellationToken);
        await _audit.WriteAsync("EmployeeCreated", "Success", organizationId: orgId, entityType: "Employee", entityId: employee.Id.ToString(), cancellationToken: cancellationToken);

        return AppResult<EmployeeDto>.Success(new EmployeeDto(
            employee.Id,
            orgId,
            org.Name,
            unit.Id,
            unit.Name,
            position.Id,
            position.Title,
            employee.EmployeeCode,
            employee.FullName,
            employee.NationalCode,
            employee.MobileNumber,
            employee.CreditLimit,
            0m,
            employee.CreditLimit,
            employee.Currency,
            employee.Status));
    }

    public async Task<AppResult<EmployeeDto>> UpdateEmployeeAsync(Guid employeeId, UpdateEmployeeRequest request, CancellationToken cancellationToken = default)
    {
        if (_current.UserRole is not (UserRole.SystemAdmin or UserRole.OrganizationAdmin))
            return AppResult<EmployeeDto>.Failure("FORBIDDEN", "مجاز به ویرایش کارمند نیستید.", 403);

        var query = _db.Employees
            .Include(e => e.Organization)
            .Include(e => e.Orders)
                .ThenInclude(o => o.Schedules)
            .Where(e => e.Id == employeeId);

        if (_current.UserRole != UserRole.SystemAdmin)
            query = query.Where(e => e.OrganizationId == _current.UserOrganizationId);

        var employee = await query.FirstOrDefaultAsync(cancellationToken);
        if (employee is null)
            return AppResult<EmployeeDto>.Failure("EMP_NOT_FOUND", "کارمند در محدوده دسترسی شما یافت نشد.", 404);

        var unit = await _db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == request.OrganizationUnitId && u.OrganizationId == employee.OrganizationId, cancellationToken);
        var pos = await _db.JobPositions.FirstOrDefaultAsync(p => p.Id == request.JobPositionId && p.OrganizationId == employee.OrganizationId, cancellationToken);
        if (unit is null || pos is null)
            return AppResult<EmployeeDto>.Failure("ORG_ASSIGNMENT_INVALID", "واحد سازمانی یا سمت متعلق به سازمان کارمند نیست.", 400);

        employee.UpdateProfile(unit.Id, pos.Id, request.FullName, request.MobileNumber, request.CreditLimit, request.Status);
        await _db.SaveChangesAsync(cancellationToken);

        var credit = InstallmentCalculator.ComputeCreditSummary(employee.CreditLimit, employee.Currency, employee.Orders, DateTimeOffset.UtcNow);
        await _audit.WriteAsync("EmployeeUpdated", "Success", organizationId: employee.OrganizationId, entityType: "Employee", entityId: employee.Id.ToString(), cancellationToken: cancellationToken);

        return AppResult<EmployeeDto>.Success(new EmployeeDto(
            employee.Id,
            employee.OrganizationId,
            employee.Organization.Name,
            unit.Id,
            unit.Name,
            pos.Id,
            pos.Title,
            employee.EmployeeCode,
            employee.FullName,
            employee.NationalCode,
            employee.MobileNumber,
            credit.CreditLimit,
            credit.CommittedAmount,
            credit.AvailableCredit,
            employee.Currency,
            employee.Status));
    }

    public async Task<AppResult<IReadOnlyList<MerchantDto>>> GetMerchantsAsync(CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<IReadOnlyList<MerchantDto>>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        var query = _db.Merchants.AsNoTracking();
        if (_current.UserRole == UserRole.Merchant)
            query = query.Where(m => m.Id == _current.UserMerchantId);
        else if (_current.UserRole != UserRole.SystemAdmin)
            return AppResult<IReadOnlyList<MerchantDto>>.Failure("FORBIDDEN", "دسترسی به فهرست فروشگاه‌ها مجاز نیست.", 403);

        var items = await query
            .OrderBy(m => m.Name)
            .Select(m => new MerchantDto(m.Id, m.Code, m.Name, m.TradeName, m.NationalId, m.Category, m.SettlementIban, m.ContactPhone, m.IsActive))
            .ToListAsync(cancellationToken);

        return AppResult<IReadOnlyList<MerchantDto>>.Success(items);
    }

    public async Task<AppResult<MerchantDto>> CreateMerchantAsync(CreateMerchantRequest request, CancellationToken cancellationToken = default)
    {
        if (_current.UserRole != UserRole.SystemAdmin)
            return AppResult<MerchantDto>.Failure("FORBIDDEN", "فقط مدیر سامانه مجاز به ثبت فروشگاه است.", 403);

        var merchant = new Merchant(request.Code, request.Name, request.NationalId, request.TradeName, request.Category, request.SettlementIban, request.ContactPhone);
        if (await _db.Merchants.AnyAsync(m => m.Code == merchant.Code || m.NationalId == merchant.NationalId, cancellationToken))
            return AppResult<MerchantDto>.Failure("MERCHANT_DUPLICATE", "فروشگاهی با این کد یا شناسه قبلاً ثبت شده است.", 409);

        _db.Merchants.Add(merchant);
        await _db.SaveChangesAsync(cancellationToken);
        await _audit.WriteAsync("MerchantCreated", "Success", merchantId: merchant.Id, entityType: "Merchant", entityId: merchant.Id.ToString(), cancellationToken: cancellationToken);

        return AppResult<MerchantDto>.Success(new MerchantDto(merchant.Id, merchant.Code, merchant.Name, merchant.TradeName, merchant.NationalId, merchant.Category, merchant.SettlementIban, merchant.ContactPhone, merchant.IsActive));
    }

    private AppResult<Guid?> ResolveScopedOrganizationId(Guid? requestedOrgId)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<Guid?>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        if (_current.UserRole == UserRole.SystemAdmin)
            return AppResult<Guid?>.Success(requestedOrgId);

        if (_current.UserRole is UserRole.OrganizationAdmin or UserRole.OrganizationFinance or UserRole.Employee)
        {
            if (!_current.UserOrganizationId.HasValue)
                return AppResult<Guid?>.Failure("FORBIDDEN", "سازمان کاربر مشخص نیست.", 403);

            // Prevent cross-tenant access even if caller passes another organizationId
            if (requestedOrgId.HasValue && requestedOrgId.Value != _current.UserOrganizationId.Value)
                return AppResult<Guid?>.Failure("FORBIDDEN_CROSS_TENANT", "دسترسی به اطلاعات سازمان دیگر مجاز نیست.", 403);

            return AppResult<Guid?>.Success(_current.UserOrganizationId.Value);
        }

        return AppResult<Guid?>.Failure("FORBIDDEN", "دسترسی مجاز نیست.", 403);
    }
}

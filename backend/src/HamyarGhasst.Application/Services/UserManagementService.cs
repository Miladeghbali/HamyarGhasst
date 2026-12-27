using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Common;
using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HamyarGhasst.Application.Services;

public sealed record UserListItemDto(
    Guid Id,
    string Username,
    string Email,
    string FullName,
    string MobileNumber,
    UserRole Role,
    Guid? OrganizationId,
    string? OrganizationName,
    Guid? MerchantId,
    string? MerchantName,
    Guid? EmployeeId,
    string? EmployeeCode,
    bool IsActive,
    DateTimeOffset? LastLoginAtUtc,
    DateTimeOffset CreatedAtUtc);

public sealed record CreateUserAccountRequest(
    string Username,
    string Email,
    string FullName,
    string MobileNumber,
    string Password,
    UserRole Role,
    Guid? OrganizationId,
    Guid? MerchantId,
    Guid? EmployeeId);

public sealed record SetUserActiveRequest(bool IsActive);

public sealed class UserManagementService
{
    private readonly IAppDbContext _db;
    private readonly IPasswordHashingService _passwordHasher;
    private readonly ICurrentContext _current;
    private readonly IAuditLogService _audit;

    public UserManagementService(
        IAppDbContext db,
        IPasswordHashingService passwordHasher,
        ICurrentContext current,
        IAuditLogService audit)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _current = current;
        _audit = audit;
    }

    public async Task<AppResult<IReadOnlyList<UserListItemDto>>> GetUsersAsync(
        UserRole? role = null,
        Guid? organizationId = null,
        Guid? merchantId = null,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<IReadOnlyList<UserListItemDto>>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        var query = _db.Users
            .AsNoTracking()
            .Include(u => u.Organization)
            .Include(u => u.Merchant)
            .Include(u => u.Employee)
            .AsQueryable();

        switch (_current.UserRole.Value)
        {
            case UserRole.SystemAdmin:
                if (organizationId.HasValue) query = query.Where(u => u.OrganizationId == organizationId.Value);
                if (merchantId.HasValue) query = query.Where(u => u.MerchantId == merchantId.Value);
                break;

            case UserRole.OrganizationAdmin:
                if (!_current.UserOrganizationId.HasValue)
                    return AppResult<IReadOnlyList<UserListItemDto>>.Failure("FORBIDDEN", "سازمان کاربر مشخص نیست.", 403);
                if (organizationId.HasValue && organizationId.Value != _current.UserOrganizationId.Value)
                    return AppResult<IReadOnlyList<UserListItemDto>>.Failure("FORBIDDEN_CROSS_TENANT", "دسترسی به کاربران سازمان دیگر مجاز نیست.", 403);
                query = query.Where(u => u.OrganizationId == _current.UserOrganizationId.Value);
                break;

            case UserRole.Merchant:
                if (!_current.UserMerchantId.HasValue)
                    return AppResult<IReadOnlyList<UserListItemDto>>.Failure("FORBIDDEN", "فروشگاه کاربر مشخص نیست.", 403);
                if (merchantId.HasValue && merchantId.Value != _current.UserMerchantId.Value)
                    return AppResult<IReadOnlyList<UserListItemDto>>.Failure("FORBIDDEN_CROSS_TENANT", "دسترسی به کارکنان فروشگاه دیگر مجاز نیست.", 403);
                query = query.Where(u => u.MerchantId == _current.UserMerchantId.Value && u.Role == UserRole.Merchant);
                break;

            default:
                return AppResult<IReadOnlyList<UserListItemDto>>.Failure("FORBIDDEN", "مجاز به مشاهده فهرست کاربران نیستید.", 403);
        }

        if (role.HasValue)
            query = query.Where(u => u.Role == role.Value);

        var items = await query
            .OrderByDescending(u => u.CreatedAtUtc)
            .Select(u => new UserListItemDto(
                u.Id,
                u.Username,
                u.Email,
                u.FullName,
                u.MobileNumber,
                u.Role,
                u.OrganizationId,
                u.Organization != null ? u.Organization.Name : null,
                u.MerchantId,
                u.Merchant != null ? u.Merchant.Name : null,
                u.EmployeeId,
                u.Employee != null ? u.Employee.EmployeeCode : null,
                u.IsActive,
                u.LastLoginAtUtc,
                u.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return AppResult<IReadOnlyList<UserListItemDto>>.Success(items);
    }

    public async Task<AppResult<UserListItemDto>> CreateUserAsync(
        CreateUserAccountRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<UserListItemDto>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
            return AppResult<UserListItemDto>.Failure("WEAK_PASSWORD", "رمز عبور باید حداقل ۸ کاراکتر باشد.", 400);

        var scopedOrgId = request.OrganizationId;
        var scopedMerchantId = request.MerchantId;
        var scopedEmployeeId = request.EmployeeId;

        switch (_current.UserRole.Value)
        {
            case UserRole.SystemAdmin:
                break;

            case UserRole.OrganizationAdmin:
                if (request.Role is not (UserRole.OrganizationAdmin or UserRole.OrganizationFinance or UserRole.Employee))
                    return AppResult<UserListItemDto>.Failure("FORBIDDEN", "نماینده سازمان فقط مجاز به ایجاد کاربران سازمان خود است.", 403);
                scopedOrgId = _current.UserOrganizationId;
                scopedMerchantId = null;
                break;

            case UserRole.Merchant:
                if (request.Role != UserRole.Merchant)
                    return AppResult<UserListItemDto>.Failure("FORBIDDEN", "مدیر فروشگاه فقط مجاز به ایجاد حساب کارمند فروشگاه خود است.", 403);
                scopedOrgId = null;
                scopedEmployeeId = null;
                scopedMerchantId = _current.UserMerchantId;
                break;

            default:
                return AppResult<UserListItemDto>.Failure("FORBIDDEN", "مجاز به ایجاد کاربر نیستید.", 403);
        }

        // Validate referenced entities
        string? orgName = null;
        string? merchantName = null;
        string? employeeCode = null;

        if (scopedOrgId.HasValue)
        {
            var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == scopedOrgId.Value, cancellationToken);
            if (org is null)
                return AppResult<UserListItemDto>.Failure("ORG_NOT_FOUND", "سازمان انتخاب‌شده یافت نشد.", 404);
            orgName = org.Name;
        }

        if (scopedMerchantId.HasValue)
        {
            var merchant = await _db.Merchants.AsNoTracking().FirstOrDefaultAsync(m => m.Id == scopedMerchantId.Value, cancellationToken);
            if (merchant is null)
                return AppResult<UserListItemDto>.Failure("MERCHANT_NOT_FOUND", "فروشگاه انتخاب‌شده یافت نشد.", 404);
            merchantName = merchant.Name;
        }

        if (request.Role == UserRole.Employee)
        {
            if (!scopedEmployeeId.HasValue)
                return AppResult<UserListItemDto>.Failure("EMP_REQUIRED", "برای نقش کارمند، انتخاب رکورد کارمند الزامی است.", 400);

            var emp = await _db.Employees.AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == scopedEmployeeId.Value && (!scopedOrgId.HasValue || e.OrganizationId == scopedOrgId.Value), cancellationToken);
            if (emp is null)
                return AppResult<UserListItemDto>.Failure("EMP_NOT_FOUND", "کارمند در سازمان مشخص‌شده یافت نشد.", 404);

            scopedOrgId = emp.OrganizationId;
            employeeCode = emp.EmployeeCode;
        }

        var normalizedUsername = request.Username.Trim().ToLowerInvariant();
        if (await _db.Users.IgnoreQueryFilters().AnyAsync(u => u.Username == normalizedUsername, cancellationToken))
            return AppResult<UserListItemDto>.Failure("USER_DUPLICATE", "این نام کاربری قبلاً ثبت شده است.", 409);

        var user = new User(
            normalizedUsername,
            request.Email,
            request.FullName,
            request.MobileNumber,
            "PENDING_HASH",
            request.Role,
            scopedOrgId,
            scopedMerchantId,
            scopedEmployeeId);

        user.UpdatePasswordHash(_passwordHasher.HashPassword(user, request.Password));

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(
            "UserCreated",
            "Success",
            organizationId: scopedOrgId,
            merchantId: scopedMerchantId,
            entityType: "User",
            entityId: user.Id.ToString(),
            safeDetails: new { username = user.Username, role = user.Role.ToString() },
            cancellationToken: cancellationToken);

        return AppResult<UserListItemDto>.Success(new UserListItemDto(
            user.Id,
            user.Username,
            user.Email,
            user.FullName,
            user.MobileNumber,
            user.Role,
            user.OrganizationId,
            orgName,
            user.MerchantId,
            merchantName,
            user.EmployeeId,
            employeeCode,
            user.IsActive,
            user.LastLoginAtUtc,
            user.CreatedAtUtc));
    }

    public async Task<AppResult<bool>> SetActiveAsync(Guid userId, bool isActive, CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserRole.HasValue)
            return AppResult<bool>.Failure("UNAUTHORIZED", "احراز هویت الزامی است.", 401);

        if (_current.UserId == userId && !isActive)
            return AppResult<bool>.Failure("CANNOT_DEACTIVATE_SELF", "نمی‌توانید حساب کاربری فعلی خود را غیرفعال کنید.", 400);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
            return AppResult<bool>.Failure("USER_NOT_FOUND", "کاربر یافت نشد.", 404);

        var allowed = _current.UserRole.Value switch
        {
            UserRole.SystemAdmin => true,
            UserRole.OrganizationAdmin => user.OrganizationId == _current.UserOrganizationId,
            UserRole.Merchant => user.MerchantId == _current.UserMerchantId && user.Role == UserRole.Merchant,
            _ => false
        };

        if (!allowed)
            return AppResult<bool>.Failure("FORBIDDEN", "مجاز به تغییر وضعیت این کاربر نیستید.", 403);

        user.SetActive(isActive);
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync(
            isActive ? "UserActivated" : "UserDeactivated",
            "Success",
            organizationId: user.OrganizationId,
            merchantId: user.MerchantId,
            entityType: "User",
            entityId: user.Id.ToString(),
            cancellationToken: cancellationToken);

        return AppResult<bool>.Success(true);
    }
}

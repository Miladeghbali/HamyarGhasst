using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Application.Common;
using HamyarGhasst.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HamyarGhasst.Application.Services;

public sealed record LoginRequest(string Username, string Password);

public sealed record UserProfileDto(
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
    Guid? EmployeeId);

public sealed record LoginResponse(
    string AccessToken,
    DateTimeOffset ExpiresAtUtc,
    UserProfileDto User);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed class AuthService
{
    private readonly IAppDbContext _db;
    private readonly IPasswordHashingService _passwordHasher;
    private readonly IJwtTokenService _jwtService;
    private readonly IAuditLogService _audit;
    private readonly ICurrentContext _current;

    public AuthService(
        IAppDbContext db,
        IPasswordHashingService passwordHasher,
        IJwtTokenService jwtService,
        IAuditLogService audit,
        ICurrentContext current)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtService = jwtService;
        _audit = audit;
        _current = current;
    }

    public async Task<AppResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
            return AppResult<LoginResponse>.Failure("INVALID_CREDENTIALS", "نام کاربری و رمز عبور الزامی است.", 400);

        var normalizedUsername = request.Username.Trim().ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.Organization)
            .Include(u => u.Merchant)
            .FirstOrDefaultAsync(u => u.Username == normalizedUsername, cancellationToken);

        if (user is null || !user.IsActive || !_passwordHasher.VerifyPassword(user, request.Password))
        {
            await _audit.WriteAsync(
                "UserLogin",
                "Failure",
                entityType: "User",
                safeDetails: new { username = normalizedUsername },
                cancellationToken: cancellationToken);

            return AppResult<LoginResponse>.Failure("INVALID_CREDENTIALS", "نام کاربری یا رمز عبور نادرست است.", 401);
        }

        var now = DateTimeOffset.UtcNow;
        user.RecordLogin(now);
        await _db.SaveChangesAsync(cancellationToken);

        var (token, expiresAt) = _jwtService.GenerateAccessToken(user);

        await _audit.WriteAsync(
            "UserLogin",
            "Success",
            organizationId: user.OrganizationId,
            merchantId: user.MerchantId,
            entityType: "User",
            entityId: user.Id.ToString(),
            safeDetails: new { role = user.Role.ToString() },
            cancellationToken: cancellationToken);

        return AppResult<LoginResponse>.Success(new LoginResponse(
            token,
            expiresAt,
            new UserProfileDto(
                user.Id,
                user.Username,
                user.Email,
                user.FullName,
                user.MobileNumber,
                user.Role,
                user.OrganizationId,
                user.Organization?.Name,
                user.MerchantId,
                user.Merchant?.Name,
                user.EmployeeId)));
    }

    public async Task<AppResult<UserProfileDto>> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserId.HasValue)
            return AppResult<UserProfileDto>.Failure("UNAUTHORIZED", "احراز هویت انجام نشده است.", 401);

        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Organization)
            .Include(u => u.Merchant)
            .FirstOrDefaultAsync(u => u.Id == _current.UserId.Value, cancellationToken);

        if (user is null || !user.IsActive)
            return AppResult<UserProfileDto>.Failure("USER_NOT_FOUND", "کاربر یافت نشد.", 404);

        return AppResult<UserProfileDto>.Success(new UserProfileDto(
            user.Id,
            user.Username,
            user.Email,
            user.FullName,
            user.MobileNumber,
            user.Role,
            user.OrganizationId,
            user.Organization?.Name,
            user.MerchantId,
            user.Merchant?.Name,
            user.EmployeeId));
    }

    public async Task<AppResult<bool>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken = default)
    {
        if (!_current.IsUserAuthenticated || !_current.UserId.HasValue)
            return AppResult<bool>.Failure("UNAUTHORIZED", "احراز هویت انجام نشده است.", 401);

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            return AppResult<bool>.Failure("WEAK_PASSWORD", "رمز عبور جدید باید حداقل ۸ کاراکتر باشد.", 400);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == _current.UserId.Value, cancellationToken);
        if (user is null)
            return AppResult<bool>.Failure("USER_NOT_FOUND", "کاربر یافت نشد.", 404);

        if (!_passwordHasher.VerifyPassword(user, request.CurrentPassword))
            return AppResult<bool>.Failure("INVALID_PASSWORD", "رمز عبور فعلی صحیح نیست.", 400);

        user.UpdatePasswordHash(_passwordHasher.HashPassword(user, request.NewPassword));
        await _db.SaveChangesAsync(cancellationToken);

        await _audit.WriteAsync("PasswordChanged", "Success", entityType: "User", entityId: user.Id.ToString(), cancellationToken: cancellationToken);
        return AppResult<bool>.Success(true);
    }
}

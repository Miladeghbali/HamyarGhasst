using HamyarGhasst.Domain.Common;
using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.Domain.Entities;

public class User : AuditableEntity
{
    public string Username { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string MobileNumber { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }

    public Guid? OrganizationId { get; private set; }
    public Organization? Organization { get; private set; }

    public Guid? MerchantId { get; private set; }
    public Merchant? Merchant { get; private set; }

    public Guid? EmployeeId { get; private set; }
    public Employee? Employee { get; private set; }

    public bool IsActive { get; private set; } = true;
    public DateTimeOffset? LastLoginAtUtc { get; private set; }

    private User() { }

    public User(
        string username,
        string email,
        string fullName,
        string mobileNumber,
        string passwordHash,
        UserRole role,
        Guid? organizationId = null,
        Guid? merchantId = null,
        Guid? employeeId = null)
    {
        if (string.IsNullOrWhiteSpace(username))
            throw new DomainException("USER_NAME_REQUIRED", "نام کاربری الزامی است.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("USER_FULLNAME_REQUIRED", "نام و نام خانوادگی الزامی است.");
        if (!IranianIdentifiersValidator.TryNormalizeMobileNumber(mobileNumber, out var normalizedMobile))
            throw new DomainException("USER_MOBILE_INVALID", "شماره موبایل معتبر نیست.");
        if (string.IsNullOrWhiteSpace(passwordHash))
            throw new DomainException("USER_PASSWORD_REQUIRED", "هش رمز عبور الزامی است.");

        ValidateRoleScope(role, organizationId, merchantId, employeeId);

        Username = username.Trim().ToLowerInvariant();
        Email = email?.Trim().ToLowerInvariant() ?? string.Empty;
        FullName = fullName.Trim();
        MobileNumber = normalizedMobile;
        PasswordHash = passwordHash;
        Role = role;
        OrganizationId = organizationId;
        MerchantId = merchantId;
        EmployeeId = employeeId;
    }

    private static void ValidateRoleScope(UserRole role, Guid? organizationId, Guid? merchantId, Guid? employeeId)
    {
        switch (role)
        {
            case UserRole.OrganizationAdmin:
            case UserRole.OrganizationFinance:
                if (organizationId is null || organizationId == Guid.Empty)
                    throw new DomainException("USER_ORG_REQUIRED", "برای نقش سازمانی، شناسه سازمان الزامی است.");
                break;
            case UserRole.Merchant:
                if (merchantId is null || merchantId == Guid.Empty)
                    throw new DomainException("USER_MERCHANT_REQUIRED", "برای نقش فروشگاه، شناسه فروشگاه الزامی است.");
                break;
            case UserRole.Employee:
                if (organizationId is null || organizationId == Guid.Empty || employeeId is null || employeeId == Guid.Empty)
                    throw new DomainException("USER_EMPLOYEE_REQUIRED", "برای نقش کارمند، شناسه سازمان و کارمند الزامی است.");
                break;
        }
    }

    public void RecordLogin(DateTimeOffset utcNow)
    {
        LastLoginAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
    }

    public void UpdatePasswordHash(string newHash)
    {
        if (string.IsNullOrWhiteSpace(newHash))
            throw new DomainException("USER_PASSWORD_REQUIRED", "هش رمز عبور الزامی است.");

        PasswordHash = newHash;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}

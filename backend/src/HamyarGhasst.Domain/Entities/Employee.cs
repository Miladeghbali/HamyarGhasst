using HamyarGhasst.Domain.Common;
using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.Domain.Entities;

public class Employee : AuditableEntity
{
    public Guid OrganizationId { get; private set; }
    public Organization Organization { get; private set; } = null!;
    public Guid OrganizationUnitId { get; private set; }
    public OrganizationUnit OrganizationUnit { get; private set; } = null!;
    public Guid JobPositionId { get; private set; }
    public JobPosition JobPosition { get; private set; } = null!;

    public string EmployeeCode { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string NationalCode { get; private set; } = string.Empty;
    public string MobileNumber { get; private set; } = string.Empty;
    public decimal CreditLimit { get; private set; }
    public string Currency { get; private set; } = "IRR";
    public EmployeeStatus Status { get; private set; } = EmployeeStatus.Active;
    public byte[] RowVersion { get; private set; } = [];

    public ICollection<InstallmentOrder> Orders { get; private set; } = [];

    private Employee() { }

    public Employee(
        Guid organizationId,
        Guid organizationUnitId,
        Guid jobPositionId,
        string employeeCode,
        string fullName,
        string nationalCode,
        string mobileNumber,
        decimal creditLimit,
        string currency = "IRR")
    {
        if (organizationId == Guid.Empty)
            throw new DomainException("ORG_REQUIRED", "شناسه سازمان الزامی است.");
        if (organizationUnitId == Guid.Empty)
            throw new DomainException("UNIT_REQUIRED", "شناسه واحد سازمانی الزامی است.");
        if (jobPositionId == Guid.Empty)
            throw new DomainException("POS_REQUIRED", "شناسه سمت سازمانی الزامی است.");
        if (string.IsNullOrWhiteSpace(employeeCode))
            throw new DomainException("EMP_CODE_REQUIRED", "کد پرسنلی الزامی است.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("EMP_NAME_REQUIRED", "نام و نام خانوادگی کارمند الزامی است.");
        if (!IranianIdentifiersValidator.IsValidNationalCode(nationalCode))
            throw new DomainException("EMP_NATIONAL_CODE_INVALID", "شماره ملی کارمند معتبر نیست.");
        if (!IranianIdentifiersValidator.TryNormalizeMobileNumber(mobileNumber, out var normalizedMobile))
            throw new DomainException("EMP_MOBILE_INVALID", "شماره موبایل کارمند معتبر نیست.");
        if (creditLimit < 0)
            throw new DomainException("EMP_CREDIT_NEGATIVE", "سقف اعتبار کارمند نمی‌تواند منفی باشد.");

        OrganizationId = organizationId;
        OrganizationUnitId = organizationUnitId;
        JobPositionId = jobPositionId;
        EmployeeCode = employeeCode.Trim();
        FullName = fullName.Trim();
        NationalCode = nationalCode.Trim();
        MobileNumber = normalizedMobile;
        CreditLimit = decimal.Round(creditLimit, 2, MidpointRounding.AwayFromZero);
        Currency = string.IsNullOrWhiteSpace(currency) ? "IRR" : currency.Trim().ToUpperInvariant();
        Status = EmployeeStatus.Active;
    }

    public void UpdateProfile(
        Guid organizationUnitId,
        Guid jobPositionId,
        string fullName,
        string mobileNumber,
        decimal creditLimit,
        EmployeeStatus status)
    {
        if (organizationUnitId == Guid.Empty || jobPositionId == Guid.Empty)
            throw new DomainException("EMP_ORG_ASSIGNMENT_REQUIRED", "واحد سازمانی و سمت الزامی است.");
        if (string.IsNullOrWhiteSpace(fullName))
            throw new DomainException("EMP_NAME_REQUIRED", "نام و نام خانوادگی کارمند الزامی است.");
        if (!IranianIdentifiersValidator.TryNormalizeMobileNumber(mobileNumber, out var normalizedMobile))
            throw new DomainException("EMP_MOBILE_INVALID", "شماره موبایل کارمند معتبر نیست.");
        if (creditLimit < 0)
            throw new DomainException("EMP_CREDIT_NEGATIVE", "سقف اعتبار کارمند نمی‌تواند منفی باشد.");

        OrganizationUnitId = organizationUnitId;
        JobPositionId = jobPositionId;
        FullName = fullName.Trim();
        MobileNumber = normalizedMobile;
        CreditLimit = decimal.Round(creditLimit, 2, MidpointRounding.AwayFromZero);
        Status = status;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void TouchConcurrencyVersion(DateTimeOffset utcNow)
    {
        UpdatedAtUtc = utcNow;
    }
}

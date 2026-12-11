using HamyarGhasst.Domain.Common;

namespace HamyarGhasst.Domain.Entities;

public class Organization : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string NationalId { get; private set; } = string.Empty;
    public string? ContactPhone { get; private set; }
    public string? Address { get; private set; }
    public bool IsActive { get; private set; } = true;

    public ICollection<OrganizationUnit> Units { get; private set; } = [];
    public ICollection<JobPosition> JobPositions { get; private set; } = [];
    public ICollection<Employee> Employees { get; private set; } = [];
    public ICollection<User> Users { get; private set; } = [];

    private Organization() { }

    public Organization(string code, string name, string nationalId, string? contactPhone = null, string? address = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("ORG_CODE_REQUIRED", "کد سازمان الزامی است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("ORG_NAME_REQUIRED", "نام سازمان الزامی است.");
        if (!IranianIdentifiersValidator.IsValidCompanyNationalId(nationalId))
            throw new DomainException("ORG_NATIONAL_ID_INVALID", "شناسه ملی شرکت معتبر نیست.");

        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        NationalId = nationalId.Trim();
        ContactPhone = contactPhone?.Trim();
        Address = address?.Trim();
    }

    public void Update(string name, string? contactPhone, string? address, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("ORG_NAME_REQUIRED", "نام سازمان الزامی است.");

        Name = name.Trim();
        ContactPhone = contactPhone?.Trim();
        Address = address?.Trim();
        IsActive = isActive;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }

    public void SetActive(bool isActive)
    {
        IsActive = isActive;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}

public class OrganizationUnit : AuditableEntity
{
    public Guid OrganizationId { get; private set; }
    public Organization Organization { get; private set; } = null!;
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public Guid? ParentUnitId { get; private set; }
    public OrganizationUnit? ParentUnit { get; private set; }
    public bool IsActive { get; private set; } = true;

    private OrganizationUnit() { }

    public OrganizationUnit(Guid organizationId, string code, string name, Guid? parentUnitId = null)
    {
        if (organizationId == Guid.Empty)
            throw new DomainException("ORG_REQUIRED", "شناسه سازمان الزامی است.");
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("UNIT_CODE_REQUIRED", "کد واحد سازمانی الزامی است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("UNIT_NAME_REQUIRED", "نام واحد سازمانی الزامی است.");

        OrganizationId = organizationId;
        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        ParentUnitId = parentUnitId;
    }

    public void Update(string name, Guid? parentUnitId, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("UNIT_NAME_REQUIRED", "نام واحد سازمانی الزامی است.");
        if (parentUnitId == Id)
            throw new DomainException("UNIT_SELF_PARENT", "واحد نمی‌تواند والد خودش باشد.");

        Name = name.Trim();
        ParentUnitId = parentUnitId;
        IsActive = isActive;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}

public class JobPosition : AuditableEntity
{
    public Guid OrganizationId { get; private set; }
    public Organization Organization { get; private set; } = null!;
    public string Code { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public decimal DefaultCreditLimit { get; private set; }
    public string Currency { get; private set; } = "IRR";
    public bool IsActive { get; private set; } = true;

    private JobPosition() { }

    public JobPosition(Guid organizationId, string code, string title, decimal defaultCreditLimit, string currency = "IRR")
    {
        if (organizationId == Guid.Empty)
            throw new DomainException("ORG_REQUIRED", "شناسه سازمان الزامی است.");
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("POS_CODE_REQUIRED", "کد سمت سازمانی الزامی است.");
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("POS_TITLE_REQUIRED", "عنوان سمت سازمانی الزامی است.");
        if (defaultCreditLimit < 0)
            throw new DomainException("POS_CREDIT_NEGATIVE", "سقف اعتبار پیش‌فرض نمی‌تواند منفی باشد.");

        OrganizationId = organizationId;
        Code = code.Trim().ToUpperInvariant();
        Title = title.Trim();
        DefaultCreditLimit = decimal.Round(defaultCreditLimit, 2, MidpointRounding.AwayFromZero);
        Currency = string.IsNullOrWhiteSpace(currency) ? "IRR" : currency.Trim().ToUpperInvariant();
    }

    public void Update(string title, decimal defaultCreditLimit, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("POS_TITLE_REQUIRED", "عنوان سمت سازمانی الزامی است.");
        if (defaultCreditLimit < 0)
            throw new DomainException("POS_CREDIT_NEGATIVE", "سقف اعتبار پیش‌فرض نمی‌تواند منفی باشد.");

        Title = title.Trim();
        DefaultCreditLimit = decimal.Round(defaultCreditLimit, 2, MidpointRounding.AwayFromZero);
        IsActive = isActive;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}

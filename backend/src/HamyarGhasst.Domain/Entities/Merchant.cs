using HamyarGhasst.Domain.Common;

namespace HamyarGhasst.Domain.Entities;

public class Merchant : AuditableEntity
{
    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? TradeName { get; private set; }
    public string NationalId { get; private set; } = string.Empty;
    public string? Category { get; private set; }
    public string? SettlementIban { get; private set; }
    public string? ContactPhone { get; private set; }
    public bool IsActive { get; private set; } = true;

    public ICollection<InstallmentOrder> Orders { get; private set; } = [];
    public ICollection<User> Users { get; private set; } = [];

    private Merchant() { }

    public Merchant(
        string code,
        string name,
        string nationalId,
        string? tradeName = null,
        string? category = null,
        string? settlementIban = null,
        string? contactPhone = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new DomainException("MERCHANT_CODE_REQUIRED", "کد فروشگاه الزامی است.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("MERCHANT_NAME_REQUIRED", "نام فروشگاه الزامی است.");
        if (!IranianIdentifiersValidator.IsValidCompanyNationalId(nationalId) &&
            !IranianIdentifiersValidator.IsValidNationalCode(nationalId))
            throw new DomainException("MERCHANT_NATIONAL_ID_INVALID", "شناسه/کد ملی فروشگاه معتبر نیست.");
        if (!string.IsNullOrWhiteSpace(settlementIban) && !IranianIdentifiersValidator.IsValidIban(settlementIban))
            throw new DomainException("MERCHANT_IBAN_INVALID", "شماره شبا معتبر نیست.");

        Code = code.Trim().ToUpperInvariant();
        Name = name.Trim();
        TradeName = tradeName?.Trim();
        NationalId = nationalId.Trim();
        Category = category?.Trim();
        SettlementIban = settlementIban?.Trim().Replace(" ", string.Empty).ToUpperInvariant();
        ContactPhone = contactPhone?.Trim();
    }

    public void Update(string name, string? tradeName, string? category, string? settlementIban, string? contactPhone, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("MERCHANT_NAME_REQUIRED", "نام فروشگاه الزامی است.");
        if (!string.IsNullOrWhiteSpace(settlementIban) && !IranianIdentifiersValidator.IsValidIban(settlementIban))
            throw new DomainException("MERCHANT_IBAN_INVALID", "شماره شبا معتبر نیست.");

        Name = name.Trim();
        TradeName = tradeName?.Trim();
        Category = category?.Trim();
        SettlementIban = settlementIban?.Trim().Replace(" ", string.Empty).ToUpperInvariant();
        ContactPhone = contactPhone?.Trim();
        IsActive = isActive;
        UpdatedAtUtc = DateTimeOffset.UtcNow;
    }
}

using HamyarGhasst.Domain.Common;
using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.Domain.Entities;

public class OtpChallenge : AuditableEntity
{
    public Guid InstallmentOrderId { get; private set; }
    public InstallmentOrder InstallmentOrder { get; private set; } = null!;
    public Guid EmployeeId { get; private set; }
    public string MobileNumber { get; private set; } = string.Empty;

    /// <summary>
    /// HMAC-SHA256 hash of the OTP code; plaintext OTP is never persisted.
    /// </summary>
    public string CodeHash { get; private set; } = string.Empty;
    public int AttemptCount { get; private set; }
    public int MaxAttempts { get; private set; }
    public DateTimeOffset SentAtUtc { get; private set; }
    public DateTimeOffset ExpiresAtUtc { get; private set; }
    public DateTimeOffset? VerifiedAtUtc { get; private set; }
    public OtpChallengeStatus Status { get; private set; } = OtpChallengeStatus.Pending;
    public string? ProviderMessageId { get; private set; }
    public string CorrelationId { get; private set; } = string.Empty;

    private OtpChallenge() { }

    public OtpChallenge(
        Guid installmentOrderId,
        Guid employeeId,
        string mobileNumber,
        string codeHash,
        int maxAttempts,
        DateTimeOffset sentAtUtc,
        DateTimeOffset expiresAtUtc,
        string correlationId,
        string? providerMessageId = null,
        Guid? explicitId = null)
    {
        if (explicitId.HasValue && explicitId.Value != Guid.Empty)
            Id = explicitId.Value;
        if (installmentOrderId == Guid.Empty || employeeId == Guid.Empty)
            throw new DomainException("OTP_LINK_REQUIRED", "سفارش و کارمند برای کد تأیید الزامی است.");
        if (string.IsNullOrWhiteSpace(codeHash))
            throw new DomainException("OTP_HASH_REQUIRED", "هش کد تأیید الزامی است.");
        if (maxAttempts < 1)
            throw new DomainException("OTP_MAX_ATTEMPTS_INVALID", "حداکثر تلاش باید مثبت باشد.");

        InstallmentOrderId = installmentOrderId;
        EmployeeId = employeeId;
        MobileNumber = mobileNumber;
        CodeHash = codeHash;
        AttemptCount = 0;
        MaxAttempts = maxAttempts;
        SentAtUtc = sentAtUtc;
        ExpiresAtUtc = expiresAtUtc;
        CorrelationId = correlationId;
        ProviderMessageId = providerMessageId;
        Status = OtpChallengeStatus.Pending;
    }

    public bool IsExpiredAt(DateTimeOffset utcNow) => utcNow >= ExpiresAtUtc;

    public void RegisterFailedAttempt(DateTimeOffset utcNow)
    {
        AttemptCount++;
        if (AttemptCount >= MaxAttempts)
        {
            Status = OtpChallengeStatus.LockedOut;
        }
        UpdatedAtUtc = utcNow;
    }

    public void MarkExpired(DateTimeOffset utcNow)
    {
        if (Status == OtpChallengeStatus.Pending)
        {
            Status = OtpChallengeStatus.Expired;
            UpdatedAtUtc = utcNow;
        }
    }

    public void MarkVerified(DateTimeOffset utcNow)
    {
        if (Status != OtpChallengeStatus.Pending)
            throw new DomainException("OTP_NOT_PENDING", "کد تأیید در وضعیت معتبر برای تأیید نیست.");

        Status = OtpChallengeStatus.Verified;
        VerifiedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
    }

    public void Supersede(DateTimeOffset utcNow)
    {
        if (Status == OtpChallengeStatus.Pending)
        {
            Status = OtpChallengeStatus.Superseded;
            UpdatedAtUtc = utcNow;
        }
    }
}

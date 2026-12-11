using HamyarGhasst.Domain.Common;
using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.Domain.Entities;

/// <summary>
/// Represents an installment purchase order with a strictly enforced state machine:
/// AwaitingOtp -> Approved | Rejected | Cancelled
/// Approved -> Completed | Cancelled
/// </summary>
public class InstallmentOrder : AuditableEntity
{
    public string OrderNumber { get; private set; } = string.Empty;
    public string IdempotencyKey { get; private set; } = string.Empty;

    public Guid OrganizationId { get; private set; }
    public Organization Organization { get; private set; } = null!;

    public Guid EmployeeId { get; private set; }
    public Employee Employee { get; private set; } = null!;

    public Guid MerchantId { get; private set; }
    public Merchant Merchant { get; private set; } = null!;

    public string InvoiceReference { get; private set; } = string.Empty;
    public decimal PrincipalAmount { get; private set; }
    public string Currency { get; private set; } = "IRR";
    public int InstallmentCount { get; private set; }

    public InstallmentOrderStatus Status { get; private set; } = InstallmentOrderStatus.AwaitingOtp;
    public string? StatusReason { get; private set; }
    public DateTimeOffset? ApprovedAtUtc { get; private set; }
    public DateTimeOffset? CompletedAtUtc { get; private set; }
    public DateTimeOffset? CancelledAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public ICollection<InstallmentSchedule> Schedules { get; private set; } = [];
    public ICollection<OtpChallenge> OtpChallenges { get; private set; } = [];

    private InstallmentOrder() { }

    public InstallmentOrder(
        string orderNumber,
        string idempotencyKey,
        Guid organizationId,
        Guid employeeId,
        Guid merchantId,
        string invoiceReference,
        decimal principalAmount,
        int installmentCount,
        string currency = "IRR")
    {
        if (string.IsNullOrWhiteSpace(orderNumber))
            throw new DomainException("ORDER_NUMBER_REQUIRED", "شماره سفارش الزامی است.");
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new DomainException("IDEMPOTENCY_KEY_REQUIRED", "کلید یکتای عملیات (Idempotency-Key) الزامی است.");
        if (organizationId == Guid.Empty || employeeId == Guid.Empty || merchantId == Guid.Empty)
            throw new DomainException("ORDER_PARTIES_REQUIRED", "سازمان، کارمند و فروشگاه باید مشخص باشند.");
        if (string.IsNullOrWhiteSpace(invoiceReference))
            throw new DomainException("INVOICE_REF_REQUIRED", "شماره فاکتور فروشگاه الزامی است.");
        if (principalAmount <= 0)
            throw new DomainException("ORDER_AMOUNT_INVALID", "مبلغ سفارش باید بزرگ‌تر از صفر باشد.");
        if (installmentCount < 1)
            throw new DomainException("ORDER_INSTALLMENT_COUNT_INVALID", "تعداد اقساط نامعتبر است.");

        OrderNumber = orderNumber.Trim();
        IdempotencyKey = idempotencyKey.Trim();
        OrganizationId = organizationId;
        EmployeeId = employeeId;
        MerchantId = merchantId;
        InvoiceReference = invoiceReference.Trim();
        PrincipalAmount = decimal.Round(principalAmount, 2, MidpointRounding.AwayFromZero);
        InstallmentCount = installmentCount;
        Currency = string.IsNullOrWhiteSpace(currency) ? "IRR" : currency.Trim().ToUpperInvariant();
        Status = InstallmentOrderStatus.AwaitingOtp;
    }

    public void Approve(IEnumerable<InstallmentSchedule> schedules, DateTimeOffset utcNow)
    {
        if (Status != InstallmentOrderStatus.AwaitingOtp)
            throw new DomainException("ORDER_INVALID_TRANSITION", $"تأیید سفارش فقط در وضعیت در انتظار OTP مجاز است. وضعیت فعلی: {Status}");

        var list = schedules.ToList();
        if (list.Count != InstallmentCount)
            throw new DomainException("SCHEDULE_COUNT_MISMATCH", "تعداد اقساط تولیدشده با تعداد اقساط سفارش مطابقت ندارد.");

        var totalScheduled = list.Sum(s => s.Amount);
        if (totalScheduled != PrincipalAmount)
            throw new DomainException("SCHEDULE_TOTAL_MISMATCH", "مجموع مبالغ اقساط با مبلغ کل سفارش برابر نیست.");

        foreach (var s in list)
        {
            Schedules.Add(s);
        }

        Status = InstallmentOrderStatus.Approved;
        ApprovedAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
        StatusReason = null;
    }

    public void Reject(string reason, DateTimeOffset utcNow)
    {
        if (Status != InstallmentOrderStatus.AwaitingOtp)
            throw new DomainException("ORDER_INVALID_TRANSITION", $"رد سفارش فقط در وضعیت در انتظار OTP مجاز است. وضعیت فعلی: {Status}");

        Status = InstallmentOrderStatus.Rejected;
        StatusReason = string.IsNullOrWhiteSpace(reason) ? "رد شده" : reason.Trim();
        UpdatedAtUtc = utcNow;
    }

    public void Cancel(string reason, DateTimeOffset utcNow)
    {
        if (Status is not (InstallmentOrderStatus.AwaitingOtp or InstallmentOrderStatus.Approved))
            throw new DomainException("ORDER_INVALID_TRANSITION", $"لغو سفارش در وضعیت {Status} مجاز نیست.");

        if (Status == InstallmentOrderStatus.Approved && Schedules.Any(s => s.PaidAmount > 0))
            throw new DomainException("ORDER_HAS_PAID_INSTALLMENTS", "سفارش دارای قسط پرداخت یا کسرشده قابل لغو مستقیم نیست.");

        foreach (var schedule in Schedules)
        {
            schedule.Cancel(reason, utcNow);
        }

        Status = InstallmentOrderStatus.Cancelled;
        StatusReason = string.IsNullOrWhiteSpace(reason) ? "لغو شده" : reason.Trim();
        CancelledAtUtc = utcNow;
        UpdatedAtUtc = utcNow;
    }

    public void TryMarkCompleted(DateTimeOffset utcNow)
    {
        if (Status != InstallmentOrderStatus.Approved)
            return;

        if (Schedules.Count > 0 && Schedules.All(s => s.IsSettled))
        {
            Status = InstallmentOrderStatus.Completed;
            CompletedAtUtc = utcNow;
            UpdatedAtUtc = utcNow;
        }
    }
}

public class InstallmentSchedule : AuditableEntity
{
    public Guid InstallmentOrderId { get; private set; }
    public InstallmentOrder InstallmentOrder { get; private set; } = null!;
    public int InstallmentNumber { get; private set; }
    public DateTimeOffset DueDateUtc { get; private set; }
    public decimal Amount { get; private set; }
    public decimal PaidAmount { get; private set; }
    public string Currency { get; private set; } = "IRR";
    public InstallmentStatus Status { get; private set; } = InstallmentStatus.Pending;
    public string? PayrollBatchRef { get; private set; }
    public DateTimeOffset? SettledAtUtc { get; private set; }
    public byte[] RowVersion { get; private set; } = [];

    public ICollection<InstallmentStatusHistory> StatusHistories { get; private set; } = [];
    public ICollection<PayrollDeductionRecord> PayrollRecords { get; private set; } = [];

    public decimal RemainingAmount => decimal.Max(0m, Amount - PaidAmount);
    public bool IsSettled => Status is InstallmentStatus.Paid or InstallmentStatus.DeductedFromPayroll || RemainingAmount == 0m;

    private InstallmentSchedule() { }

    public InstallmentSchedule(
        Guid installmentOrderId,
        int installmentNumber,
        DateTimeOffset dueDateUtc,
        decimal amount,
        string currency = "IRR")
    {
        if (installmentOrderId == Guid.Empty)
            throw new DomainException("ORDER_REQUIRED", "شناسه سفارش الزامی است.");
        if (installmentNumber < 1)
            throw new DomainException("INSTALLMENT_NUMBER_INVALID", "شماره قسط نامعتبر است.");
        if (amount <= 0)
            throw new DomainException("INSTALLMENT_AMOUNT_INVALID", "مبلغ قسط باید مثبت باشد.");

        InstallmentOrderId = installmentOrderId;
        InstallmentNumber = installmentNumber;
        DueDateUtc = dueDateUtc;
        Amount = decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
        PaidAmount = 0m;
        Currency = string.IsNullOrWhiteSpace(currency) ? "IRR" : currency.Trim().ToUpperInvariant();
        Status = InstallmentStatus.Pending;
    }

    public InstallmentStatusHistory RecordPayrollResult(
        PayrollDeductionResult result,
        decimal deductedAmount,
        string? payrollReference,
        string? notes,
        Guid? actorUserId,
        DateTimeOffset utcNow)
    {
        if (Status is InstallmentStatus.Cancelled or InstallmentStatus.Paid or InstallmentStatus.DeductedFromPayroll)
            throw new DomainException("INSTALLMENT_ALREADY_CLOSED", "این قسط قبلاً تسویه یا لغو شده است.");
        if (deductedAmount < 0)
            throw new DomainException("DEDUCTED_AMOUNT_NEGATIVE", "مبلغ کسرشده نمی‌تواند منفی باشد.");

        var previous = Status;
        var roundedDeducted = decimal.Round(deductedAmount, 2, MidpointRounding.AwayFromZero);

        switch (result)
        {
            case PayrollDeductionResult.Succeeded:
                PaidAmount = Amount;
                Status = InstallmentStatus.DeductedFromPayroll;
                SettledAtUtc = utcNow;
                break;

            case PayrollDeductionResult.Partial:
                if (roundedDeducted <= 0 || PaidAmount + roundedDeducted > Amount)
                    throw new DomainException("PARTIAL_AMOUNT_INVALID", "مبلغ کسر جزئی نامعتبر یا بیشتر از مانده قسط است.");
                PaidAmount += roundedDeducted;
                if (PaidAmount >= Amount)
                {
                    PaidAmount = Amount;
                    Status = InstallmentStatus.DeductedFromPayroll;
                    SettledAtUtc = utcNow;
                }
                else
                {
                    Status = DueDateUtc < utcNow ? InstallmentStatus.Overdue : InstallmentStatus.Pending;
                }
                break;

            case PayrollDeductionResult.Failed:
                Status = InstallmentStatus.PayrollDeductionFailed;
                break;
        }

        PayrollBatchRef = string.IsNullOrWhiteSpace(payrollReference) ? PayrollBatchRef : payrollReference.Trim();
        UpdatedAtUtc = utcNow;

        var history = new InstallmentStatusHistory(
            Id,
            previous,
            Status,
            actorUserId,
            null,
            notes ?? $"ثبت نتیجه کسر حقوق: {result}",
            payrollReference,
            utcNow);

        StatusHistories.Add(history);
        return history;
    }

    public InstallmentStatusHistory MarkOverdue(DateTimeOffset utcNow)
    {
        if (Status != InstallmentStatus.Pending)
            throw new DomainException("INSTALLMENT_NOT_PENDING", "فقط قسط در انتظار می‌تواند معوق شود.");

        var previous = Status;
        Status = InstallmentStatus.Overdue;
        UpdatedAtUtc = utcNow;

        var history = new InstallmentStatusHistory(Id, previous, Status, null, null, "سررسید گذشته / معوق", null, utcNow);
        StatusHistories.Add(history);
        return history;
    }

    public void Cancel(string reason, DateTimeOffset utcNow)
    {
        if (PaidAmount > 0)
            throw new DomainException("INSTALLMENT_HAS_PAYMENT", "قسط دارای پرداخت قابل لغو نیست.");

        var previous = Status;
        Status = InstallmentStatus.Cancelled;
        UpdatedAtUtc = utcNow;
        StatusHistories.Add(new InstallmentStatusHistory(Id, previous, Status, null, null, reason, null, utcNow));
    }
}

public class InstallmentStatusHistory
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid InstallmentScheduleId { get; private set; }
    public InstallmentSchedule InstallmentSchedule { get; private set; } = null!;
    public InstallmentStatus FromStatus { get; private set; }
    public InstallmentStatus ToStatus { get; private set; }
    public Guid? ChangedByUserId { get; private set; }
    public string? ChangedByClientId { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    public string? PayrollReference { get; private set; }
    public DateTimeOffset ChangedAtUtc { get; private set; }

    private InstallmentStatusHistory() { }

    public InstallmentStatusHistory(
        Guid installmentScheduleId,
        InstallmentStatus fromStatus,
        InstallmentStatus toStatus,
        Guid? changedByUserId,
        string? changedByClientId,
        string reason,
        string? payrollReference,
        DateTimeOffset changedAtUtc)
    {
        InstallmentScheduleId = installmentScheduleId;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        ChangedByUserId = changedByUserId;
        ChangedByClientId = changedByClientId;
        Reason = string.IsNullOrWhiteSpace(reason) ? "-" : reason.Trim();
        PayrollReference = payrollReference?.Trim();
        ChangedAtUtc = changedAtUtc;
    }
}

public class PayrollDeductionRecord
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid OrganizationId { get; private set; }
    public Guid InstallmentScheduleId { get; private set; }
    public InstallmentSchedule InstallmentSchedule { get; private set; } = null!;
    public int ReportingYear { get; private set; }
    public int ReportingMonth { get; private set; }
    public PayrollDeductionResult Result { get; private set; }
    public decimal DeductedAmount { get; private set; }
    public string? PayrollReference { get; private set; }
    public string? Notes { get; private set; }
    public Guid RecordedByUserId { get; private set; }
    public DateTimeOffset RecordedAtUtc { get; private set; }

    private PayrollDeductionRecord() { }

    public PayrollDeductionRecord(
        Guid organizationId,
        Guid installmentScheduleId,
        int reportingYear,
        int reportingMonth,
        PayrollDeductionResult result,
        decimal deductedAmount,
        string? payrollReference,
        string? notes,
        Guid recordedByUserId,
        DateTimeOffset recordedAtUtc)
    {
        OrganizationId = organizationId;
        InstallmentScheduleId = installmentScheduleId;
        ReportingYear = reportingYear;
        ReportingMonth = reportingMonth;
        Result = result;
        DeductedAmount = decimal.Round(deductedAmount, 2, MidpointRounding.AwayFromZero);
        PayrollReference = payrollReference?.Trim();
        Notes = notes?.Trim();
        RecordedByUserId = recordedByUserId;
        RecordedAtUtc = recordedAtUtc;
    }
}

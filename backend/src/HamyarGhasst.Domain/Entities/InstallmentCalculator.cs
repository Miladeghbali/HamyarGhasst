using HamyarGhasst.Domain.Common;
using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.Domain.Entities;

public sealed record InstallmentPlanEntry(int InstallmentNumber, DateTimeOffset DueDateUtc, decimal Amount);

public sealed record EmployeeCreditSummary(
    decimal CreditLimit,
    decimal CommittedAmount,
    decimal AvailableCredit,
    bool HasOverdueInstallments,
    string Currency);

public static class InstallmentCalculator
{
    /// <summary>
    /// Computes committed and available credit for an employee.
    /// Committed credit equals the sum of unpaid balances on Approved orders' active installments
    /// (Pending, Overdue, PayrollDeductionFailed). AwaitingOtp, Rejected, and Cancelled orders do not lock credit.
    /// </summary>
    public static EmployeeCreditSummary ComputeCreditSummary(
        decimal creditLimit,
        string currency,
        IEnumerable<InstallmentOrder> orders,
        DateTimeOffset utcNow)
    {
        var activeSchedules = orders
            .Where(o => !o.IsDeleted && o.Status == InstallmentOrderStatus.Approved)
            .SelectMany(o => o.Schedules)
            .Where(s => !s.IsDeleted && s.Status is InstallmentStatus.Pending or InstallmentStatus.Overdue or InstallmentStatus.PayrollDeductionFailed)
            .ToList();

        var committed = activeSchedules.Sum(s => s.RemainingAmount);
        var available = decimal.Max(0m, creditLimit - committed);
        var hasOverdue = activeSchedules.Any(s =>
            s.Status == InstallmentStatus.Overdue ||
            (s.Status == InstallmentStatus.Pending && s.DueDateUtc < utcNow));

        return new EmployeeCreditSummary(
            decimal.Round(creditLimit, 2, MidpointRounding.AwayFromZero),
            decimal.Round(committed, 2, MidpointRounding.AwayFromZero),
            decimal.Round(available, 2, MidpointRounding.AwayFromZero),
            hasOverdue,
            currency);
    }

    /// <summary>
    /// Generates an exact-sum installment schedule with configurable rounding unit and remainder placement.
    /// </summary>
    public static IReadOnlyList<InstallmentPlanEntry> GenerateSchedule(
        decimal principalAmount,
        int installmentCount,
        DateTimeOffset purchaseUtc,
        decimal roundingUnit = 1000m,
        RemainderAllocationMode remainderMode = RemainderAllocationMode.AddToLastInstallment,
        int dueDayOfMonth = 1)
    {
        if (principalAmount <= 0)
            throw new DomainException("SCHEDULE_AMOUNT_INVALID", "مبلغ اصل سفارش باید مثبت باشد.");
        if (installmentCount < 1)
            throw new DomainException("SCHEDULE_COUNT_INVALID", "تعداد اقساط باید حداقل ۱ باشد.");

        var roundedPrincipal = decimal.Round(principalAmount, 2, MidpointRounding.AwayFromZero);
        var effectiveUnit = roundingUnit > 0 ? roundingUnit : 1m;

        // If rounding unit is larger than average installment, fall back to 1 unit (or 0.01) so no installment becomes zero.
        if (roundedPrincipal / installmentCount < effectiveUnit)
        {
            effectiveUnit = roundedPrincipal >= installmentCount ? 1m : 0.01m;
        }

        var rawShare = roundedPrincipal / installmentCount;
        var baseAmount = Math.Floor(rawShare / effectiveUnit) * effectiveUnit;
        if (baseAmount <= 0)
        {
            effectiveUnit = 0.01m;
            baseAmount = Math.Floor(rawShare / effectiveUnit) * effectiveUnit;
        }

        var remainder = roundedPrincipal - (baseAmount * installmentCount);
        var clampedDueDay = Math.Clamp(dueDayOfMonth, 1, 28);

        var entries = new List<InstallmentPlanEntry>(installmentCount);
        for (var i = 1; i <= installmentCount; i++)
        {
            var amount = baseAmount;
            if (remainder != 0m)
            {
                if (remainderMode == RemainderAllocationMode.AddToFirstInstallment && i == 1)
                    amount += remainder;
                else if (remainderMode == RemainderAllocationMode.AddToLastInstallment && i == installmentCount)
                    amount += remainder;
            }

            var targetMonth = new DateTimeOffset(purchaseUtc.Year, purchaseUtc.Month, 1, 0, 0, 0, TimeSpan.Zero)
                .AddMonths(i);
            var dueDate = new DateTimeOffset(targetMonth.Year, targetMonth.Month, clampedDueDay, 0, 0, 0, TimeSpan.Zero);

            entries.Add(new InstallmentPlanEntry(i, dueDate, decimal.Round(amount, 2, MidpointRounding.AwayFromZero)));
        }

        return entries;
    }
}

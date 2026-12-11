using HamyarGhasst.Domain.Common;
using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Domain.Enums;

namespace HamyarGhasst.UnitTests;

public class InstallmentCalculatorTests
{
    [Fact]
    public void GenerateSchedule_ExactSumAndRounding_LastInstallmentGetsRemainder()
    {
        var purchaseUtc = new DateTimeOffset(2026, 3, 15, 10, 0, 0, TimeSpan.Zero);
        var entries = InstallmentCalculator.GenerateSchedule(
            10_000_000m,
            3,
            purchaseUtc,
            roundingUnit: 1000m,
            RemainderAllocationMode.AddToLastInstallment,
            dueDayOfMonth: 1);

        Assert.Equal(3, entries.Count);
        Assert.Equal(3_333_000m, entries[0].Amount);
        Assert.Equal(3_333_000m, entries[1].Amount);
        Assert.Equal(3_334_000m, entries[2].Amount);
        Assert.Equal(10_000_000m, entries.Sum(e => e.Amount));
        Assert.Equal(new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero), entries[0].DueDateUtc);
        Assert.Equal(new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero), entries[1].DueDateUtc);
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero), entries[2].DueDateUtc);
    }

    [Fact]
    public void GenerateSchedule_AddToFirstInstallment_PutsRemainderOnFirst()
    {
        var purchaseUtc = new DateTimeOffset(2026, 3, 15, 10, 0, 0, TimeSpan.Zero);
        var entries = InstallmentCalculator.GenerateSchedule(
            10_000_000m,
            3,
            purchaseUtc,
            roundingUnit: 1000m,
            RemainderAllocationMode.AddToFirstInstallment,
            dueDayOfMonth: 5);

        Assert.Equal(3_334_000m, entries[0].Amount);
        Assert.Equal(3_333_000m, entries[1].Amount);
        Assert.Equal(3_333_000m, entries[2].Amount);
        Assert.Equal(10_000_000m, entries.Sum(e => e.Amount));
    }

    [Fact]
    public void GenerateSchedule_SmallAmountBelowRoundingUnit_FallsBackWithoutZeroInstallments()
    {
        var entries = InstallmentCalculator.GenerateSchedule(
            500m,
            3,
            DateTimeOffset.UtcNow,
            roundingUnit: 1000m,
            RemainderAllocationMode.AddToLastInstallment);

        Assert.Equal(3, entries.Count);
        Assert.All(entries, e => Assert.True(e.Amount > 0));
        Assert.Equal(500m, entries.Sum(e => e.Amount));
    }

    [Fact]
    public void ComputeCreditSummary_OnlyApprovedUnpaidSchedulesCommitCredit()
    {
        var orgId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var merchantId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var awaitingOrder = new InstallmentOrder("ORD-1", "K1", orgId, empId, merchantId, "INV-1", 5_000_000m, 2);

        var approvedOrder = new InstallmentOrder("ORD-2", "K2", orgId, empId, merchantId, "INV-2", 6_000_000m, 2);
        var s1 = new InstallmentSchedule(approvedOrder.Id, 1, now.AddDays(-5), 3_000_000m);
        var s2 = new InstallmentSchedule(approvedOrder.Id, 2, now.AddDays(25), 3_000_000m);
        approvedOrder.Approve([s1, s2], now.AddDays(-35));

        // Deduct first installment via payroll
        s1.RecordPayrollResult(PayrollDeductionResult.Succeeded, 3_000_000m, "PAY-01", "کسر موفق", Guid.NewGuid(), now);

        var summary = InstallmentCalculator.ComputeCreditSummary(10_000_000m, "IRR", [awaitingOrder, approvedOrder], now);

        Assert.Equal(10_000_000m, summary.CreditLimit);
        Assert.Equal(3_000_000m, summary.CommittedAmount);
        Assert.Equal(7_000_000m, summary.AvailableCredit);
        Assert.False(summary.HasOverdueInstallments);
    }

    [Fact]
    public void ComputeCreditSummary_DetectsOverduePendingInstallment()
    {
        var orgId = Guid.NewGuid();
        var empId = Guid.NewGuid();
        var merchantId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var order = new InstallmentOrder("ORD-3", "K3", orgId, empId, merchantId, "INV-3", 2_000_000m, 1);
        var s1 = new InstallmentSchedule(order.Id, 1, now.AddDays(-2), 2_000_000m);
        order.Approve([s1], now.AddDays(-32));

        var summary = InstallmentCalculator.ComputeCreditSummary(10_000_000m, "IRR", [order], now);

        Assert.True(summary.HasOverdueInstallments);
        Assert.Equal(8_000_000m, summary.AvailableCredit);
    }
}

public class InstallmentOrderStateMachineTests
{
    [Fact]
    public void OrderTransitions_EnforceStateMachine()
    {
        var now = DateTimeOffset.UtcNow;
        var order = new InstallmentOrder("ORD-100", "IDEM-1", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "INV-100", 4_000_000m, 2);

        var s1 = new InstallmentSchedule(order.Id, 1, now.AddMonths(1), 2_000_000m);
        var s2 = new InstallmentSchedule(order.Id, 2, now.AddMonths(2), 2_000_000m);
        order.Approve([s1, s2], now);

        Assert.Equal(InstallmentOrderStatus.Approved, order.Status);

        // Cannot reject after approved
        Assert.Throws<DomainException>(() => order.Reject("late", now));

        // Partial/full settlement transitions order to Completed when all settled
        s1.RecordPayrollResult(PayrollDeductionResult.Succeeded, 2_000_000m, "B1", null, Guid.NewGuid(), now);
        order.TryMarkCompleted(now);
        Assert.Equal(InstallmentOrderStatus.Approved, order.Status);

        // Cannot cancel once a payment has been made
        Assert.Throws<DomainException>(() => order.Cancel("cancel", now));

        s2.RecordPayrollResult(PayrollDeductionResult.Succeeded, 2_000_000m, "B2", null, Guid.NewGuid(), now);
        order.TryMarkCompleted(now);
        Assert.Equal(InstallmentOrderStatus.Completed, order.Status);
    }
}

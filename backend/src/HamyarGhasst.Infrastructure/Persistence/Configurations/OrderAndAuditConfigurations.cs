using HamyarGhasst.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HamyarGhasst.Infrastructure.Persistence.Configurations;

public class InstallmentOrderConfiguration : IEntityTypeConfiguration<InstallmentOrder>
{
    public void Configure(EntityTypeBuilder<InstallmentOrder> builder)
    {
        builder.ToTable("InstallmentOrders", t =>
        {
            t.HasCheckConstraint("CK_InstallmentOrders_PrincipalAmount", "[PrincipalAmount] > 0");
            t.HasCheckConstraint("CK_InstallmentOrders_InstallmentCount", "[InstallmentCount] >= 1");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrderNumber).IsRequired().HasMaxLength(40);
        builder.Property(x => x.IdempotencyKey).IsRequired().HasMaxLength(100);
        builder.Property(x => x.InvoiceReference).IsRequired().HasMaxLength(100);
        builder.Property(x => x.PrincipalAmount).HasPrecision(18, 2);
        builder.Property(x => x.Currency).IsRequired().HasMaxLength(8);
        builder.Property(x => x.StatusReason).HasMaxLength(500);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne(x => x.Organization)
            .WithMany()
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Employee)
            .WithMany(e => e.Orders)
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Merchant)
            .WithMany(m => m.Orders)
            .HasForeignKey(x => x.MerchantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.OrderNumber).IsUnique();
        builder.HasIndex(x => new { x.MerchantId, x.IdempotencyKey }).IsUnique();
        builder.HasIndex(x => new { x.OrganizationId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.EmployeeId, x.Status });
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public class InstallmentScheduleConfiguration : IEntityTypeConfiguration<InstallmentSchedule>
{
    public void Configure(EntityTypeBuilder<InstallmentSchedule> builder)
    {
        builder.ToTable("InstallmentSchedules", t =>
        {
            t.HasCheckConstraint("CK_InstallmentSchedules_Amount", "[Amount] > 0");
            t.HasCheckConstraint("CK_InstallmentSchedules_PaidAmount", "[PaidAmount] >= 0 AND [PaidAmount] <= [Amount]");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Amount).HasPrecision(18, 2);
        builder.Property(x => x.PaidAmount).HasPrecision(18, 2);
        builder.Property(x => x.Currency).IsRequired().HasMaxLength(8);
        builder.Property(x => x.PayrollBatchRef).HasMaxLength(100);
        builder.Property(x => x.RowVersion).IsRowVersion();

        builder.HasOne(x => x.InstallmentOrder)
            .WithMany(o => o.Schedules)
            .HasForeignKey(x => x.InstallmentOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.InstallmentOrderId, x.InstallmentNumber }).IsUnique();
        builder.HasIndex(x => new { x.DueDateUtc, x.Status });
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public class InstallmentStatusHistoryConfiguration : IEntityTypeConfiguration<InstallmentStatusHistory>
{
    public void Configure(EntityTypeBuilder<InstallmentStatusHistory> builder)
    {
        builder.ToTable("InstallmentStatusHistories");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ChangedByClientId).HasMaxLength(64);
        builder.Property(x => x.Reason).IsRequired().HasMaxLength(500);
        builder.Property(x => x.PayrollReference).HasMaxLength(100);

        builder.HasOne(x => x.InstallmentSchedule)
            .WithMany(s => s.StatusHistories)
            .HasForeignKey(x => x.InstallmentScheduleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.InstallmentScheduleId, x.ChangedAtUtc });
    }
}

public class PayrollDeductionRecordConfiguration : IEntityTypeConfiguration<PayrollDeductionRecord>
{
    public void Configure(EntityTypeBuilder<PayrollDeductionRecord> builder)
    {
        builder.ToTable("PayrollDeductionRecords", t =>
        {
            t.HasCheckConstraint("CK_PayrollDeductionRecords_Amount", "[DeductedAmount] >= 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.DeductedAmount).HasPrecision(18, 2);
        builder.Property(x => x.PayrollReference).HasMaxLength(100);
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.HasOne(x => x.InstallmentSchedule)
            .WithMany(s => s.PayrollRecords)
            .HasForeignKey(x => x.InstallmentScheduleId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.OrganizationId, x.ReportingYear, x.ReportingMonth });
    }
}

public class OtpChallengeConfiguration : IEntityTypeConfiguration<OtpChallenge>
{
    public void Configure(EntityTypeBuilder<OtpChallenge> builder)
    {
        builder.ToTable("OtpChallenges");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.MobileNumber).IsRequired().HasMaxLength(16);
        builder.Property(x => x.CodeHash).IsRequired().HasMaxLength(128);
        builder.Property(x => x.ProviderMessageId).HasMaxLength(128);
        builder.Property(x => x.CorrelationId).IsRequired().HasMaxLength(64);

        builder.HasOne(x => x.InstallmentOrder)
            .WithMany(o => o.OtpChallenges)
            .HasForeignKey(x => x.InstallmentOrderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.InstallmentOrderId, x.Status });
        builder.HasIndex(x => new { x.EmployeeId, x.SentAtUtc });
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.CorrelationId).IsRequired().HasMaxLength(64);
        builder.Property(x => x.Action).IsRequired().HasMaxLength(100);
        builder.Property(x => x.ActorType).IsRequired().HasMaxLength(32);
        builder.Property(x => x.ActorId).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Outcome).IsRequired().HasMaxLength(32);
        builder.Property(x => x.EntityType).HasMaxLength(100);
        builder.Property(x => x.EntityId).HasMaxLength(100);
        builder.Property(x => x.IpAddress).HasMaxLength(64);

        builder.HasIndex(x => x.TimestampUtc);
        builder.HasIndex(x => x.CorrelationId);
        builder.HasIndex(x => new { x.OrganizationId, x.TimestampUtc });
        builder.HasIndex(x => new { x.MerchantId, x.TimestampUtc });
    }
}

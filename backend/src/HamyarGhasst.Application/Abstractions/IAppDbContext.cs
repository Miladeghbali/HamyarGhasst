using HamyarGhasst.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace HamyarGhasst.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<Organization> Organizations { get; }
    DbSet<OrganizationUnit> OrganizationUnits { get; }
    DbSet<JobPosition> JobPositions { get; }
    DbSet<Employee> Employees { get; }
    DbSet<Merchant> Merchants { get; }
    DbSet<User> Users { get; }
    DbSet<ApiAccessKey> ApiAccessKeys { get; }
    DbSet<InstallmentOrder> InstallmentOrders { get; }
    DbSet<InstallmentSchedule> InstallmentSchedules { get; }
    DbSet<InstallmentStatusHistory> InstallmentStatusHistories { get; }
    DbSet<PayrollDeductionRecord> PayrollDeductionRecords { get; }
    DbSet<OtpChallenge> OtpChallenges { get; }
    DbSet<AuditLog> AuditLogs { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<IDbContextTransaction> BeginTransactionAsync(System.Data.IsolationLevel isolationLevel, CancellationToken cancellationToken = default);
    bool IsSqlServer { get; }
}

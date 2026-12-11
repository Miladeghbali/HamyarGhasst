using System.Data;
using HamyarGhasst.Application.Abstractions;
using HamyarGhasst.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace HamyarGhasst.Infrastructure.Persistence;

public class HamyarGhasstDbContext : DbContext, IAppDbContext
{
    public HamyarGhasstDbContext(DbContextOptions<HamyarGhasstDbContext> options)
        : base(options)
    {
    }

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrganizationUnit> OrganizationUnits => Set<OrganizationUnit>();
    public DbSet<JobPosition> JobPositions => Set<JobPosition>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Merchant> Merchants => Set<Merchant>();
    public DbSet<User> Users => Set<User>();
    public DbSet<ApiAccessKey> ApiAccessKeys => Set<ApiAccessKey>();
    public DbSet<InstallmentOrder> InstallmentOrders => Set<InstallmentOrder>();
    public DbSet<InstallmentSchedule> InstallmentSchedules => Set<InstallmentSchedule>();
    public DbSet<InstallmentStatusHistory> InstallmentStatusHistories => Set<InstallmentStatusHistory>();
    public DbSet<PayrollDeductionRecord> PayrollDeductionRecords => Set<PayrollDeductionRecord>();
    public DbSet<OtpChallenge> OtpChallenges => Set<OtpChallenge>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    public bool IsSqlServer => Database.IsSqlServer();

    public Task<IDbContextTransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default)
        => Database.BeginTransactionAsync(isolationLevel, cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(HamyarGhasstDbContext).Assembly);

        // All domain entities assign Guid IDs client-side in C#, so EF Core must never infer Added entities as Modified.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var idProp = entityType.FindProperty("Id");
            if (idProp is not null && idProp.ClrType == typeof(Guid))
            {
                idProp.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
            }
        }

        if (!Database.IsSqlServer())
        {
            // Support optimistic concurrency and DateTimeOffset sorting/filtering in SQLite-based CI tests.
            foreach (var entityType in new[] { typeof(Employee), typeof(InstallmentOrder), typeof(InstallmentSchedule) })
            {
                var prop = modelBuilder.Entity(entityType).Property("RowVersion");
                prop.IsConcurrencyToken()
                    .ValueGeneratedNever();
                prop.Metadata.SetBeforeSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Save);
                prop.Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Save);
            }

            var dtoConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, long>(
                v => v.UtcTicks,
                v => new DateTimeOffset(v, TimeSpan.Zero));
            var nullableDtoConverter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset?, long?>(
                v => v.HasValue ? v.Value.UtcTicks : null,
                v => v.HasValue ? new DateTimeOffset(v.Value, TimeSpan.Zero) : null);

            foreach (var entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (var prop in entityType.GetProperties())
                {
                    if (prop.ClrType == typeof(DateTimeOffset))
                        prop.SetValueConverter(dtoConverter);
                    else if (prop.ClrType == typeof(DateTimeOffset?))
                        prop.SetValueConverter(nullableDtoConverter);
                }
            }
        }
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (!Database.IsSqlServer())
        {
            foreach (var entry in ChangeTracker.Entries().Where(e => e.State is EntityState.Added or EntityState.Modified))
            {
                var prop = entry.Properties.FirstOrDefault(p => p.Metadata.Name == "RowVersion");
                if (prop is not null)
                {
                    prop.CurrentValue = Guid.NewGuid().ToByteArray();
                }
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}

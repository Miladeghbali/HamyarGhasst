using HamyarGhasst.Domain.Entities;
using HamyarGhasst.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace HamyarGhasst.IntegrationTests;

public class DatabaseSchemaTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<HamyarGhasstDbContext> _options;

    public DatabaseSchemaTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<HamyarGhasstDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var db = new HamyarGhasstDbContext(_options);
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task DbContext_EnforcesUniqueIdempotencyPerMerchant()
    {
        await using var db = new HamyarGhasstDbContext(_options);
        var org = new Organization("ORG01", "سازمان تست", "14001234562");
        var unit = new OrganizationUnit(org.Id, "U1", "واحد مالی");
        var pos = new JobPosition(org.Id, "P1", "کارشناس", 50_000_000m);
        var emp = new Employee(org.Id, unit.Id, pos.Id, "E001", "سارا محمدی", "0013542419", "09123456789", 50_000_000m);
        var merchant = new Merchant("M01", "فروشگاه نمونه", "0451234561");

        db.Organizations.Add(org);
        db.OrganizationUnits.Add(unit);
        db.JobPositions.Add(pos);
        db.Employees.Add(emp);
        db.Merchants.Add(merchant);
        await db.SaveChangesAsync();

        var order1 = new InstallmentOrder("ORD-1", "IDEM-SAME", org.Id, emp.Id, merchant.Id, "INV-1", 5_000_000m, 2);
        var order2 = new InstallmentOrder("ORD-2", "IDEM-SAME", org.Id, emp.Id, merchant.Id, "INV-2", 5_000_000m, 2);

        db.InstallmentOrders.Add(order1);
        await db.SaveChangesAsync();

        db.InstallmentOrders.Add(order2);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task DbContext_EnforcesOptimisticConcurrencyOnEmployee()
    {
        Guid empId;
        await using (var setup = new HamyarGhasstDbContext(_options))
        {
            var org = new Organization("ORG02", "سازمان دوم", "10101234565");
            var unit = new OrganizationUnit(org.Id, "U1", "واحد مرکزی");
            var pos = new JobPosition(org.Id, "P1", "مدیر", 100_000_000m);
            var emp = new Employee(org.Id, unit.Id, pos.Id, "E002", "علی رضایی", "0451234561", "09121112233", 100_000_000m);
            setup.AddRange(org, unit, pos, emp);
            await setup.SaveChangesAsync();
            empId = emp.Id;
        }

        await using var ctx1 = new HamyarGhasstDbContext(_options);
        await using var ctx2 = new HamyarGhasstDbContext(_options);

        var e1 = await ctx1.Employees.FirstAsync(x => x.Id == empId);
        var e2 = await ctx2.Employees.FirstAsync(x => x.Id == empId);

        e1.TouchConcurrencyVersion(DateTimeOffset.UtcNow);
        await ctx1.SaveChangesAsync();

        e2.TouchConcurrencyVersion(DateTimeOffset.UtcNow.AddSeconds(1));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => ctx2.SaveChangesAsync());
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}

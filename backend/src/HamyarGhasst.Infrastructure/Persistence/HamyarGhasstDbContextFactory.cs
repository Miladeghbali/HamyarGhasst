using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HamyarGhasst.Infrastructure.Persistence;

public class HamyarGhasstDbContextFactory : IDesignTimeDbContextFactory<HamyarGhasstDbContext>
{
    public HamyarGhasstDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? "Server=.\\MILAD;Database=HamyarGhasstDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

        var optionsBuilder = new DbContextOptionsBuilder<HamyarGhasstDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sql =>
        {
            sql.MigrationsAssembly(typeof(HamyarGhasstDbContext).Assembly.FullName);
        });

        return new HamyarGhasstDbContext(optionsBuilder.Options);
    }
}

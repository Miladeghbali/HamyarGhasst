using HamyarGhasst.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HamyarGhasst.Infrastructure.Persistence.Configurations;

public class MerchantConfiguration : IEntityTypeConfiguration<Merchant>
{
    public void Configure(EntityTypeBuilder<Merchant> builder)
    {
        builder.ToTable("Merchants");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.TradeName).HasMaxLength(200);
        builder.Property(x => x.NationalId).IsRequired().HasMaxLength(11);
        builder.Property(x => x.Category).HasMaxLength(100);
        builder.Property(x => x.SettlementIban).HasMaxLength(26);
        builder.Property(x => x.ContactPhone).HasMaxLength(32);

        builder.HasIndex(x => x.Code).IsUnique();
        builder.HasIndex(x => x.NationalId).IsUnique();
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Username).IsRequired().HasMaxLength(100);
        builder.Property(x => x.Email).HasMaxLength(200);
        builder.Property(x => x.FullName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.MobileNumber).IsRequired().HasMaxLength(16);
        builder.Property(x => x.PasswordHash).IsRequired().HasMaxLength(512);

        builder.HasOne(x => x.Organization)
            .WithMany(o => o.Users)
            .HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Merchant)
            .WithMany(m => m.Users)
            .HasForeignKey(x => x.MerchantId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Employee)
            .WithMany()
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => x.Username).IsUnique();
        builder.HasIndex(x => x.OrganizationId);
        builder.HasIndex(x => x.MerchantId);
        builder.HasIndex(x => x.EmployeeId);
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

public class ApiAccessKeyConfiguration : IEntityTypeConfiguration<ApiAccessKey>
{
    public void Configure(EntityTypeBuilder<ApiAccessKey> builder)
    {
        builder.ToTable("ApiAccessKeys", t =>
        {
            t.HasCheckConstraint("CK_ApiAccessKeys_RateLimit", "[RateLimitPerMinute] > 0");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(150);
        builder.Property(x => x.ClientId).IsRequired().HasMaxLength(64);
        builder.Property(x => x.KeyHash).IsRequired().HasMaxLength(128);
        builder.Property(x => x.KeyPrefix).IsRequired().HasMaxLength(16);
        builder.Property(x => x.AllowedIpCidrs).HasMaxLength(500);

        builder.HasIndex(x => x.ClientId).IsUnique();
        builder.HasIndex(x => new { x.OwnerType, x.OwnerId });
        builder.HasQueryFilter(x => !x.IsDeleted);
    }
}

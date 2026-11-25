using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Volterp.Domain.Entities;

namespace Volterp.Infrastructure.Data.Configurations;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> entity)
    {
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => new { e.CompanyId, e.Code }).IsUnique();
        entity.HasIndex(e => new { e.CompanyId, e.ParentId });

        entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
        entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Notes).HasMaxLength(1000);
        entity.Property(e => e.AccountType).HasConversion<string>().HasMaxLength(50).IsRequired();
        entity.Property(e => e.IsPostable).HasDefaultValue(true);
        entity.Property(e => e.IsActive).HasDefaultValue(true);

        entity.HasOne<Company>()
            .WithMany()
            .HasForeignKey(e => e.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Account>()
            .WithMany()
            .HasForeignKey(e => e.ParentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

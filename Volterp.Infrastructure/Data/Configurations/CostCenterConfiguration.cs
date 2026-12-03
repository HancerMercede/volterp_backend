using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Volterp.Domain.Entities;

namespace Volterp.Infrastructure.Data.Configurations;

public class CostCenterConfiguration : IEntityTypeConfiguration<CostCenter>
{
    public void Configure(EntityTypeBuilder<CostCenter> entity)
    {
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => new { e.CompanyId, e.Code }).IsUnique();

        entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
        entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
        entity.Property(e => e.Notes).HasMaxLength(1000);
        entity.Property(e => e.IsActive).HasDefaultValue(true);

        entity.HasOne<Company>()
            .WithMany()
            .HasForeignKey(e => e.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        // The line that names a cost centre cannot outlive it.
        entity.HasMany<JournalLine>()
            .WithOne()
            .HasForeignKey(e => e.CostCenterId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

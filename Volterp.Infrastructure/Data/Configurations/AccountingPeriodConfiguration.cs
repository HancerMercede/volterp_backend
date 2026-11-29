using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Volterp.Domain.Entities;

namespace Volterp.Infrastructure.Data.Configurations;

public class AccountingPeriodConfiguration : IEntityTypeConfiguration<AccountingPeriod>
{
    public void Configure(EntityTypeBuilder<AccountingPeriod> entity)
    {
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => new { e.CompanyId, e.From, e.To }).IsUnique();

        entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        entity.Property(e => e.ReopenReason).HasMaxLength(500);

        entity.HasOne<Company>()
            .WithMany()
            .HasForeignKey(e => e.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(e => e.ClosedEntry)
            .WithMany()
            .HasForeignKey(e => e.ClosedEntryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

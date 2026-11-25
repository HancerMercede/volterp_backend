using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Volterp.Domain.Entities;

namespace Volterp.Infrastructure.Data.Configurations;

public class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> entity)
    {
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => new { e.CompanyId, e.BusinessDate });
        entity.HasIndex(e => new { e.CompanyId, e.Source, e.SourceId }).IsUnique();

        entity.Property(e => e.Code).IsRequired().HasMaxLength(50);
        entity.Property(e => e.Description).IsRequired().HasMaxLength(500);
        entity.Property(e => e.SourceCode).HasMaxLength(50);
        entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        entity.Property(e => e.Source).HasConversion<string>().HasMaxLength(50).IsRequired();
        entity.Property(e => e.ConcurrencyToken).IsConcurrencyToken().IsRequired();

        entity.HasOne<Company>()
            .WithMany()
            .HasForeignKey(e => e.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(e => e.ReversesEntry)
            .WithMany()
            .HasForeignKey(e => e.ReversesEntryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

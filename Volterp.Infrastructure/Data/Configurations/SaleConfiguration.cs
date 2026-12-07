using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Infrastructure.Data.Configurations;

public class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> entity)
    {
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => e.CompanyId);
        entity.HasIndex(e => e.Status);
        entity.HasIndex(e => e.ClienteId);
        entity.HasIndex(e => new { e.CompanyId, e.Code }).IsUnique();
        entity.HasIndex(e => new { e.CompanyId, e.BusinessDate });

        entity.Property(e => e.Code).HasMaxLength(50);
        entity.Property(e => e.ClienteName).HasMaxLength(200);
        entity.Property(e => e.Subtotal).HasPrecision(18, 2);
        entity.Property(e => e.Itbis).HasPrecision(18, 2);
        entity.Property(e => e.Total).HasPrecision(18, 2);
        entity.Property(e => e.Notes).HasColumnType("text");
        entity.Property(e => e.VoidReason).HasMaxLength(200);
        entity.Property(e => e.AnnulmentType).HasConversion<int>();
        entity.Property(e => e.Status).HasConversion<int>();
        // The two facts of the format 607 have a default the sale keeps when a
        // request does not bring them: the default lives in the model so the
        // migration seeds the rows that are already there with it.
        entity.Property(e => e.PaymentMethod).HasConversion<int>()
            .HasDefaultValue(PaymentMethod.Cash).ValueGeneratedNever();
        entity.Property(e => e.IncomeType).HasConversion<int>()
            .HasDefaultValue(IncomeType.OperatingIncome).ValueGeneratedNever();
        entity.Property(e => e.DocumentType).HasConversion<int>();
        entity.Property(e => e.ReceptorTaxId).HasMaxLength(20);
        entity.Property(e => e.ModifiedENCF).HasMaxLength(13);
        entity.Property(e => e.ModificationCode).HasConversion<int>();
        entity.Property(e => e.ModificationReason).HasMaxLength(90);

        entity.HasOne(e => e.Company)
            .WithMany(c => c.Sales)
            .HasForeignKey(e => e.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
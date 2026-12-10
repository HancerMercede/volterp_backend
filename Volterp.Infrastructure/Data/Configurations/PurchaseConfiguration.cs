using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Infrastructure.Data.Configurations;

public class PurchaseConfiguration : IEntityTypeConfiguration<Purchase>
{
    public void Configure(EntityTypeBuilder<Purchase> entity)
    {
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => e.CompanyId);
        entity.HasIndex(e => e.SupplierId);
        entity.HasIndex(e => e.Status);
        entity.HasIndex(e => new { e.CompanyId, e.Code }).IsUnique();
        entity.HasIndex(e => new { e.CompanyId, e.BusinessDate });

        entity.Property(e => e.Code).HasMaxLength(50);
        entity.Property(e => e.SupplierName).HasMaxLength(200);
        entity.Property(e => e.Status).HasConversion<string>().HasMaxLength(50).IsRequired();
        entity.Property(e => e.Total).HasPrecision(18, 2);
        entity.Property(e => e.Notes).HasMaxLength(1000);
        entity.Property(e => e.SupplierTaxId).HasMaxLength(20);
        entity.Property(e => e.Ncf).HasMaxLength(13);
        entity.Property(e => e.ModifiedNcf).HasMaxLength(13);
        // The fiscal facts of the format 606 have a default the purchase keeps
        // when a request does not bring them: the default lives in the model
        // so the migration seeds the rows that are already there with it.
        entity.Property(e => e.PaymentMethod).HasConversion<int>()
            .HasDefaultValue(PurchasePaymentMethod.Cash).ValueGeneratedNever();
        entity.Property(e => e.PurchaseKind).HasConversion<int>()
            .HasDefaultValue(PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale).ValueGeneratedNever();

        entity.HasOne(e => e.Company)
            .WithMany(c => c.Purchases)
            .HasForeignKey(e => e.CompanyId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne(e => e.Supplier)
            .WithMany()
            .HasForeignKey(e => e.SupplierId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
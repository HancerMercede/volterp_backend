using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;

namespace Volterp.Infrastructure.Data.Configurations;

public class PurchaseItemConfiguration : IEntityTypeConfiguration<PurchaseItem>
{
    public void Configure(EntityTypeBuilder<PurchaseItem> entity)
    {
        entity.HasKey(e => e.Id);
        entity.HasIndex(e => e.PurchaseId);
        entity.HasIndex(e => e.ProductId);

        entity.Property(e => e.ProductName).HasMaxLength(200).IsRequired();
        entity.Property(e => e.ProductCode).HasMaxLength(50);
        entity.Property(e => e.Quantity).IsRequired();
        entity.Property(e => e.UnitPrice).HasPrecision(18, 2);
        entity.Property(e => e.Subtotal).HasPrecision(18, 2);
        // The line keeps a copy of the rate of the product and of its
        // classification: the purchase does not move if the product is
        // re-rated or reclassified later. The default lives in the model so
        // the migration seeds the rows that are already there with it.
        entity.Property(e => e.TaxCode).HasConversion<int>().IsRequired()
            .HasDefaultValue(TaxCode.NoFacturable).ValueGeneratedNever();
        entity.Property(e => e.SupplyKind).HasConversion<int>().IsRequired()
            .HasDefaultValue(SupplyKind.Good).ValueGeneratedNever();

        entity.HasOne(e => e.Purchase)
            .WithMany(p => p.Items)
            .HasForeignKey(e => e.PurchaseId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
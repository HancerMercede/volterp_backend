using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Volterp.Application.Abstractions;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
using Xunit;

namespace Volterp.Tests.Integration;

// The reader of the 607 takes the paper of the month. A sale whose paper
// document was replaced by an e-CF (the contingency) is not in it: the e-CF
// is the valid document and the DGII already has it, so reporting both would
// be a double report.
public class DgiiReportRepositoryTests
{
    [Fact]
    public async Task TheReaderOfTheMonth_TakesThePaperAndLeavesOutTheContingencyThatBecameElectronic()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();

        context.Companies.Add(new Company
        {
            Id = companyId,
            Name = "Test Company",
            TaxId = "130862346",
            Address = "1 A Street",
            LegalName = "Test Company Legal",
            Email = "a@company.test",
            Phone = "809-555-1234",
            IsActive = true
        });

        var paperSale = NewSale(companyId, "V-1");
        context.Sales.Add(paperSale);
        context.NormalFiscalDocuments.Add(NewPaperDocument(companyId, paperSale, "B0200000001"));

        var contingencySale = NewSale(companyId, "V-2");
        context.Sales.Add(contingencySale);
        context.NormalFiscalDocuments.Add(NewPaperDocument(companyId, contingencySale, "B0200000002"));
        context.ElectronicInvoices.Add(new ElectronicInvoice
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            SaleId = contingencySale.Id,
            ENCF = "E3200000001",
            DocumentType = EcfDocumentType.Consumer,
            IssuerTaxId = "130862346",
            Subtotal = 1000m,
            Itbis = 180m,
            Total = 1180m
        });

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var rows = await repository.GetSales607SourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        rows.Should().HaveCount(1);
        rows[0].DocumentNumber.Should().Be("B0200000001",
            "the paper document that the e-CF replaced is not reported: the DGII already has the e-CF.");
    }

    private static Sale NewSale(Guid companyId, string code) => new()
    {
        Id = Guid.CreateVersion7(),
        CompanyId = companyId,
        Code = code,
        BusinessDate = new DateOnly(2026, 11, 15),
        Status = SaleStatus.Completed,
        DocumentType = EcfDocumentType.Consumer,
        Subtotal = 1000m,
        Itbis = 180m,
        Total = 1180m
    };

    private static NormalFiscalDocument NewPaperDocument(Guid companyId, Sale sale, string number) => new()
    {
        Id = Guid.CreateVersion7(),
        CompanyId = companyId,
        SaleId = sale.Id,
        Number = number,
        DocumentType = NormalFiscalDocumentType.Consumer,
        IssuerTaxId = "130862346",
        Subtotal = 1000m,
        Itbis = 180m,
        Total = 1180m,
        IssuedAt = DateTime.UtcNow
    };

    // The purchases of the 606: the completed ones of the month, with their
    // lines. A purchase that is not completed, or that is not of the month,
    // or that is of another company, does not go in the report.
    [Fact]
    public async Task TheReaderOfThePurchases_TakesTheCompletedOnesOfThePeriodAndLeavesTheRestOut()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));

        var completed = NewPurchase(companyId, "C-1", new DateOnly(2026, 11, 15), EntityStatus.Completed);
        context.Purchases.Add(completed);

        var pending = NewPurchase(companyId, "C-2", new DateOnly(2026, 11, 16), EntityStatus.Pending);
        context.Purchases.Add(pending);

        var lastMonth = NewPurchase(companyId, "C-3", new DateOnly(2026, 10, 31), EntityStatus.Completed);
        context.Purchases.Add(lastMonth);

        var nextMonth = NewPurchase(companyId, "C-4", new DateOnly(2026, 12, 1), EntityStatus.Completed);
        context.Purchases.Add(nextMonth);

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var rows = await repository.GetSales606SourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        rows.Should().HaveCount(1);
        rows[0].DocumentNumber.Should().Be("B0100000001",
            "only the completed purchases whose document date is in the period go in the report.");
    }

    [Fact]
    public async Task TheReaderOfThePurchases_LeavesOutThePurchaseOfAnotherCompany()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        var otherCompanyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));
        context.Companies.Add(NewCompany(otherCompanyId, "130862347"));

        context.Purchases.Add(NewPurchase(companyId, "C-1", new DateOnly(2026, 11, 15), EntityStatus.Completed));
        context.Purchases.Add(NewPurchase(otherCompanyId, "C-2", new DateOnly(2026, 11, 15), EntityStatus.Completed));

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var rows = await repository.GetSales606SourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        rows.Should().HaveCount(1);
        rows[0].SupplierIdentification.Should().Be("130862346");
    }

    [Fact]
    public async Task TheReaderOfThePurchases_WithARestrictedTenant_TakesOnlyThePurchasesOfThatTenant()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        var companyId = Guid.CreateVersion7();
        var otherCompanyId = Guid.CreateVersion7();

        await using (var context = new VolterpDbContext(options))
        {
            await context.Database.EnsureCreatedAsync();
            context.Companies.Add(NewCompany(companyId, "130862346"));
            context.Companies.Add(NewCompany(otherCompanyId, "130862347"));
            context.Purchases.Add(NewPurchase(companyId, "C-1", new DateOnly(2026, 11, 15), EntityStatus.Completed));
            context.Purchases.Add(NewPurchase(otherCompanyId, "C-2", new DateOnly(2026, 11, 15), EntityStatus.Completed));
            await context.SaveChangesAsync();
        }

        await using var restricted = new VolterpDbContext(options, new FixedTenantContext(companyId));

        // ACT
        var repository = new DgiiReportRepository(restricted);
        var rows = await repository.GetSales606SourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        rows.Should().HaveCount(1,
            "the tenant filter of the context leaves the purchases of the other company out.");
    }

    [Fact]
    public async Task TheReaderOfThePurchases_BringsTheLinesThatSplitTheAmount()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));

        var purchase = NewPurchase(companyId, "C-1", new DateOnly(2026, 11, 15), EntityStatus.Completed, withItem: false);
        purchase.AddItem(null, "Producto", 1, 1000m, TaxCode.ItbisTasa1, SupplyKind.Good);
        purchase.AddItem(null, "Servicio", 1, 250m, TaxCode.ItbisTasa2, SupplyKind.Service);
        context.Purchases.Add(purchase);

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var rows = await repository.GetSales606SourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        rows.Should().HaveCount(1);
        var items = rows[0].Items;
        items.Should().HaveCount(2);
        items.Should().ContainSingle(item => item.SupplyKind == SupplyKind.Good && item.Subtotal == 1000m);
        items.Should().ContainSingle(item => item.SupplyKind == SupplyKind.Service && item.Subtotal == 250m);
        items.Should().ContainSingle(item => item.TaxCode == TaxCode.ItbisTasa2);
    }

    [Fact]
    public async Task TheReaderOfThePurchases_LeavesOutThePurchaseWithoutAnNcf()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));

        var withoutNcf = NewPurchase(companyId, "C-1", new DateOnly(2026, 11, 15), EntityStatus.Completed, ncf: null);
        context.Purchases.Add(withoutNcf);

        var withNcf = NewPurchase(companyId, "C-2", new DateOnly(2026, 11, 15), EntityStatus.Completed);
        context.Purchases.Add(withNcf);

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var rows = await repository.GetSales606SourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        rows.Should().HaveCount(1);
        rows[0].DocumentNumber.Should().Be("B0100000001",
            "a purchase without a fiscal document would produce a line with an empty column, and a line the Office Virtual refuses rejects the whole file.");
    }

    [Fact]
    public async Task TheReaderOfThePurchases_LeavesOutThePurchaseWithoutTheIdentificationOfItsSupplier()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));

        var withoutSupplier = NewPurchase(
            companyId, "C-1", new DateOnly(2026, 11, 15), EntityStatus.Completed, supplierTaxId: null);
        context.Purchases.Add(withoutSupplier);

        var withSupplier = NewPurchase(companyId, "C-2", new DateOnly(2026, 11, 15), EntityStatus.Completed);
        context.Purchases.Add(withSupplier);

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var rows = await repository.GetSales606SourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        rows.Should().HaveCount(1);
        rows[0].SupplierIdentification.Should().Be("130862346",
            "a purchase without the identification of its supplier would produce a line with an empty column, and a line the Office Virtual refuses rejects the whole file.");
    }

    [Fact]
    public async Task TheReaderOfThePurchases_WithTheFactsOfTheDocument_KeepsThePurchaseUnchanged()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));

        var purchase = NewPurchase(companyId, "C-1", new DateOnly(2026, 11, 15), EntityStatus.Completed);
        context.Purchases.Add(purchase);

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var rows = await repository.GetSales606SourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        rows.Should().HaveCount(1);
        rows[0].DocumentNumber.Should().Be("B0100000001");
        rows[0].SupplierIdentification.Should().Be("130862346");
        rows[0].DocumentDate.Should().Be(new DateOnly(2026, 11, 15));
    }

    private sealed class FixedTenantContext(Guid? companyId) : ITenantContext
    {
        public Guid? CompanyId => companyId;

        public bool IsUnrestricted => false;
    }

    private static Company NewCompany(Guid companyId, string taxId) => new()
    {
        Id = companyId,
        Name = "Test Company",
        TaxId = taxId,
        Address = "1 A Street",
        LegalName = "Test Company Legal",
        Email = "a@company.test",
        Phone = "809-555-1234",
        IsActive = true
    };

    private static Purchase NewPurchase(
        Guid companyId, string code, DateOnly businessDate, EntityStatus status,
        bool withItem = true, string? ncf = "B0100000001", string? supplierTaxId = "130862346")
    {
        var purchase = new Purchase
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            Code = code,
            BusinessDate = businessDate,
            Status = status,
            SupplierName = "Proveedor",
            SupplierTaxId = supplierTaxId,
            Ncf = ncf,
            PaymentMethod = PurchasePaymentMethod.Cash,
            PurchaseKind = PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale
        };

        if (withItem)
            purchase.AddItem(null, "Producto", 1, 1000m, TaxCode.ItbisTasa1, SupplyKind.Good);

        return purchase;
    }
}

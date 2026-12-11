using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Volterp.Application.Abstractions;
using Volterp.Application.DTOs.DgiiReportDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.ElectronicInvoicing.Signing;
using Volterp.ElectronicInvoicing.Xml;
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

    // The electronic invoices the taxpayer received are read for the 606: the
    // signed document is the truth about the document, and a document that
    // does not read (its signature does not verify) stays out of the file.
    [Fact]
    public async Task TheReaderOfTheReceivedElectronicInvoices_ReadsWhatWasSigned()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));

        context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(
            companyId,
            ReceivedEcfTestDocuments.Signed(
                new DateOnly(2026, 11, 14),
                (1000m, EcfItemKind.Goods, TaxCode.ItbisTasa1),
                (250m, EcfItemKind.Services, TaxCode.ItbisTasa2))));

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var sources = await repository.GetReceivedElectronicInvoiceSourcesAsync(companyId);

        // ASSERT
        sources.Should().HaveCount(1);
        var source = sources[0];
        source.IssuerTaxId.Should().Be("130862346", "the supplier is the issuer of the signed document.");
        source.DocumentNumber.Should().Be("E310000000001");
        source.DocumentDate.Should().Be(new DateOnly(2026, 11, 14),
            "the date of the document is the date of issue of the signed document.");
        source.ExcludedReason.Should().BeNull();
        source.Items.Should().ContainSingle(item =>
            item.SupplyKind == SupplyKind.Good && item.Subtotal == 1000m && item.TaxCode == TaxCode.ItbisTasa1);
        source.Items.Should().ContainSingle(item =>
            item.SupplyKind == SupplyKind.Service && item.Subtotal == 250m && item.TaxCode == TaxCode.ItbisTasa2);
    }

    [Fact]
    public async Task TheReaderOfTheReceivedElectronicInvoices_LeavesOutTheOneOfAnotherCompany()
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

        var signed = ReceivedEcfTestDocuments.Signed(new DateOnly(2026, 11, 14));

        context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(companyId, signed, "E310000000001"));
        context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(otherCompanyId, signed, "E310000000002"));

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var sources = await repository.GetReceivedElectronicInvoiceSourcesAsync(companyId);

        // ASSERT
        sources.Should().HaveCount(1,
            "the electronic invoice of another company is not a purchase of this taxpayer.");
        sources[0].DocumentNumber.Should().Be("E310000000001");
    }

    [Fact]
    public async Task TheReaderOfTheReceivedElectronicInvoices_KeepsTheReasonOfTheOneThatDoesNotRead()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));

        context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(
            companyId,
            ReceivedEcfTestDocuments.Tampered(new DateOnly(2026, 11, 14)),
            "E310000000001"));

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var sources = await repository.GetReceivedElectronicInvoiceSourcesAsync(companyId);

        // ASSERT
        sources.Should().HaveCount(1);
        var source = sources[0];
        source.DocumentDate.Should().BeNull(
            "a document whose signature does not verify does not read, so it does not reach the file.");
        source.Items.Should().BeEmpty();
        source.ExcludedReason.Should().NotBeNullOrWhiteSpace(
            "the reason travels with the document for the screen of the period.");
    }

    // The purchases that stayed out of the file come with the reason: the
    // reader filters them out of the query that builds the file, and the
    // accountant is the one who can fix them, because a purchase left out of
    // the file is a purchase the Office Virtual would reject.
    [Fact]
    public async Task TheReaderOfTheExcludedPurchases_BringsTheOneWithoutAFiscalDocumentAndTheOneWithoutTheIdentificationOfItsSupplier()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));

        context.Purchases.Add(NewPurchase(
            companyId, "C-1", new DateOnly(2026, 11, 15), EntityStatus.Completed, ncf: null));
        context.Purchases.Add(NewPurchase(
            companyId, "C-2", new DateOnly(2026, 11, 15), EntityStatus.Completed, supplierTaxId: null));
        context.Purchases.Add(NewPurchase(
            companyId, "C-3", new DateOnly(2026, 11, 15), EntityStatus.Completed));

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var excluded = await repository.GetExcludedPurchasesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        excluded.Should().HaveCount(2);
        excluded[0].Code.Should().Be("C-1");
        excluded[0].DocumentNumber.Should().BeNull();
        excluded[0].Reason.Should().Be(DgiiExclusionReason.MissingFiscalDocument,
            "a purchase without a fiscal document would produce a line of the 606 with an empty column.");
        excluded[1].Code.Should().Be("C-2");
        excluded[1].DocumentNumber.Should().Be("B0100000001");
        excluded[1].Reason.Should().Be(DgiiExclusionReason.MissingSupplierIdentification,
            "a purchase whose supplier has no identification would produce a line of the 606 with an empty column.");
    }

    // The electronic documents that stayed out of the file come with the
    // reason: the accountant cannot fix the document itself, but it has to
    // know that it is not in the file.
    [Fact]
    public async Task TheReaderOfTheExcludedReceivedElectronicInvoices_BringsTheOneThatDoesNotReadAndTheOneThatWasRejected()
    {
        // ARRANGE
        await using var connection = new SqliteConnection("Filename=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<VolterpDbContext>().UseSqlite(connection).Options;
        await using var context = new VolterpDbContext(options);
        await context.Database.EnsureCreatedAsync();

        var companyId = Guid.CreateVersion7();
        context.Companies.Add(NewCompany(companyId, "130862346"));

        context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(
            companyId,
            ReceivedEcfTestDocuments.Tampered(new DateOnly(2026, 11, 14)),
            "E310000000001"));

        context.ReceivedElectronicInvoices.Add(ReceivedEcfTestDocuments.NewInvoice(
            companyId,
            ReceivedEcfTestDocuments.Signed(new DateOnly(2026, 11, 15)),
            "E310000000002",
            approvalStatus: ReceivedElectronicInvoiceApprovalStatus.Rejected));

        await context.SaveChangesAsync();

        // ACT
        var repository = new DgiiReportRepository(context);
        var excluded = await repository.GetExcludedReceivedElectronicInvoiceSourcesAsync(
            companyId, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));

        // ASSERT
        excluded.Should().HaveCount(2);
        excluded[0].DocumentNumber.Should().Be("E310000000001");
        excluded[0].Reason.Should().Be(DgiiExclusionReason.DocumentDoesNotRead);
        excluded[0].Detail.Should().Contain("signature",
            "the signature is the gate: the document that does not read does not reach the file.");
        excluded[0].ReceivedDate.Should().Be(new DateOnly(2026, 11, 14),
            "the period of a document that stayed out is the month it was received.");
        excluded[1].DocumentNumber.Should().Be("E310000000002");
        excluded[1].Reason.Should().Be(DgiiExclusionReason.CommercialApprovalRejected);
        excluded[1].Detail.Should().Contain("commercial approval",
            "a document the DGII rejected is not a purchase to file.");
    }
}

// The electronic invoices the taxpayer receives in the tests: the signed
// document, the way the DGII sends it, and the same document with a
// signature that does not verify.
internal static class ReceivedEcfTestDocuments
{
    public const string IssuerTaxId = "130862346";

    public const string Encf = "E310000000001";

    private static readonly X509Certificate2 Certificate = CreateCertificate();

    // The electronic invoice the taxpayer received: the signed document and
    // the facts the ERP keeps about it.
    public static ReceivedElectronicInvoice NewInvoice(
        Guid companyId,
        string signedXml,
        string encf = Encf,
        string issuerTaxId = IssuerTaxId,
        ReceivedElectronicInvoiceApprovalStatus approvalStatus = ReceivedElectronicInvoiceApprovalStatus.Received,
        DateTime? receivedAt = null)
        => new()
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            IssuerTaxId = issuerTaxId,
            ReceiverTaxId = "130862347",
            ENCF = encf,
            DocumentType = EcfDocumentType.FiscalCredit,
            SignedXml = signedXml,
            SignedAt = new DateTime(2026, 11, 14, 10, 30, 0, DateTimeKind.Utc),
            ReceivedAt = receivedAt ?? new DateTime(2026, 11, 14, 12, 0, 0, DateTimeKind.Utc),
            ApprovalStatus = approvalStatus
        };

    // A signed document with the lines it carries.
    public static string Signed(
        DateOnly issuedAt,
        params (decimal Amount, EcfItemKind Kind, TaxCode TaxCode)[] items)
        => new XmlDsigEcfSigner().Sign(new EcfXmlWriter().Write(Document(issuedAt, items)), Certificate);

    // A signed document whose amounts already include the ITBIS (the
    // "IndicadorMontoGravado" of the document says it).
    public static string SignedWithTaxIncluded(
        DateOnly issuedAt,
        params (decimal Amount, EcfItemKind Kind, TaxCode TaxCode)[] items)
        => new XmlDsigEcfSigner().Sign(
            new EcfXmlWriter().Write(Document(issuedAt, items, amountsIncludeItbis: true)),
            Certificate);

    // The same document with one byte changed after it was signed: the
    // signature does not verify anymore, and the document does not read.
    public static string Tampered(
        DateOnly issuedAt,
        params (decimal Amount, EcfItemKind Kind, TaxCode TaxCode)[] items)
        => Signed(issuedAt, items).Replace("<NombreItem>Producto</NombreItem>", "<NombreItem>Producto alterado</NombreItem>");

    private static EcfDocument Document(
        DateOnly issuedAt,
        (decimal Amount, EcfItemKind Kind, TaxCode TaxCode)[] items,
        bool amountsIncludeItbis = false)
    {
        var lines = (items.Length > 0
                ? items
                : [(1000m, EcfItemKind.Goods, TaxCode.ItbisTasa1)])
            .Select((item, index) => new EcfItem
            {
                LineNumber = index + 1,
                TaxTreatment = item.TaxCode,
                Name = item.Kind == EcfItemKind.Services ? "Servicio" : "Producto",
                Kind = item.Kind,
                Quantity = 1m,
                UnitPrice = item.Amount,
                Amount = item.Amount
            })
            .ToList();

        var moment = issuedAt.ToDateTime(new TimeOnly(10, 30));

        return new EcfDocument
        {
            DocumentType = EcfDocumentType.FiscalCredit,
            Identity = new EcfIdentity
            {
                LineAmountsIncludeItbis = amountsIncludeItbis,
                ENCF = Encf,
                SequenceExpiresAt = new DateTime(2028, 12, 31),
                TypeIncome = EcfTypeIncome.Operations,
                PaymentType = EcfPaymentType.Cash
            },
            Issuer = new EcfIssuer
            {
                TaxId = IssuerTaxId,
                BusinessName = "Proveedor SRL",
                Address = "Calle Duarte 45, Santo Domingo",
                IssuedAt = moment
            },
            Buyer = new EcfBuyer { TaxId = "130862347", BusinessName = "Comprador SRL" },
            Totals = EcfTotalsCalculator.Calculate(lines),
            Items = lines,
            SignedAt = moment
        };
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=Volterp Received E-CF Test, C=DO",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        using var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(365));

        return X509CertificateLoader.LoadPkcs12(
            certificate.Export(X509ContentType.Pfx, "received-ecf-test-password"),
            "received-ecf-test-password",
            X509KeyStorageFlags.EphemeralKeySet);
    }
}

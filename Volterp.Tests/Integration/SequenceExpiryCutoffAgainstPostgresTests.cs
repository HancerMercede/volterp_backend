using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
using Volterp.Tests.Infrastructure;
using Xunit;

namespace Volterp.Tests.Integration;

// The authorized range of numbers expires on a day, and the statement that
// takes the number compares that day with the day of today. The comparison
// happens in the database, against a 'timestamp with time zone' column, and
// the parameter that carries the cutoff is outside the converter of the
// model: it has to be a UTC instant, or the answer of the database depends
// on the time zone of the server instead of on the day of the taxpayer.
//
// This probe runs against a real Postgres: SQLite has no 'timestamp with
// time zone' and would say nothing about the zone of the comparison.
public class SequenceExpiryCutoffAgainstPostgresTests
{
    [PostgresFact]
    public async Task TheElectronicRangeIsCutAgainstTheFirstInstantOfTheUtcDay()
    {
        var databaseName = PostgresSettings.DisposableDatabaseName();

        await PostgresSettings.CreateDisposableDatabaseAsync(databaseName);

        try
        {
            var options = new DbContextOptionsBuilder<VolterpDbContext>()
                .UseNpgsql(PostgresSettings.ConnectionStringOf(databaseName))
                .Options;

            await using var context = new VolterpDbContext(options);

            await context.Database.MigrateAsync();

            var usable = NewCompany("10100000101");
            var expired = NewCompany("10100000102");

            context.Companies.Add(usable);
            context.Companies.Add(expired);

            context.ElectronicInvoiceSequences.Add(NewRange(
                usable.Id, "10100000101", EcfDocumentType.FiscalCredit, FirstInstantOfToday()));
            context.ElectronicInvoiceSequences.Add(NewRange(
                expired.Id, "10100000102", EcfDocumentType.FiscalCredit, LastInstantOfYesterday()));

            await context.SaveChangesAsync();

            var repository = new ElectronicInvoiceSequenceRepository(context);

            var number = await repository.NextSequenceAsync(usable.Id, EcfDocumentType.FiscalCredit);

            number.Should().Be(1,
                "the range that expires at the first instant of the day is still good for that day");

            var act = () => repository.NextSequenceAsync(expired.Id, EcfDocumentType.FiscalCredit);

            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*expired*",
                "the range that expired yesterday is not good for today");
        }
        finally
        {
            await PostgresSettings.DropDisposableDatabaseAsync(databaseName);
        }
    }

    [PostgresFact]
    public async Task TheNormalRangeIsCutAgainstTheFirstInstantOfTheUtcDay()
    {
        var databaseName = PostgresSettings.DisposableDatabaseName();

        await PostgresSettings.CreateDisposableDatabaseAsync(databaseName);

        try
        {
            var options = new DbContextOptionsBuilder<VolterpDbContext>()
                .UseNpgsql(PostgresSettings.ConnectionStringOf(databaseName))
                .Options;

            await using var context = new VolterpDbContext(options);

            await context.Database.MigrateAsync();

            var usable = NewCompany("10100000101");
            var expired = NewCompany("10100000102");

            context.Companies.Add(usable);
            context.Companies.Add(expired);

            context.NormalFiscalSequences.Add(NewRange(
                usable.Id, "10100000101", NormalFiscalDocumentType.FiscalCredit, FirstInstantOfToday()));
            context.NormalFiscalSequences.Add(NewRange(
                expired.Id, "10100000102", NormalFiscalDocumentType.FiscalCredit, LastInstantOfYesterday()));

            await context.SaveChangesAsync();

            var repository = new NormalFiscalSequenceRepository(context);

            await using var transaction = await context.Database.BeginTransactionAsync();

            var number = await repository.NextSequenceAsync(
                usable.Id, "10100000101", NormalFiscalDocumentType.FiscalCredit);

            await transaction.CommitAsync();

            number.Should().Be(1,
                "the range that expires at the first instant of the day is still good for that day");

            await using var expiredTransaction = await context.Database.BeginTransactionAsync();

            var act = () => repository.NextSequenceAsync(
                expired.Id, "10100000102", NormalFiscalDocumentType.FiscalCredit);

            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*expired*",
                "the range that expired yesterday is not good for today");
        }
        finally
        {
            await PostgresSettings.DropDisposableDatabaseAsync(databaseName);
        }
    }

    // The first instant of the day, in UTC: the range that expires on it is
    // still good for that day.
    private static DateTime FirstInstantOfToday()
        => DateTime.UtcNow.Date;

    // The last instant of the day before: the range that expired on it is
    // not good for today.
    private static DateTime LastInstantOfYesterday()
        => FirstInstantOfToday().AddMilliseconds(-1);

    private static Company NewCompany(string taxId) => new()
    {
        Id = Guid.CreateVersion7(),
        Name = "Distribuidora del Caribe",
        LegalName = "Distribuidora del Caribe S.R.L.",
        TaxId = taxId,
        Address = "Av. 27 de Febrero No. 42",
        Email = "contacto@distcaribe.do",
        Phone = "809-555-0101",
        IsActive = true
    };

    private static ElectronicInvoiceSequence NewRange(
        Guid companyId, string issuerTaxId, EcfDocumentType documentType, DateTime expiresAt) => new()
    {
        Id = Guid.CreateVersion7(),
        CompanyId = companyId,
        IssuerTaxId = issuerTaxId,
        DocumentType = documentType,
        From = 1,
        To = 100,
        ExpiresAt = expiresAt,
        CurrentSequence = 0
    };

    private static NormalFiscalSequence NewRange(
        Guid companyId, string issuerTaxId, NormalFiscalDocumentType documentType, DateTime expiresAt) => new()
    {
        Id = Guid.CreateVersion7(),
        CompanyId = companyId,
        IssuerTaxId = issuerTaxId,
        DocumentType = documentType,
        From = 1,
        To = 100,
        ExpiresAt = expiresAt,
        CurrentSequence = 0
    };
}

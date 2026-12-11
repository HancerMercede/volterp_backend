using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Xunit;

namespace Volterp.Tests.Infrastructure;

// Npgsql 8 only writes a DateTime with Kind=Utc into a 'timestamp with time
// zone' column. A date that arrives from the JSON of a request without a
// time zone has Kind=Unspecified, and Npgsql refuses it: the request dies
// with "Cannot write DateTime with Kind=Unspecified to PostgreSQL type
// 'timestamp with time zone', only UTC is supported."
//
// The converter of the model is the last line of defence: whatever reaches
// the database through a path nobody thought about is stored as UTC instead
// of crashing the request.
//
// This probe runs against a real Postgres, because SQLite has no 'timestamp
// with time zone' and would not reproduce the failure.
public class UtcDateTimeConverterAgainstPostgresTests
{
    [PostgresFact]
    public async Task ADateThatArrivesWithoutATimeZoneIsStoredAndReadBackAsTheSameDay()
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

            var company = new Company
            {
                Id = Guid.CreateVersion7(),
                Name = "Distribuidora del Caribe",
                LegalName = "Distribuidora del Caribe S.R.L.",
                TaxId = "101500099",
                Address = "Av. 27 de Febrero No. 42",
                Phone = "809-555-0101",
                Email = "contacto@distcaribe.do",
                IsActive = true
            };

            context.Companies.Add(company);

            // The value the JSON of a request leaves: a date and a time
            // without a time zone.
            var hireDate = new DateTime(2026, 12, 10, 8, 30, 0, DateTimeKind.Unspecified);

            hireDate.Kind.Should().Be(DateTimeKind.Unspecified,
                "this is the value that Npgsql refuses");

            context.Employees.Add(new Employee
            {
                Id = Guid.CreateVersion7(),
                CompanyId = company.Id,
                Code = "E-0001",
                FirstName = "Ana",
                LastName = "Perez",
                Email = "ana.perez@distcaribe.do",
                Phone = "809-555-0102",
                Position = "Contadora",
                Department = "Contabilidad",
                WorkSchedule = "L-V",
                HireDate = hireDate,
                Salary = 45_000m,
                Status = EntityStatus.Active
            });

            var saving = async () => await context.SaveChangesAsync();

            await saving.Should().NotThrowAsync(
                "the model converts every instant to UTC before it reaches the database");

            context.ChangeTracker.Clear();

            var saved = await context.Employees.SingleAsync(employee => employee.Code == "E-0001");

            saved.HireDate.Should().Be(hireDate,
                "the date that is stored is the date that arrived: the clock does not move");
            saved.HireDate.Kind.Should().Be(DateTimeKind.Utc,
                "the date that comes back from Postgres is UTC");
            saved.HireDate.Date.Should().Be(hireDate.Date, "it is the same day");
        }
        finally
        {
            await PostgresSettings.DropDisposableDatabaseAsync(databaseName);
        }
    }
}

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Volterp.Domain.Entities;
using Volterp.Infrastructure.Data;
using Xunit;

namespace Volterp.Tests.Services;

/// <summary>The migration seed is a frozen literal: a test proves it still matches the runtime chart.</summary>
public class AccountMigrationSeedTests
{
    private const string MigrationFile = "Volterp.Infrastructure/Migrations/20261106023523_AddAccountingAccounts.cs";

    private static readonly Guid CompanyA = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d21");
    private static readonly Guid CompanyB = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d22");

    [Fact]
    public void MigrationSeed_HasTheSameRowsAsTheDefaultChart()
    {
        // ASSERT
        var seed = ReadSeedRows();

        seed.Should().HaveCount(DefaultChart.Entries.Count);
        seed.Select(row => (row.Code, row.Name, row.AccountType))
            .Should().BeEquivalentTo(
                    DefaultChart.Entries.Select(entry => (entry.Code, entry.Name, entry.AccountType.ToString())),
                    "the default chart and the migration seed the same accounts: when the chart changes, a new migration seeds the difference, an applied migration is never edited.");
    }

    [Fact]
    public async Task MigrationSeed_Executed_SeedsTheDefaultChartOfEveryCompany()
    {
        // ARRANGE
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        connection.CreateFunction("gen_random_uuid", () => Guid.NewGuid().ToString());

        var options = new DbContextOptionsBuilder<VolterpDbContext>()
            .UseSqlite(connection)
            .Options;
        using var db = new VolterpDbContext(options);
        await db.Database.EnsureCreatedAsync();

        db.Companies.AddRange(
            new Company
            {
                Id = CompanyA,
                Name = "Empresa A",
                TaxId = "1-30-86234-6",
                Address = "1 A Street",
                LegalName = "Empresa A Legal",
                Phone = "8090000000",
                Email = "a@company.test"
            },
            new Company
            {
                Id = CompanyB,
                Name = "Empresa B",
                TaxId = "1-30-86234-7",
                Address = "2 B Street",
                LegalName = "Empresa B Legal",
                Phone = "8090000001",
                Email = "b@company.test"
            });
        await db.SaveChangesAsync();

        // ACT — the raw seed of the migration, executed over the companies.
        await db.Database.ExecuteSqlRawAsync(ToSqlite(ReadMigrationSql()));

        // ASSERT
        var companies = await db.Companies.AsNoTracking().ToListAsync();
        var accounts = await db.Accounts.AsNoTracking().ToListAsync();

        accounts.Should().HaveCount(DefaultChart.Entries.Count * companies.Count,
            "the seed covers every tenant, not only the first one.");
        foreach (var company in companies)
        {
            var chart = accounts.Where(a => a.CompanyId == company.Id).ToList();

            chart.Should().HaveCount(DefaultChart.Entries.Count);
            chart.Select(a => (a.Code, a.Name, a.AccountType.ToString()))
                .Should().BeEquivalentTo(
                    DefaultChart.Entries.Select(entry => (entry.Code, entry.Name, entry.AccountType.ToString())));
            chart.Should().OnlyContain(a => a.IsActive && a.IsPostable && a.ParentId == null);
        }
    }

    private static IReadOnlyList<(string Code, string Name, string AccountType)> ReadSeedRows()
    {
        var sql = ReadMigrationSql();
        var rows = Regex.Match(sql, @"\(VALUES(?<rows>.*?)\) AS seed", RegexOptions.Singleline)
            .Groups["rows"].Value;

        return Regex.Matches(rows, @"\('(?<code>[^']*)', '(?<name>[^']*)', '(?<type>[^']*)'\)")
            .Select(match => (
                match.Groups["code"].Value,
                match.Groups["name"].Value,
                match.Groups["type"].Value))
            .ToList();
    }

    private static string ReadMigrationSql()
    {
        var source = File.ReadAllText(MigrationPath());
        var block = source.IndexOf("\"\"\"", StringComparison.Ordinal);
        var end = source.IndexOf("\"\"\"", block + 3, StringComparison.Ordinal);

        return source[(block + 3)..end];
    }

    private static string ToSqlite(string postgresSql)
    {
        // SQLite names the columns of a VALUES source column1..columnN; the CTE keeps the names the migration uses.
        var rows = Regex.Match(postgresSql, @"\(VALUES(?<rows>.*?)\) AS seed\(""Code"", ""Name"", ""AccountType""\)",
            RegexOptions.Singleline).Groups["rows"].Value;

        return $"WITH seed(\"Code\", \"Name\", \"AccountType\") AS (VALUES{rows})\n"
            + postgresSql.Replace(
                $"CROSS JOIN (VALUES{rows}) AS seed(\"Code\", \"Name\", \"AccountType\")",
                "CROSS JOIN seed");
    }

    private static string MigrationPath()
    {
        var fromSource = Path.Combine(SourceDirectory(), "..", "..", "Volterp.Infrastructure", "Migrations",
            Path.GetFileName(MigrationFile));
        if (File.Exists(fromSource))
            return Path.GetFullPath(fromSource);

        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(start);

            while (directory is not null)
            {
                var candidate = Path.Combine(directory.FullName, "Volterp.Infrastructure", "Migrations",
                    Path.GetFileName(MigrationFile));
                if (File.Exists(candidate))
                    return candidate;

                directory = directory.Parent;
            }
        }

        throw new InvalidOperationException($"The migration {MigrationFile} was not found next to the test sources.");
    }

    private static string SourceDirectory([CallerFilePath] string sourceFile = "")
        => Path.GetDirectoryName(sourceFile)!;
}

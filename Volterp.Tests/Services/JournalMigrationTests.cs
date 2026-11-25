using System.Runtime.CompilerServices;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Volterp.Domain.Entities;
using Volterp.Infrastructure.Data;
using Xunit;

namespace Volterp.Tests.Services;

/// <summary>The journal migration is additive: it creates the journal tables and nothing else.</summary>
public class JournalMigrationTests
{
    [Fact]
    public void Migration_CreatesOnlyTheJournalTables()
    {
        // ASSERT
        var migration = File.ReadAllText(MigrationPath());

        migration.Should().Contain("name: \"JournalEntries\"");
        migration.Should().Contain("name: \"JournalLines\"");
        migration.Should().NotContain("name: \"Accounts\"",
            "the journal migration creates only the journal tables: a change to the chart is another migration.");
        migration.Should().NotContain("AlterTable",
            "the journal migration is additive: it creates tables and indexes, it never alters an existing one.");
    }

    [Fact]
    public void Migration_CarriesTheIndexesAndTheForeignKeys()
    {
        // ASSERT
        var migration = File.ReadAllText(MigrationPath());

        migration.Should().Contain("IX_JournalEntries_CompanyId_BusinessDate");
        migration.Should().Contain("IX_JournalEntries_CompanyId_Source_SourceId");
        migration.Should().Contain("IX_JournalLines_CompanyId_AccountId");
        migration.Should().Contain("FK_JournalEntries_Companies_CompanyId");
        migration.Should().Contain("FK_JournalLines_Accounts_AccountId");
        migration.Should().Contain("FK_JournalLines_JournalEntries_JournalEntryId");
        migration.Should().Contain("unique: true");
    }

    [Fact]
    public void Model_KeepsTheIdempotencyIndexAndTheConcurrencyToken()
    {
        // ASSERT — building the model also proves the tenant scope: the guard fails the build without it.
        using var db = new VolterpDbContext(SqliteOptions());

        var entry = db.Model.FindEntityType(typeof(JournalEntry))!;

        entry.GetIndexes().Should().Contain(index =>
            index.Properties.Select(p => p.Name).SequenceEqual(new[] { "CompanyId", "BusinessDate" }));
        entry.GetIndexes().Should().Contain(index =>
            index.IsUnique && index.Properties.Select(p => p.Name).SequenceEqual(new[] { "CompanyId", "Source", "SourceId" }));
        entry.FindProperty("ConcurrencyToken")!.IsConcurrencyToken.Should().BeTrue();
    }

    [Fact]
    public void Model_KeepsTheMoneyPrecisionAndTheRestrictOnTheAccount()
    {
        // ASSERT
        using var db = new VolterpDbContext(SqliteOptions());

        var line = db.Model.FindEntityType(typeof(JournalLine))!;

        line.GetIndexes().Should().Contain(index =>
            index.Properties.Select(p => p.Name).SequenceEqual(new[] { "CompanyId", "AccountId" }));
        line.FindProperty("Debit")!.GetPrecision().Should().Be(18);
        line.FindProperty("Debit")!.GetScale().Should().Be(2);
        line.FindProperty("Credit")!.GetPrecision().Should().Be(18);
        line.FindProperty("Credit")!.GetScale().Should().Be(2);

        var account = line.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(Account));
        account.DeleteBehavior.Should().Be(DeleteBehavior.Restrict,
            "the account of a posting cannot disappear: the guard answers before the delete reaches the database.");

        var entry = line.GetForeignKeys().Single(fk => fk.PrincipalEntityType.ClrType == typeof(JournalEntry));
        entry.DeleteBehavior.Should().Be(DeleteBehavior.Cascade,
            "the lines of an entry live and die with it.");
    }

    private static DbContextOptions<VolterpDbContext> SqliteOptions()
        => new DbContextOptionsBuilder<VolterpDbContext>()
            .UseSqlite("DataSource=:memory:")
            .Options;

    private static string MigrationPath()
    {
        var fromSource = Path.Combine(SourceDirectory(), "..", "..", "Volterp.Infrastructure", "Migrations");
        var found = FindMigration(fromSource);

        if (found is not null)
            return found;

        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(start);

            while (directory is not null)
            {
                found = FindMigration(Path.Combine(directory.FullName, "Volterp.Infrastructure", "Migrations"));

                if (found is not null)
                    return found;

                directory = directory.Parent;
            }
        }

        throw new InvalidOperationException("The journal migration was not found next to the test sources.");
    }

    private static string? FindMigration(string migrationsDirectory)
    {
        if (!Directory.Exists(migrationsDirectory))
            return null;

        return Directory.GetFiles(migrationsDirectory, "*.cs")
            .Where(file => !file.EndsWith(".Designer.cs"))
            .Where(file => Path.GetFileName(file).Contains("Journal"))
            .SingleOrDefault();
    }

    private static string SourceDirectory([CallerFilePath] string sourceFile = "")
        => Path.GetDirectoryName(sourceFile)!;

    // The completion of a sale posts the entry of the journal: the chart of
    // accounts of the company is part of that path.

}

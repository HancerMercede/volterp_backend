using EitherWay;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Volterp.Application.DTOs.CompanyDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.UnitOfWork;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

/// <summary>The accounts are created in the same unit of work and land with the company in the same commit.</summary>
public class AccountSeedingTests
{
    [Fact]
    public async Task AddCompanyAsync_CreatesTheDefaultChartOfTheNewCompanyInTheSameCommit()
    {
        // ARRANGE
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var commits = new CommitCounter();
        var options = new DbContextOptionsBuilder<VolterpDbContext>()
            .UseSqlite(connection)
            .AddInterceptors(commits)
            .Options;
        using var db = new VolterpDbContext(options);
        db.Database.EnsureCreated();
        commits.Reset();

        var unitOfWork = new UnitOfWork(db);
        var service = new CompanyService(unitOfWork);
        var request = new CreateCompanyDto(
            Name: "Empresa de prueba",
            TaxId: "1-30-86234-6",
            LogoUrl: null,
            Address: "1 A Street",
            LegalName: "Empresa de prueba",
            Phone: "8090000000",
            Email: "prueba@test.local");

        // ACT
        var result = await service.AddCompanyAsync(request, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, CompanyDto?>.Right>();
        var company = ((Either<Error, CompanyDto?>.Right)result).Value;
        company.Should().NotBeNull();

        var accounts = await db.Accounts
            .Where(a => a.CompanyId == company!.Id)
            .ToListAsync();

        accounts.Should().HaveCount(DefaultChart.Entries.Count,
            "every company starts with the default chart so the automatic entries always have accounts to post to.");
        accounts.Select(a => a.Code).Should().BeEquivalentTo(DefaultChart.Entries.Select(e => e.Code));
        accounts.Should().OnlyContain(a => a.IsActive && a.IsPostable);

        commits.Count.Should().Be(1,
            "the company and its chart must land in the same commit: a company without its " +
            "accounts is a broken state, not a warning.");
    }

    private sealed class CommitCounter : SaveChangesInterceptor
    {
        public int Count { get; private set; }

        public void Reset() => Count = 0;

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            Count++;
            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Count++;
            return new ValueTask<InterceptionResult<int>>(result);
        }
    }
}

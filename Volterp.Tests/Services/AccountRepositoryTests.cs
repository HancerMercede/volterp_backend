using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Volterp.Application.Abstractions;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
using Xunit;

namespace Volterp.Tests.Services;

/// <summary>The chart repository: it reuses the base members and the tenant filter scopes every query.</summary>
public class AccountRepositoryTests
{
    private static readonly Guid CompanyA = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d01");
    private static readonly Guid CompanyB = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d02");
    private static readonly Guid AccountAId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d11");
    private static readonly Guid AccountBId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d12");

    [Fact]
    public void GetByIdAsync_OverridesTheBaseMember_InsteadOfHidingIt()
    {
        // ASSERT
        var method = typeof(AccountRepository).GetMethod(
            nameof(IAccountRepository.GetByIdAsync),
            [typeof(Guid), typeof(CancellationToken)]);

        method.Should().NotBeNull();
        method!.GetBaseDefinition().DeclaringType.Should().Be(typeof(RepositoryBase<Account>),
            "a 'new' member hides the base lookup: the reader cannot tell which one runs.");
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsTheAccountOfTheTenant()
    {
        // ARRANGE
        using var fixture = new AccountRepositoryFixture();
        await fixture.InitializeAsync();

        // ACT
        var found = await fixture.Repository.GetByIdAsync(AccountAId);

        // ASSERT
        found.Should().NotBeNull();
        found!.Code.Should().Be("1101");
    }

    [Fact]
    public async Task GetByIdAsync_DoesNotReturnTheAccountOfAnotherTenant()
    {
        // ARRANGE
        using var fixture = new AccountRepositoryFixture();
        await fixture.InitializeAsync();

        // ACT
        var found = await fixture.Repository.GetByIdAsync(AccountBId);

        // ASSERT
        found.Should().BeNull("the tenant filter scopes the lookup to the company of the request.");
    }

    [Fact]
    public async Task GetAllAsync_ReturnsEveryAccountOfTheTenant_AndNoAccountOfAnotherTenant()
    {
        // ARRANGE
        using var fixture = new AccountRepositoryFixture();
        await fixture.InitializeAsync();

        // ACT
        var page = await fixture.Repository.GetAllAsync(1, 10);

        // ASSERT
        page.Items.Should().HaveCount(2,
            "the chart lists every account of the company, the inactive ones included.");
        page.Items.Select(a => a.CompanyId).Should().OnlyContain(companyId => companyId == CompanyA);
    }

    private sealed class AccountRepositoryFixture : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly VolterpDbContext _context;

        public AccountRepositoryFixture()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            var options = new DbContextOptionsBuilder<VolterpDbContext>()
                .UseSqlite(_connection)
                .Options;

            _context = new VolterpDbContext(options, new FixedTenantContext(CompanyA));
            Repository = new AccountRepository(_context);
        }

        public AccountRepository Repository { get; }

        public async Task InitializeAsync()
        {
            await _context.Database.EnsureCreatedAsync();

            _context.Companies.AddRange(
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

            _context.Accounts.AddRange(
                new Account
                {
                    Id = AccountAId,
                    CompanyId = CompanyA,
                    Code = "1101",
                    Name = "Efectivo y equivalentes",
                    AccountType = AccountType.Asset
                },
                new Account
                {
                    Id = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d13"),
                    CompanyId = CompanyA,
                    Code = "1102",
                    Name = "Cuentas por cobrar",
                    AccountType = AccountType.Asset,
                    IsActive = false
                },
                new Account
                {
                    Id = AccountBId,
                    CompanyId = CompanyB,
                    Code = "1101",
                    Name = "Efectivo y equivalentes",
                    AccountType = AccountType.Asset
                });

            await _context.SaveChangesAsync();
        }

        public void Dispose()
        {
            _context.Dispose();
            _connection.Dispose();
        }
    }

    private sealed class FixedTenantContext(Guid companyId) : ITenantContext
    {
        public Guid? CompanyId => companyId;

        public bool IsUnrestricted => false;
    }
}

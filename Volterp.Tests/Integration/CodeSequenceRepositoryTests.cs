using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
using Volterp.Infrastructure.UnitOfWork;
using Xunit;

namespace Volterp.Tests.Integration;

public class CodeSequenceRepositoryTests
{
    [Fact]
    public async Task NextValueAsync_WhenCalledTwice_ReturnsConsecutiveNumbers()
    {
        await using var fixture = new CodeSequenceFixture();
        await fixture.InitializeAsync();

        var first = await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);
        var second = await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);

        first.Should().Be(1);
        second.Should().Be(2);
    }

    [Fact]
    public async Task NextValueAsync_WithDifferentEntityTypes_KeepsSeparateSequences()
    {
        await using var fixture = new CodeSequenceFixture();
        await fixture.InitializeAsync();

        var product = await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);
        var client = await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Client);

        product.Should().Be(1);
        client.Should().Be(1);
    }

    [Fact]
    public async Task NextValueAsync_WithDifferentCompanies_KeepsSeparateSequences()
    {
        await using var fixture = new CodeSequenceFixture();
        await fixture.InitializeAsync();

        var otherCompanyId = Guid.CreateVersion7();
        await fixture.AddCompanyAsync(otherCompanyId);

        var mine = await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);
        var theirs = await fixture.Service.NextValueAsync(otherCompanyId, CodeEntityType.Product);

        mine.Should().Be(1);
        theirs.Should().Be(1);
    }

    [Fact]
    public async Task NextValueAsync_WhenTransactionRollsBack_DoesNotBurnTheNumber()
    {
        await using var fixture = new CodeSequenceFixture();
        await fixture.InitializeAsync();

        await using (var transaction = await fixture.Context.Database.BeginTransactionAsync())
        {
            await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);
            await transaction.RollbackAsync();
        }

        var afterRollback = await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);

        afterRollback.Should().Be(1);
    }

    [Fact]
    public async Task NextValueAsync_WithoutAnOpenTransaction_OpensOneSoTheAllocationCanRollBack()
    {
        await using var fixture = new CodeSequenceFixture();
        await fixture.InitializeAsync();

        var allocated = await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);
        allocated.Should().Be(1);

        // The allocation is pending: it lives in the transaction of the unit of
        // work until that unit of work commits it.
        var transaction = fixture.Context.Database.CurrentTransaction;
        transaction.Should().NotBeNull();

        await transaction!.RollbackAsync();
        await transaction.DisposeAsync();

        var afterRollback = await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);
        afterRollback.Should().Be(1);
    }

    [Fact]
    public async Task CommitAsync_WhenTheAllocationOpenedATransaction_CommitsIt()
    {
        await using var fixture = new CodeSequenceFixture();
        await fixture.InitializeAsync();

        var unitOfWork = new UnitOfWork(fixture.Context);

        await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);
        await unitOfWork.CommitAsync();

        fixture.Context.Database.CurrentTransaction.Should().BeNull();
    }

    [Fact]
    public async Task NextValueAsync_WhenCommitted_LandsARowEfCanRead()
    {
        await using var fixture = new CodeSequenceFixture();
        await fixture.InitializeAsync();

        await fixture.Service.NextValueAsync(fixture.CompanyId, CodeEntityType.Product);
        await new UnitOfWork(fixture.Context).CommitAsync();

        var row = await fixture.Context.CodeSequences.SingleAsync();

        row.CompanyId.Should().Be(fixture.CompanyId);
        row.CurrentValue.Should().Be(1);
    }

    [Fact]
    public async Task NextValueAsync_WithConcurrentCalls_ReturnsDistinctConsecutiveNumbers()
    {
        await using var fixture = new ConcurrentCodeSequenceFixture();
        await fixture.InitializeAsync();

        const int calls = 25;

        var values = await Task.WhenAll(Enumerable.Range(0, calls).Select(_ => fixture.AllocateAsync()))
            .WaitAsync(TimeSpan.FromSeconds(60));

        values.Should().BeEquivalentTo(Enumerable.Range(1, calls));
    }

    private sealed class ConcurrentCodeSequenceFixture : IAsyncDisposable
    {
        private readonly string _dataSource = $"file:volterp-codes-{Guid.CreateVersion7():N}?mode=memory&cache=shared";
        private readonly SqliteConnection _keepAlive;
        private readonly DbContextOptions<VolterpDbContext> _options;

        public ConcurrentCodeSequenceFixture()
        {
            _keepAlive = new SqliteConnection($"Data Source={_dataSource}");
            _keepAlive.Open();

            _options = new DbContextOptionsBuilder<VolterpDbContext>()
                .UseSqlite($"Data Source={_dataSource}")
                .Options;
        }

        public Guid CompanyId { get; private set; }

        public async Task InitializeAsync()
        {
            await using var context = new VolterpDbContext(_options);
            await context.Database.EnsureCreatedAsync();

            CompanyId = Guid.CreateVersion7();
            context.Companies.Add(new Company
            {
                Id = CompanyId,
                Name = "Empresa",
                TaxId = CompanyId.ToString("N")[^9..],
                Address = "Dirección",
                LegalName = "Empresa SRL",
                Phone = "8090000000",
                Email = "empresa@test.com"
            });

            await context.SaveChangesAsync();
        }

        public async Task<int> AllocateAsync()
        {
            await using var context = new VolterpDbContext(_options);
            var service = new CodeSequenceRepository(context);

            var value = await service.NextValueAsync(CompanyId, CodeEntityType.Product);

            var unitOfWork = new UnitOfWork(context);
            await unitOfWork.CommitAsync();

            return value;
        }

        public async ValueTask DisposeAsync() => await _keepAlive.DisposeAsync();
    }

    private sealed class CodeSequenceFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly VolterpDbContext _context;

        public CodeSequenceFixture()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();

            var options = new DbContextOptionsBuilder<VolterpDbContext>()
                .UseSqlite(_connection)
                .Options;

            _context = new VolterpDbContext(options);
        }

        public Guid CompanyId { get; private set; }
        public VolterpDbContext Context => _context;
        public CodeSequenceRepository Service { get; private set; } = null!;

        public async Task InitializeAsync()
        {
            await _context.Database.EnsureCreatedAsync();

            CompanyId = Guid.CreateVersion7();
            await AddCompanyAsync(CompanyId);

            Service = new CodeSequenceRepository(_context);
        }

        public async Task AddCompanyAsync(Guid companyId)
        {
            _context.Companies.Add(new Company
            {
                Id = companyId,
                Name = "Empresa",
                TaxId = companyId.ToString("N")[^9..],
                Address = "Dirección",
                LegalName = "Empresa SRL",
                Phone = "8090000000",
                Email = "empresa@test.com"
            });

            await _context.SaveChangesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await _context.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}

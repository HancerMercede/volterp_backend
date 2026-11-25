using System.Reflection;
using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Domain.Time;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

public class JournalEntryServiceTests
{
    private static readonly Guid EntryId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d90");
    private static readonly Guid AssetAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d91");
    private static readonly Guid IncomeAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d92");
    private static readonly Guid ConcurrencyToken = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d93");
    private static readonly Guid StaleConcurrencyToken = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d94");
    private static readonly Guid SourceId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d95");

    private static CreateJournalLineRequest DebitLine(Guid accountId, decimal amount = 100m)
        => new(accountId, Debit: amount);

    private static CreateJournalLineRequest CreditLine(Guid accountId, decimal amount = 100m)
        => new(accountId, Credit: amount);

    private static CreateJournalEntryRequest CreateRequest(
        IReadOnlyList<CreateJournalLineRequest>? lines = null,
        DateOnly? businessDate = null,
        JournalEntryStatus status = JournalEntryStatus.Posted,
        JournalSource source = JournalSource.Manual,
        Guid? sourceId = null)
        => new("Venta del día", lines ?? [DebitLine(AssetAccountId), CreditLine(IncomeAccountId)],
            businessDate, status, source, sourceId);

    private static UpdateJournalEntryRequest UpdateRequest(
        IReadOnlyList<CreateJournalLineRequest>? lines = null,
        Guid? concurrencyToken = null,
        JournalEntryStatus status = JournalEntryStatus.Draft,
        DateOnly? businessDate = null)
        => new("Venta corregida", lines ?? [DebitLine(AssetAccountId, 200m), CreditLine(IncomeAccountId, 200m)],
            concurrencyToken ?? ConcurrencyToken, businessDate, status);

    private static JournalEntry ExistingEntry(
        JournalEntryStatus status = JournalEntryStatus.Draft,
        Guid? companyId = null,
        Guid? concurrencyToken = null)
    {
        var entry = new JournalEntry
        {
            Id = EntryId,
            CompanyId = companyId ?? Guid7TestValues.CompanyA,
            Code = "Ast-001",
            Description = "Venta del día",
            Status = status,
            BusinessDate = new DateOnly(2026, 11, 7),
            ConcurrencyToken = concurrencyToken ?? ConcurrencyToken
        };

        entry.Lines.Add(new JournalLine { AccountId = AssetAccountId, Debit = 100m });
        entry.Lines.Add(new JournalLine { AccountId = IncomeAccountId, Credit = 100m });
        return entry;
    }

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IJournalEntryRepository> JournalEntries,
        Mock<IAccountRepository> Accounts, Mock<ICodeGeneratorService> Codes) BuildUnitOfWork()
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockJournalEntries = new Mock<IJournalEntryRepository>();
        var mockAccounts = new Mock<IAccountRepository>();
        var mockCodes = new Mock<ICodeGeneratorService>();

        mockUnitOfWork.Setup(u => u.JournalEntries).Returns(mockJournalEntries.Object);
        mockUnitOfWork.Setup(u => u.Accounts).Returns(mockAccounts.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        mockCodes
            .Setup(c => c.NextAsync(It.IsAny<Guid>(), It.IsAny<CodeEntityType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("Ast-001");

        mockJournalEntries
            .Setup(j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((JournalEntry entry, CancellationToken _) => entry);

        mockAccounts
            .Setup(a => a.GetByIdAsync(AssetAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = AssetAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "1101",
                IsPostable = true,
                IsActive = true
            });

        mockAccounts
            .Setup(a => a.GetByIdAsync(IncomeAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = IncomeAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "4011",
                IsPostable = true,
                IsActive = true
            });

        return (mockUnitOfWork, mockJournalEntries, mockAccounts, mockCodes);
    }

    private static JournalEntryService BuildService(Mock<IUnitOfWork> mockUnitOfWork, ICodeGeneratorService codes)
        => new(mockUnitOfWork.Object, new JournalEntryStagerService(mockUnitOfWork.Object, codes));

    // ─────── A balanced two-line entry is accepted ───────

    [Fact]
    public void CodeFormat_BuildsTheFriendlyCodeOfTheJournal()
    {
        // ASSERT
        CodeFormat.Build(CodeEntityType.JournalEntry, 1).Should().Be("Ast-001");
    }

    [Fact]
    public async Task CreateAsync_WithABalancedTwoLineEntry_CreatesTheEntry()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Right>();
        var dto = ((Either<Error, JournalEntryDto>.Right)result).Value;
        dto.Code.Should().Be("Ast-001");
        dto.Status.Should().Be(JournalEntryStatus.Posted);
        dto.Lines.Should().HaveCount(2);
        dto.Lines.Sum(line => line.Debit).Should().Be(100m);
        dto.Lines.Sum(line => line.Credit).Should().Be(100m);
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_StampsTheFriendlyCodeOfTheJournal()
    {
        // ARRANGE
        var (mockUnitOfWork, _, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        await service.CreateAsync(CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        mockCodes.Verify(
            c => c.NextAsync(Guid7TestValues.CompanyA, CodeEntityType.JournalEntry, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ─────── The five invariants, one failing case each ───────

    [Fact]
    public async Task CreateAsync_WithOneLine_ReturnsTheTwoLinesError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest([DebitLine(AssetAccountId)]), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The entry must have at least two lines.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithALineThatCarriesBothSides_ReturnsTheBothSidesError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest([new CreateJournalLineRequest(AssetAccountId, Debit: 100m, Credit: 100m),
                CreditLine(IncomeAccountId)]),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("A line cannot carry a debit and a credit at the same time.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithALineWithoutAnAmount_ReturnsTheOneSideError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest([new CreateJournalLineRequest(AssetAccountId), CreditLine(IncomeAccountId)]),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("A line must carry a debit or a credit greater than zero.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(-100, 100)]
    [InlineData(100, -100)]
    public async Task CreateAsync_WithANegativeAmountOnALine_ReturnsTheNegativeAmountError(decimal debit, decimal credit)
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest([new CreateJournalLineRequest(AssetAccountId, Debit: debit, Credit: credit),
                new CreateJournalLineRequest(IncomeAccountId, Debit: 200m)]),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("A line cannot carry a negative amount.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithAnUnbalancedEntry_ReturnsTheBalanceError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest([DebitLine(AssetAccountId, 100m), CreditLine(IncomeAccountId, 90m)]),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The total debit must equal the total credit.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithAnAccountThatIsNotInTheCompany_ReturnsTheAccountNotFoundError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockAccounts, mockCodes) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.GetByIdAsync(IncomeAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = IncomeAccountId,
                CompanyId = Guid7TestValues.CompanyB,
                Code = "4011",
                IsPostable = true,
                IsActive = true
            });

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("One of the accounts of the entry does not exist in this company.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithANonPostableAccount_ReturnsTheNotPostableError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockAccounts, mockCodes) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.GetByIdAsync(IncomeAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = IncomeAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "4011",
                IsPostable = false,
                IsActive = true
            });

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The account 4011 is not postable.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithAnInactiveAccount_ReturnsTheNotActiveError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockAccounts, mockCodes) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.GetByIdAsync(IncomeAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = IncomeAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "4011",
                IsPostable = true,
                IsActive = false
            });

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The account 4011 is not active.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithoutABusinessDate_StampsTheEntryWithTheBusinessDateOfToday()
    {
        // ARRANGE
        var (mockUnitOfWork, _, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        var dto = ((Either<Error, JournalEntryDto>.Right)result).Value;
        dto.BusinessDate.Should().Be(BusinessCalendar.Today(DateTime.UtcNow));
    }

    [Fact]
    public async Task CreateAsync_WithABusinessDate_KeepsIt()
    {
        // ARRANGE
        var (mockUnitOfWork, _, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);
        var businessDate = new DateOnly(2026, 11, 7);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(businessDate: businessDate), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        var dto = ((Either<Error, JournalEntryDto>.Right)result).Value;
        dto.BusinessDate.Should().Be(businessDate);
    }

    // ─────── One rounding rule at the boundary ───────

    [Fact]
    public async Task CreateAsync_WithMoreThanTwoDecimals_RoundsTheLineAmountOnce()
    {
        // ARRANGE
        var (mockUnitOfWork, _, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest([DebitLine(AssetAccountId, 100.005m), CreditLine(IncomeAccountId, 100.005m)]),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        var dto = ((Either<Error, JournalEntryDto>.Right)result).Value;
        dto.Lines.Sum(line => line.Debit).Should().Be(100m);
        dto.Lines.Sum(line => line.Credit).Should().Be(100m);
    }

    // ─────── A source document produces at most one entry ───────

    [Fact]
    public async Task CreateUncommittedAsync_WithASourceThatAlreadyHasAnEntry_ReturnsTheIdempotencyError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        mockJournalEntries
            .Setup(j => j.ExistsSourceAsync(Guid7TestValues.CompanyA, JournalSource.Sale, SourceId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateUncommittedAsync(
            CreateRequest(source: JournalSource.Sale, sourceId: SourceId),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("An entry already exists for this source.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_OfAManualEntry_DoesNotLookForAnotherEntryOfTheSource()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        await service.CreateAsync(CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT — a manual entry has no source document, so it never collides with another one.
        mockJournalEntries.Verify(
            j => j.ExistsSourceAsync(It.IsAny<Guid>(), It.IsAny<JournalSource>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ─────── A posted entry is immutable ───────

    [Fact]
    public async Task CreateAsync_WithANonManualSource_ReturnsTheManualSourceError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(source: JournalSource.Sale, sourceId: SourceId), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the manual endpoint cannot squat the slot an automatic posting owns
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("A manual entry cannot declare another source.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WhenTheCommitFails_ReturnsTheError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Database connection failed"));

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateAsync(CreateRequest(), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - a database failure is an error value, not a raw exception
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("Database connection failed");
    }

    [Fact]
    public async Task CreateUncommittedAsync_StagesTheEntryWithoutCommittingIt()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.CreateUncommittedAsync(CreateRequest(), Guid7TestValues.CompanyA,
            Guid7TestValues.UserA);

        // ASSERT - the document that owns the transaction closes it
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Right>();
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReverseAsync_StillCommitsOnce_AfterTheSeamRefactor()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry(JournalEntryStatus.Posted);
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.ReverseAsync(EntryId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the reversal moved to the seam; the commit is still the service's
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Right>();
        entry.Status.Should().Be(JournalEntryStatus.Reversed);
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Once);
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(entry, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReverseAsync_OfAnEntryThatComesFromASale_IsNotBlockedByTheManualSourceGuard()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry(JournalEntryStatus.Posted);
        entry.Source = JournalSource.Sale;
        entry.SourceId = SourceId;
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.ReverseAsync(EntryId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the mirror keeps the source of the original
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Right>();
        var dto = ((Either<Error, JournalEntryDto>.Right)result).Value;
        dto.Source.Should().Be(JournalSource.Sale);
        dto.ReversesEntryId.Should().Be(EntryId);
    }

    [Fact]
    public async Task UpdateAsync_OfAPostedEntry_ReturnsTheCannotBeEditedError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingEntry(JournalEntryStatus.Posted));

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.UpdateAsync(EntryId, UpdateRequest(), Guid7TestValues.CompanyA,
            Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("A posted entry cannot be edited; reverse it instead.");
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_OfAPostedEntry_ReturnsTheCannotBeDeletedError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingEntry(JournalEntryStatus.Posted));

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.DeleteAsync(EntryId, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("A posted entry cannot be deleted; reverse it instead.");
        mockJournalEntries.Verify(
            j => j.DeleteEntryAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─────── The stale write is rejected, never merged ───────

    [Fact]
    public async Task UpdateAsync_WithAStaleConcurrencyToken_ReturnsTheModifiedError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.UpdateAsync(EntryId, UpdateRequest(concurrencyToken: StaleConcurrencyToken),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The entry was modified by another user. Reload it and try again.");
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        entry.Description.Should().Be("Venta del día", "a rejected request changes nothing.");
    }

    [Fact]
    public async Task UpdateAsync_OfADraftEntry_ReplacesTheLinesAndRegeneratesTheToken()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.UpdateAsync(EntryId, UpdateRequest(), Guid7TestValues.CompanyA,
            Guid7TestValues.UserA);

        // ASSERT
        var dto = ((Either<Error, JournalEntryDto>.Right)result).Value;
        dto.Description.Should().Be("Venta corregida");
        dto.Lines.Should().HaveCount(2);
        dto.Lines.Sum(line => line.Debit).Should().Be(200m);
        dto.ConcurrencyToken.Should().NotBe(ConcurrencyToken);
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(entry, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(-100, 100)]
    [InlineData(100, -100)]
    public async Task UpdateAsync_WithANegativeAmountOnALine_ReturnsTheNegativeAmountError(decimal debit, decimal credit)
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var service = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new UpdateJournalEntryRequest("Venta corregida",
            [new CreateJournalLineRequest(AssetAccountId, Debit: debit, Credit: credit),
                new CreateJournalLineRequest(IncomeAccountId, Debit: 200m)],
            ConcurrencyToken);

        // ACT
        var result = await service.UpdateAsync(EntryId, request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("A line cannot carry a negative amount.");
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithANonPostableAccount_ReturnsTheNotPostableError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockAccounts, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        mockAccounts
            .Setup(a => a.GetByIdAsync(IncomeAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = IncomeAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "4011",
                IsPostable = false,
                IsActive = true
            });

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.UpdateAsync(EntryId, UpdateRequest(), Guid7TestValues.CompanyA,
            Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The account 4011 is not postable.");
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithAnInactiveAccount_ReturnsTheNotActiveError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockAccounts, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        mockAccounts
            .Setup(a => a.GetByIdAsync(IncomeAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = IncomeAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "4011",
                IsPostable = true,
                IsActive = false
            });

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.UpdateAsync(EntryId, UpdateRequest(), Guid7TestValues.CompanyA,
            Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The account 4011 is not active.");
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithAnUnbalancedEntry_ReturnsTheBalanceError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        var service = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new UpdateJournalEntryRequest("Venta corregida",
            [new CreateJournalLineRequest(AssetAccountId, Debit: 200m),
                new CreateJournalLineRequest(IncomeAccountId, Credit: 100m)],
            ConcurrencyToken);

        // ACT
        var result = await service.UpdateAsync(EntryId, request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The total debit must equal the total credit.");
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithAnUnbalancedEntryAndANonPostableAccount_ReturnsTheBalanceError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockAccounts, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        mockAccounts
            .Setup(a => a.GetByIdAsync(IncomeAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = IncomeAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "4011",
                IsPostable = false,
                IsActive = true
            });

        var service = BuildService(mockUnitOfWork, mockCodes.Object);
        var request = new UpdateJournalEntryRequest("Venta corregida",
            [new CreateJournalLineRequest(AssetAccountId, Debit: 200m),
                new CreateJournalLineRequest(IncomeAccountId, Credit: 100m)],
            ConcurrencyToken);

        // ACT
        var result = await service.UpdateAsync(EntryId, request, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT - the rules of the entry are checked before the accounts
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The total debit must equal the total credit.");
    }

    // ─────── A reversal is a mirrored entry ───────

    [Fact]
    public async Task ReverseAsync_OfAPostedEntry_CreatesTheMirrorAndMarksTheOriginal()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry(JournalEntryStatus.Posted);
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);

        JournalEntry? mirror = null;
        mockJournalEntries
            .Setup(j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()))
            .Callback<JournalEntry, CancellationToken>((added, _) => mirror = added)
            .ReturnsAsync((JournalEntry added, CancellationToken _) => added);

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.ReverseAsync(EntryId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Right>();
        var dto = ((Either<Error, JournalEntryDto>.Right)result).Value;
        dto.ReversesEntryId.Should().Be(EntryId);
        dto.Lines.Sum(line => line.Debit).Should().Be(100m);
        dto.Lines.Sum(line => line.Credit).Should().Be(100m);
        dto.Lines.Should().HaveCount(2);

        entry.Status.Should().Be(JournalEntryStatus.Reversed);
        mirror.Should().NotBeNull();
        mirror!.Lines.Should().HaveCount(2);
        mockJournalEntries.Verify(
            j => j.UpdateEntryAsync(entry, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReverseAsync_OfAnEntryWhoseAccountWasDeactivatedAfterwards_StillReversesTheEntry()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockAccounts, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry(JournalEntryStatus.Posted);
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        mockAccounts
            .Setup(a => a.GetByIdAsync(AssetAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = AssetAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "1101",
                IsPostable = true,
                IsActive = false
            });

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.ReverseAsync(EntryId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT — a correction is not a posting: closing the account does not block the correction of its history.
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Right>();
        var dto = ((Either<Error, JournalEntryDto>.Right)result).Value;
        dto.ReversesEntryId.Should().Be(EntryId);
        entry.Status.Should().Be(JournalEntryStatus.Reversed);
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReverseAsync_OfAnEntryWhoseAccountIsNotPostable_StillReversesTheEntry()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, mockAccounts, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry(JournalEntryStatus.Posted);
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        mockAccounts
            .Setup(a => a.GetByIdAsync(AssetAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = AssetAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "1101",
                IsPostable = false,
                IsActive = true
            });

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.ReverseAsync(EntryId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT — the mirror inherits the original's validity.
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Right>();
        var dto = ((Either<Error, JournalEntryDto>.Right)result).Value;
        dto.ReversesEntryId.Should().Be(EntryId);
        entry.Status.Should().Be(JournalEntryStatus.Reversed);
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReverseAsync_OfAnEntryThatIsAlreadyReversed_ReturnsTheAlreadyReversedError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingEntry(JournalEntryStatus.Reversed));

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.ReverseAsync(EntryId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The entry was already reversed.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReverseAsync_Twice_ReturnsTheAlreadyReversedError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        var entry = ExistingEntry(JournalEntryStatus.Posted);
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(entry);
        mockJournalEntries
            .Setup(j => j.ExistsSourceAsync(It.IsAny<Guid>(), It.IsAny<JournalSource>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.ReverseAsync(EntryId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("The entry was already reversed.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReverseAsync_OfADraftEntry_ReturnsTheOnlyPostedEntriesError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockJournalEntries, _, mockCodes) = BuildUnitOfWork();
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(EntryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingEntry(JournalEntryStatus.Draft));

        var service = BuildService(mockUnitOfWork, mockCodes.Object);

        // ACT
        var result = await service.ReverseAsync(EntryId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, JournalEntryDto>.Left>();
        var error = ((Either<Error, JournalEntryDto>.Left)result).Value;
        error.Message.Should().Be("Only a posted entry can be reversed.");
        mockJournalEntries.Verify(
            j => j.AddEntryAsync(It.IsAny<JournalEntry>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─────── The tenant never comes from the body ───────

    [Fact]
    public void JournalEntryDto_HasNoCompanyIdProperty()
    {
        // ASSERT — the tenant comes from the JWT, never from the request body.
        var property = typeof(JournalEntryDto)
            .GetProperty("CompanyId", BindingFlags.Public | BindingFlags.Instance);

        property.Should().BeNull(
            "the request DTO of a journal entry MUST NOT expose CompanyId. " +
            "The tenant is decided exclusively by the JWT-derived companyId " +
            "the controller passes to the application service.");
    }

    [Fact]
    public void JournalEntryRequests_CarryNeitherIdNorCompanyId()
    {
        // ASSERT — the id comes from the route and the tenant from the JWT.
        foreach (var requestType in new[] { typeof(CreateJournalEntryRequest), typeof(UpdateJournalEntryRequest) })
        {
            requestType.GetProperty("Id", BindingFlags.Public | BindingFlags.Instance).Should().BeNull(
                "the id of an entry comes from the route, never from the request body.");

            requestType.GetProperty("CompanyId", BindingFlags.Public | BindingFlags.Instance).Should().BeNull(
                "the tenant comes from the JWT-derived company, never from the request body.");
        }
    }

    // ─────── An account with journal lines cannot be deleted ───────

    [Fact]
    public async Task DeleteAsync_OfAnAccountWithJournalLines_ReturnsTheDeleteGuardError()
    {
        // ARRANGE
        var (mockUnitOfWork, _, mockAccounts, _) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.GetByIdAsync(AssetAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = AssetAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "1101"
            });
        mockAccounts
            .Setup(a => a.HasChildrenAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUnitOfWork
            .Setup(u => u.HasJournalLinesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.DeleteAsync(AssetAccountId, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("The account cannot be deleted because it has journal entries.");
        mockAccounts.Verify(
            a => a.DeleteAccountAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_OfAnAccountWithoutJournalLines_DeletesTheAccount()
    {
        // ARRANGE
        var (mockUnitOfWork, _, mockAccounts, _) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.GetByIdAsync(AssetAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = AssetAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "1101"
            });
        mockAccounts
            .Setup(a => a.HasChildrenAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUnitOfWork
            .Setup(u => u.HasJournalLinesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.DeleteAsync(AssetAccountId, Guid7TestValues.CompanyA);

        // ASSERT — the journal guard only blocks the accounts the ledger already posted to.
        result.Should().BeOfType<Either<Error, Unit>.Right>();
        mockAccounts.Verify(a => a.DeleteAccountAsync(AssetAccountId, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}

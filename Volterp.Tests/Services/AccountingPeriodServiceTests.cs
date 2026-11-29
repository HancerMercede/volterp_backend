using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.DTOs.AccountingPeriodDtos;
using Volterp.Application.DTOs.AccountingReportDtos;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

/// <summary>The closing of an accounting period: the entry that moves the result into the equity.</summary>
public class AccountingPeriodServiceTests
{
    private static readonly Guid PeriodId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5f01");
    private static readonly Guid IncomeAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5f02");
    private static readonly Guid ExpenseAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5f03");
    private static readonly Guid EquityAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5f04");
    private static readonly Guid ClosingEntryId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5f05");
    private static readonly Guid SecondClosingEntryId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5f07");
    private static readonly Guid ReversalEntryId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5f08");
    private static readonly Guid FirstAttemptSourceId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5f09");

    private static readonly DateOnly From = new(2026, 11, 1);
    private static readonly DateOnly To = new(2026, 11, 30);

    private static AccountingPeriod Period(AccountingPeriodStatus status = AccountingPeriodStatus.Open)
        => new()
        {
            Id = PeriodId,
            CompanyId = Guid7TestValues.CompanyA,
            From = From,
            To = To,
            Status = status
        };

    private static AccountMovementDto IncomeMovement(decimal debit, decimal credit)
        => new(IncomeAccountId, "4011", "Ventas de mercaderías", AccountType.Income, debit, credit);

    private static AccountMovementDto ExpenseMovement(decimal debit, decimal credit = 0m)
        => new(ExpenseAccountId, "5011", "Costo de ventas", AccountType.Expense, debit, credit);

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IAccountingPeriodRepository> Periods,
        Mock<IAccountRepository> Accounts, Mock<IAccountingReportRepository> Reports,
        Mock<IJournalEntryRepository> JournalEntries, Mock<IJournalEntryStagerService> Stager) BuildUnitOfWork(
            AccountingPeriod? period = null, params AccountMovementDto[] movements)
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockPeriods = new Mock<IAccountingPeriodRepository>();
        var mockAccounts = new Mock<IAccountRepository>();
        var mockReports = new Mock<IAccountingReportRepository>();
        var mockJournalEntries = new Mock<IJournalEntryRepository>();
        var mockStager = new Mock<IJournalEntryStagerService>();

        mockUnitOfWork.Setup(u => u.AccountingPeriods).Returns(mockPeriods.Object);
        mockUnitOfWork.Setup(u => u.Accounts).Returns(mockAccounts.Object);
        mockUnitOfWork.Setup(u => u.Reports).Returns(mockReports.Object);
        mockUnitOfWork.Setup(u => u.JournalEntries).Returns(mockJournalEntries.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        mockPeriods
            .Setup(p => p.GetPeriodByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(period);
        mockPeriods
            .Setup(p => p.AddPeriodAsync(It.IsAny<AccountingPeriod>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AccountingPeriod added, CancellationToken _) => added);
        mockPeriods
            .Setup(p => p.GetOverlappingPeriodsAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<AccountingPeriod>());

        mockAccounts
            .Setup(a => a.GetByCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Account?)null);
        mockAccounts
            .Setup(a => a.GetByCodeAsync(It.IsAny<Guid>(), "3001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = EquityAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "3001",
                Name = "Utilidades retenidas",
                AccountType = AccountType.Equity
            });

        mockReports
            .Setup(r => r.GetIncomeMovementsAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<AccountMovementDto>)movements.ToList());

        mockStager
            .Setup(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((CreateJournalEntryRequest request, Guid companyId, Guid? _, CancellationToken _) =>
                Either<Error, JournalEntry>.ToRight(new JournalEntry
                {
                    Id = ClosingEntryId,
                    CompanyId = companyId,
                    Source = request.Source,
                    SourceId = request.SourceId,
                    Status = request.Status,
                    BusinessDate = request.BusinessDate ?? default
                }));

        return (mockUnitOfWork, mockPeriods, mockAccounts, mockReports, mockJournalEntries, mockStager);
    }

    private static CreateJournalEntryRequest StagedRequest(Mock<IJournalEntryStagerService> stager)
        => stager.Invocations
            .Single(i => i.Method.Name == nameof(IJournalEntryStagerService.StageAsync))
            .Arguments[0]
            .Should()
            .BeOfType<CreateJournalEntryRequest>()
            .Subject;

    [Fact]
    public async Task CloseAsync_OfAnOpenPeriod_WritesTheClosingEntryAndClosesThePeriod()
    {
        // ARRANGE
        var period = Period();
        var (mockUnitOfWork, _, _, _, _, mockStager) = BuildUnitOfWork(period,
            IncomeMovement(0m, 1000m),
            ExpenseMovement(400m));
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.CloseAsync(PeriodId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Right>();
        var dto = ((Either<Error, AccountingPeriodDto>.Right)result).Value;
        dto.Status.Should().Be(AccountingPeriodStatus.Closed);
        dto.ClosedEntryId.Should().Be(ClosingEntryId);
        dto.ClosedBy.Should().Be(Guid7TestValues.UserA);
        dto.ClosedAt.Should().NotBeNull();

        var request = StagedRequest(mockStager);
        request.Source.Should().Be(JournalSource.Closing);
        request.SourceId.Should().NotBeNull("the attempt has its own identity.");
        request.SourceId.Should().NotBe(PeriodId, "the period id does not occupy the source of an attempt.");
        request.SourceCode.Should().Contain("2026-11-01").And.Contain("2026-11-30",
            "the source code carries the range of the period.");
        request.Status.Should().Be(JournalEntryStatus.Posted);
        request.BusinessDate.Should().Be(To, "the closing entry is dated on the last day of the period.");

        // The income is debited, the expense is credited and the result goes to the equity.
        request.Lines.Should().HaveCount(3);
        request.Lines!.Single(l => l.AccountId == IncomeAccountId).Debit.Should().Be(1000m);
        request.Lines.Single(l => l.AccountId == ExpenseAccountId).Credit.Should().Be(400m);
        request.Lines.Single(l => l.AccountId == EquityAccountId).Credit.Should().Be(600m);
        request.Lines.Sum(l => l.Debit).Should().Be(request.Lines.Sum(l => l.Credit), "the closing entry balances.");

        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CloseAsync_OfAClosedPeriod_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, _, _, _, _, mockStager) = BuildUnitOfWork(Period(AccountingPeriodStatus.Closed),
            IncomeMovement(0m, 1000m));
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.CloseAsync(PeriodId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(Constants.AccountingPeriodAlreadyClosedMessage);
        mockStager.Verify(
            s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CloseAsync_OfAnotherCompany_RefusesAndWritesNothing()
    {
        // ARRANGE
        var period = Period();
        period.CompanyId = Guid7TestValues.CompanyB;
        var (mockUnitOfWork, _, _, _, _, mockStager) = BuildUnitOfWork(period, IncomeMovement(0m, 1000m));
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.CloseAsync(PeriodId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(Constants.AccountingPeriodNotFoundMessage);
        mockStager.Verify(
            s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CloseAsync_WithoutTheEquityAccount_RefusesAndWritesNothing()
    {
        // ARRANGE - a company whose chart lacks 3001 cannot close a period.
        var (mockUnitOfWork, _, mockAccounts, _, _, mockStager) = BuildUnitOfWork(Period(),
            IncomeMovement(0m, 1000m));
        mockAccounts
            .Setup(a => a.GetByCodeAsync(It.IsAny<Guid>(), "3001", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Account?)null);
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.CloseAsync(PeriodId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(string.Format(Constants.AccountingPeriodEquityAccountNotFoundMessage, "3001"));
        mockStager.Verify(
            s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CloseAsync_OfAPeriodWithoutMovements_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, _, _, _, _, mockStager) = BuildUnitOfWork(Period());
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.CloseAsync(PeriodId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(Constants.AccountingPeriodNoMovementsMessage);
        mockStager.Verify(
            s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CloseAsync_WhenTheClosingEntryCannotBeStaged_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, _, _, _, _, mockStager) = BuildUnitOfWork(Period(), IncomeMovement(0m, 1000m));
        mockStager
            .Setup(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Either<Error, JournalEntry>.ToLeft(new Error(Constants.JournalAccountNotFoundMessage)));
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.CloseAsync(PeriodId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(Constants.JournalAccountNotFoundMessage);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CloseAsync_OfAReopenedPeriod_ClosesItAgainWithANewEntry()
    {
        // ARRANGE - a period closed, reopened and closed again: every attempt has its own identity.
        var period = Period();
        var (mockUnitOfWork, _, _, _, mockJournalEntries, mockStager) = BuildUnitOfWork(period,
            IncomeMovement(0m, 1000m));
        var attempts = 0;
        JournalEntry? firstClosing = null;

        mockStager
            .Setup(s => s.StageAsync(It.IsAny<CreateJournalEntryRequest>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((CreateJournalEntryRequest request, Guid companyId, Guid? _, CancellationToken _) =>
            {
                attempts++;
                var entry = new JournalEntry
                {
                    Id = attempts == 1 ? ClosingEntryId : SecondClosingEntryId,
                    CompanyId = companyId,
                    Source = request.Source,
                    SourceId = request.SourceId,
                    Status = request.Status,
                    BusinessDate = request.BusinessDate ?? default
                };

                if (attempts == 1)
                    firstClosing = entry;

                return Either<Error, JournalEntry>.ToRight(entry);
            });
        mockStager
            .Setup(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((JournalEntry original, Guid _, Guid? _, CancellationToken _) =>
            {
                // The stager flips the original: a posted entry is reversed, never deleted.
                original.Status = JournalEntryStatus.Reversed;
                return Either<Error, JournalEntry>.ToRight(new JournalEntry
                {
                    Id = ReversalEntryId,
                    Source = JournalSource.Closing,
                    SourceId = original.Id,
                    ReversesEntryId = original.Id
                });
            });
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => id == firstClosing?.Id ? firstClosing : null);

        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var closed = await service.CloseAsync(PeriodId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var reopened = await service.ReopenAsync(PeriodId, new ReopenAccountingPeriodRequest("El cierre fue erróneo"),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);
        var closedAgain = await service.CloseAsync(PeriodId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        closed.Should().BeOfType<Either<Error, AccountingPeriodDto>.Right>();
        reopened.Should().BeOfType<Either<Error, AccountingPeriodDto>.Right>();
        closedAgain.Should().BeOfType<Either<Error, AccountingPeriodDto>.Right>();

        var dto = ((Either<Error, AccountingPeriodDto>.Right)closedAgain).Value;
        dto.Status.Should().Be(AccountingPeriodStatus.Closed);
        dto.ClosedEntryId.Should().Be(SecondClosingEntryId, "the second attempt is a new entry.");
        dto.ClosedEntryId.Should().NotBe(ClosingEntryId);
        firstClosing!.Status.Should().Be(JournalEntryStatus.Reversed, "the first closing stays reversed.");
        mockStager.Verify(s => s.StageReversalAsync(firstClosing!, Guid7TestValues.CompanyA,
            Guid7TestValues.UserA, It.IsAny<CancellationToken>()), Times.Once);
        mockJournalEntries.Verify(j => j.DeleteEntryAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Never);

        var staged = mockStager.Invocations
            .Where(i => i.Method.Name == nameof(IJournalEntryStagerService.StageAsync))
            .Select(i => (CreateJournalEntryRequest)i.Arguments[0])
            .ToList();
        staged.Should().HaveCount(2);
        staged[0].SourceId!.Value.Should().NotBe(staged[1].SourceId!.Value,
            "every attempt has its own identity.");
        staged[1].SourceId.Should().NotBe(PeriodId, "the period id does not occupy the source of an attempt.");
        staged[1].SourceCode.Should().Contain("2026-11-01").And.Contain("2026-11-30",
            "the source code carries the range of the period.");
    }

    [Fact]
    public async Task ReopenAsync_OfAClosedPeriod_ReversesTheClosingEntryAndOpensThePeriod()
    {
        // ARRANGE
        var period = Period(AccountingPeriodStatus.Closed);
        period.ClosedEntryId = ClosingEntryId;
        var (mockUnitOfWork, _, _, _, mockJournalEntries, mockStager) = BuildUnitOfWork(period);
        var closingEntry = new JournalEntry
        {
            Id = ClosingEntryId,
            CompanyId = Guid7TestValues.CompanyA,
            Source = JournalSource.Closing,
            SourceId = FirstAttemptSourceId,
            Status = JournalEntryStatus.Posted
        };
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(closingEntry);
        mockStager
            .Setup(s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((JournalEntry original, Guid _, Guid? _, CancellationToken _) =>
                Either<Error, JournalEntry>.ToRight(new JournalEntry
                {
                    Id = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5f06"),
                    Source = JournalSource.Closing,
                    SourceId = original.Id,
                    ReversesEntryId = original.Id
                }));
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.ReopenAsync(PeriodId, new ReopenAccountingPeriodRequest("El cierre fue erróneo"),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Right>();
        var dto = ((Either<Error, AccountingPeriodDto>.Right)result).Value;
        dto.Status.Should().Be(AccountingPeriodStatus.Open);
        dto.ReopenReason.Should().Be("El cierre fue erróneo");
        dto.ReopenedBy.Should().Be(Guid7TestValues.UserA);
        dto.ReopenedAt.Should().NotBeNull();

        mockStager.Verify(
            s => s.StageReversalAsync(closingEntry, Guid7TestValues.CompanyA, Guid7TestValues.UserA,
                It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ReopenAsync_WithoutAReason_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, _, _, _, mockJournalEntries, mockStager) =
            BuildUnitOfWork(Period(AccountingPeriodStatus.Closed));
        mockJournalEntries
            .Setup(j => j.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new JournalEntry { Id = ClosingEntryId, CompanyId = Guid7TestValues.CompanyA });
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.ReopenAsync(PeriodId, new ReopenAccountingPeriodRequest("  "),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(Constants.AccountingPeriodReopenReasonRequiredMessage);
        mockStager.Verify(
            s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReopenAsync_OfAnOpenPeriod_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, _, _, _, _, mockStager) = BuildUnitOfWork(Period());
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.ReopenAsync(PeriodId, new ReopenAccountingPeriodRequest("Una corrección"),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(Constants.AccountingPeriodNotClosedMessage);
        mockStager.Verify(
            s => s.StageReversalAsync(It.IsAny<JournalEntry>(), It.IsAny<Guid>(), It.IsAny<Guid?>(),
                It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReopenAsync_OfAnotherCompany_RefusesAndWritesNothing()
    {
        // ARRANGE
        var period = Period(AccountingPeriodStatus.Closed);
        period.CompanyId = Guid7TestValues.CompanyB;
        var (mockUnitOfWork, _, _, _, _, mockStager) = BuildUnitOfWork(period);
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.ReopenAsync(PeriodId, new ReopenAccountingPeriodRequest("Una corrección"),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(Constants.AccountingPeriodNotFoundMessage);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WritesThePeriodOfTheCompany()
    {
        // ARRANGE
        var (mockUnitOfWork, mockPeriods, _, _, _, _) = BuildUnitOfWork();
        var service = new AccountingPeriodService(mockUnitOfWork.Object, Mock.Of<IJournalEntryStagerService>());

        // ACT
        var result = await service.CreateAsync(new CreateAccountingPeriodRequest(From, To),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Right>();
        var dto = ((Either<Error, AccountingPeriodDto>.Right)result).Value;
        dto.From.Should().Be(From);
        dto.To.Should().Be(To);
        dto.Status.Should().Be(AccountingPeriodStatus.Open);

        mockPeriods.Verify(
            p => p.AddPeriodAsync(It.Is<AccountingPeriod>(period =>
                period.CompanyId == Guid7TestValues.CompanyA
                && period.From == From
                && period.To == To), It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithADuplicateRange_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockPeriods, _, _, _, _) = BuildUnitOfWork();
        mockPeriods
            .Setup(p => p.GetPeriodByRangeAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Period());
        var service = new AccountingPeriodService(mockUnitOfWork.Object, Mock.Of<IJournalEntryStagerService>());

        // ACT
        var result = await service.CreateAsync(new CreateAccountingPeriodRequest(From, To),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(Constants.AccountingPeriodAlreadyExistsMessage);
        mockPeriods.Verify(
            p => p.AddPeriodAsync(It.IsAny<AccountingPeriod>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithAnInvertedPeriod_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockPeriods, _, _, _, _) = BuildUnitOfWork();
        var service = new AccountingPeriodService(mockUnitOfWork.Object, Mock.Of<IJournalEntryStagerService>());

        // ACT
        var result = await service.CreateAsync(new CreateAccountingPeriodRequest(To, From),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(Constants.AccountingPeriodRangeInvalidMessage);
        mockPeriods.Verify(
            p => p.AddPeriodAsync(It.IsAny<AccountingPeriod>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CloseAsync_OfAPeriodWithALoss_DebitsTheEquity()
    {
        // ARRANGE
        var period = Period();
        var (mockUnitOfWork, _, _, _, _, mockStager) = BuildUnitOfWork(period,
            ExpenseMovement(400m));
        var service = new AccountingPeriodService(mockUnitOfWork.Object, mockStager.Object);

        // ACT
        var result = await service.CloseAsync(PeriodId, Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Right>();

        var request = StagedRequest(mockStager);
        request.Lines.Single(l => l.AccountId == ExpenseAccountId).Credit.Should().Be(400m);
        request.Lines.Single(l => l.AccountId == EquityAccountId).Debit.Should().Be(400m,
            "a loss takes the equity down.");
        request.Lines.Single(l => l.AccountId == EquityAccountId).Credit.Should().Be(0m);
        request.Lines.Sum(l => l.Debit).Should().Be(request.Lines.Sum(l => l.Credit), "the closing entry balances.");
    }

    [Fact]
    public async Task CreateAsync_WithAnOverlappingPeriod_RefusesAndWritesNothing()
    {
        // ARRANGE
        var (mockUnitOfWork, mockPeriods, _, _, _, _) = BuildUnitOfWork();
        mockPeriods
            .Setup(p => p.GetOverlappingPeriodsAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { Period() });
        var service = new AccountingPeriodService(mockUnitOfWork.Object, Mock.Of<IJournalEntryStagerService>());

        // ACT
        var result = await service.CreateAsync(new CreateAccountingPeriodRequest(From, To),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountingPeriodDto>.Left>();
        ((Either<Error, AccountingPeriodDto>.Left)result).Value.Message
            .Should().Be(string.Format(Constants.AccountingPeriodOverlapsMessage, From, To));
        mockPeriods.Verify(
            p => p.AddPeriodAsync(It.IsAny<AccountingPeriod>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetAllAsync_ReturnsThePeriodsOfTheCompany()
    {
        // ARRANGE
        var (mockUnitOfWork, mockPeriods, _, _, _, _) = BuildUnitOfWork();
        mockPeriods
            .Setup(p => p.GetAllPeriodsAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PagedResult<AccountingPeriod>
            {
                RowCount = 1,
                PageNumber = 1,
                PageSize = 10,
                PageCount = 1,
                Items = [Period()]
            });
        var service = new AccountingPeriodService(mockUnitOfWork.Object, Mock.Of<IJournalEntryStagerService>());

        // ACT
        var result = await service.GetAllAsync(1, 10, Guid7TestValues.CompanyA);

        // ASSERT
        result.Items.Should().HaveCount(1);
        result.Items[0].Id.Should().Be(PeriodId);
        result.Items[0].Status.Should().Be(AccountingPeriodStatus.Open);
    }
}

using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.DTOs.AccountingReportDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

public class AccountingReportServiceTests
{
    private static readonly Guid AssetAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5e01");
    private static readonly Guid LiabilityAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5e02");
    private static readonly Guid IncomeAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5e03");
    private static readonly Guid ExpenseAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5e04");

    private static readonly DateOnly From = new(2026, 11, 1);
    private static readonly DateOnly To = new(2026, 11, 30);

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IAccountingReportRepository> Reports) BuildUnitOfWork(
        params AccountMovementDto[] movements)
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockReports = new Mock<IAccountingReportRepository>();

        mockUnitOfWork.Setup(u => u.Reports).Returns(mockReports.Object);
        mockReports
            .Setup(r => r.GetAccountMovementDtosAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<AccountMovementDto>)movements.ToList());
        mockReports
            .Setup(r => r.GetIncomeMovementsAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<AccountMovementDto>)movements.ToList());

        return (mockUnitOfWork, mockReports);
    }

    private static AccountMovementDto AssetMovement(decimal debit, decimal credit = 0m)
        => new(AssetAccountId, "1102", "Cuentas por cobrar", AccountType.Asset, debit, credit);

    private static AccountMovementDto LiabilityMovement(decimal debit, decimal credit)
        => new(LiabilityAccountId, "2102", "ITBIS por pagar", AccountType.Liability, debit, credit);

    private static AccountMovementDto IncomeMovement(decimal debit, decimal credit)
        => new(IncomeAccountId, "4011", "Ventas", AccountType.Income, debit, credit);

    private static AccountMovementDto ExpenseMovement(decimal debit, decimal credit = 0m)
        => new(ExpenseAccountId, "5011", "Costo de ventas", AccountType.Expense, debit, credit);

    [Fact]
    public async Task GetBalanceAsync_WithMovements_ReturnsTheTotalsAndTheDifference()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(
            AssetMovement(100m),
            IncomeMovement(0m, 100m));
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetBalanceAsync(From, To, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, BalanceDto>.Right>();
        var dto = ((Either<Error, BalanceDto>.Right)result).Value;
        dto.From.Should().Be(From);
        dto.To.Should().Be(To);
        dto.TotalDebit.Should().Be(100m);
        dto.TotalCredit.Should().Be(100m);
        dto.Difference.Should().Be(0m, "every entry balances, so the ledger balances.");
        dto.Accounts.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetBalanceAsync_WithoutMovements_ReturnsAnEmptyZeroBalance()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork();
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetBalanceAsync(From, To, Guid7TestValues.CompanyA);

        // ASSERT
        var dto = ((Either<Error, BalanceDto>.Right)result).Value;
        dto.Accounts.Should().BeEmpty();
        dto.TotalDebit.Should().Be(0m);
        dto.TotalCredit.Should().Be(0m);
        dto.Difference.Should().Be(0m);
    }

    [Fact]
    public async Task GetBalanceAsync_SignsTheBalanceOnTheNaturalSideOfTheAccount()
    {
        // ARRANGE — an asset carries its balance on the debit side, a liability on the credit side.
        var (mockUnitOfWork, _) = BuildUnitOfWork(
            AssetMovement(100m),
            LiabilityMovement(0m, 60m),
            IncomeMovement(0m, 40m));
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetBalanceAsync(From, To, Guid7TestValues.CompanyA);

        // ASSERT
        var dto = ((Either<Error, BalanceDto>.Right)result).Value;
        dto.Accounts.Single(a => a.AccountId == AssetAccountId).Balance.Should().Be(100m);
        dto.Accounts.Single(a => a.AccountId == LiabilityAccountId).Balance.Should().Be(60m);
        dto.Accounts.Single(a => a.AccountId == IncomeAccountId).Balance.Should().Be(40m);
    }

    [Fact]
    public async Task GetBalanceAsync_WithoutAPeriod_ReturnsAnError()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork();
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetBalanceAsync(null, null, Guid7TestValues.CompanyA);

        // ASSERT
        var message = result.Match(error => error.Message, _ => string.Empty);
        message.Should().Be(Constants.AccountingReportPeriodRequiredMessage);
    }

    [Fact]
    public async Task GetBalanceAsync_WithAnInvertedPeriod_ReturnsAnError()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork();
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetBalanceAsync(To, From, Guid7TestValues.CompanyA);

        // ASSERT
        var message = result.Match(error => error.Message, _ => string.Empty);
        message.Should().Be(Constants.AccountingReportPeriodInvertedMessage);
    }

    [Fact]
    public async Task GetIncomeStatementAsync_WithIncomeAndExpenses_ReturnsTheNetResult()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(
            IncomeMovement(0m, 500m),
            ExpenseMovement(200m));
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetIncomeStatementAsync(From, To, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, IncomeStatementDto>.Right>();
        var dto = ((Either<Error, IncomeStatementDto>.Right)result).Value;
        dto.From.Should().Be(From);
        dto.To.Should().Be(To);
        dto.TotalIncome.Should().Be(500m);
        dto.TotalExpense.Should().Be(200m);
        dto.NetResult.Should().Be(300m);
        dto.Lines.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetIncomeStatementAsync_WithBalanceSheetAccounts_DoesNotReturnThem()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork(
            AssetMovement(100m),
            LiabilityMovement(0m, 40m),
            IncomeMovement(0m, 60m));
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetIncomeStatementAsync(From, To, Guid7TestValues.CompanyA);

        // ASSERT
        var dto = ((Either<Error, IncomeStatementDto>.Right)result).Value;
        dto.Lines.Should().HaveCount(1);
        dto.Lines.Should().NotContain(line =>
            line.AccountType == AccountType.Asset
            || line.AccountType == AccountType.Liability
            || line.AccountType == AccountType.Equity);
        dto.TotalIncome.Should().Be(60m);
    }

    [Fact]
    public async Task GetIncomeStatementAsync_WithoutMovements_ReturnsZeroTotalsAndAnEmptyList()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork();
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetIncomeStatementAsync(From, To, Guid7TestValues.CompanyA);

        // ASSERT
        var dto = ((Either<Error, IncomeStatementDto>.Right)result).Value;
        dto.Lines.Should().NotBeNull();
        dto.Lines.Should().BeEmpty();
        dto.TotalIncome.Should().Be(0m);
        dto.TotalExpense.Should().Be(0m);
        dto.NetResult.Should().Be(0m);
    }

    [Fact]
    public async Task GetIncomeStatementAsync_WithoutAPeriod_ReturnsAnError()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork();
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetIncomeStatementAsync(null, null, Guid7TestValues.CompanyA);

        // ASSERT
        var message = result.Match(error => error.Message, _ => string.Empty);
        message.Should().Be(Constants.AccountingReportPeriodRequiredMessage);
    }

    [Fact]
    public async Task GetIncomeStatementAsync_WithAnInvertedPeriod_ReturnsAnError()
    {
        // ARRANGE
        var (mockUnitOfWork, _) = BuildUnitOfWork();
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetIncomeStatementAsync(To, From, Guid7TestValues.CompanyA);

        // ASSERT
        var message = result.Match(error => error.Message, _ => string.Empty);
        message.Should().Be(Constants.AccountingReportPeriodInvertedMessage);
    }

    [Fact]
    public async Task GetIncomeStatementAsync_SignsTheAmountOnTheNaturalSideOfTheAccount()
    {
        // ARRANGE — an income account debited by a discount still carries a credit-positive amount.
        var (mockUnitOfWork, _) = BuildUnitOfWork(
            IncomeMovement(20m, 150m),
            ExpenseMovement(80m, 30m));
        var service = new AccountingReportService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetIncomeStatementAsync(From, To, Guid7TestValues.CompanyA);

        // ASSERT
        var dto = ((Either<Error, IncomeStatementDto>.Right)result).Value;
        dto.Lines.Single(line => line.AccountType == AccountType.Income).Amount.Should().Be(130m);
        dto.Lines.Single(line => line.AccountType == AccountType.Expense).Amount.Should().Be(50m);
    }
}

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

    private static readonly DateOnly From = new(2026, 11, 1);
    private static readonly DateOnly To = new(2026, 11, 30);

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IAccountingReportRepository> Reports) BuildUnitOfWork(
        params AccountMovement[] movements)
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockReports = new Mock<IAccountingReportRepository>();

        mockUnitOfWork.Setup(u => u.Reports).Returns(mockReports.Object);
        mockReports
            .Setup(r => r.GetAccountMovementsAsync(
                It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<AccountMovement>)movements.ToList());

        return (mockUnitOfWork, mockReports);
    }

    private static AccountMovement AssetMovement(decimal debit, decimal credit = 0m)
        => new(AssetAccountId, "1102", "Cuentas por cobrar", AccountType.Asset, debit, credit);

    private static AccountMovement LiabilityMovement(decimal debit, decimal credit)
        => new(LiabilityAccountId, "2102", "ITBIS por pagar", AccountType.Liability, debit, credit);

    private static AccountMovement IncomeMovement(decimal debit, decimal credit)
        => new(IncomeAccountId, "4011", "Ventas", AccountType.Income, debit, credit);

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
}

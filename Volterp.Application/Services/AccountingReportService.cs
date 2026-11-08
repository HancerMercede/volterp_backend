using EitherWay;
using Volterp.Application.DTOs.AccountingReportDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Enums;

namespace Volterp.Application.Services;

public class AccountingReportService(IUnitOfWork unitOfWork) : IAccountingReportService
{
    private sealed record Period(DateOnly From, DateOnly To);

    public async Task<Either<Error, BalanceDto>> GetBalanceAsync(DateOnly? from, DateOnly? to, Guid companyId,
        CancellationToken ct = default)
    {
        return await EitherAsync<Error, Period>
            .FromRight(new Period(from ?? default(DateOnly), to ?? default(DateOnly)))
            .Ensure(period => period.From != default && period.To != default,
                new Error(Constants.AccountingReportPeriodRequiredMessage))
            .Ensure(period => period.From <= period.To,
                new Error(Constants.AccountingReportPeriodInvertedMessage))
            .FlatMap(async period => await BuildBalanceAsync(period, companyId, ct), ex => new Error(ex.Message))
            .Run();
    }

    private async Task<BalanceDto> BuildBalanceAsync(Period period, Guid companyId, CancellationToken ct)
    {
        var movements = await unitOfWork.Reports.GetAccountMovementsAsync(companyId, period.From, period.To, ct);
        var accounts = movements.Select(ToBalance).ToList();

        var totalDebit = accounts.Sum(account => account.Debit);
        var totalCredit = accounts.Sum(account => account.Credit);

        return new BalanceDto(
            period.From,
            period.To,
            totalDebit,
            totalCredit,
            totalDebit - totalCredit,
            accounts);
    }

    private static AccountBalanceDto ToBalance(AccountMovement movement)
        => new(
            movement.AccountId,
            movement.Code,
            movement.Name,
            movement.AccountType,
            movement.Debit,
            movement.Credit,
            SignedBalance(movement));

    // An asset and an expense carry their balance on the debit side; the rest on the credit side.
    private static decimal SignedBalance(AccountMovement movement)
        => movement.AccountType is AccountType.Asset or AccountType.Expense
            ? movement.Debit - movement.Credit
            : movement.Credit - movement.Debit;
}

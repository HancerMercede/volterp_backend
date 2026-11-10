using EitherWay;
using Volterp.Application.DTOs.AccountDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;

namespace Volterp.Application.Services;

public class AccountService(IUnitOfWork unitOfWork) : IAccountService
{
    public async Task<PagedResult<AccountDto>> GetAllAsync(int pageNumber, int pageSize, CancellationToken ct = default)
    {
        var accounts = await unitOfWork.Accounts.GetAllAsync(pageNumber, pageSize, ct);
        return accounts.MapTo<Account, AccountDto>();
    }

    public async Task<Either<Error, AccountDto?>> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async accountId => await unitOfWork.Accounts.GetByIdAsync(accountId, ct),
                error=> new Error(error.Message))
            .Map(account => account?.MapTo<Account, AccountDto>())
            .Run();
    }

    public async Task<Either<Error, AccountDto>> CreateAsync(CreateAccountRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, CreateAccountRequest>
            .FromRight(request)
            .Ensure(r => !string.IsNullOrWhiteSpace(r.Code), new Error(Constants.CodeRequiredMessage))
            .Ensure(r=>!string.IsNullOrEmpty(r.Name), new Error(Constants.NameRequiredMessage))
            .Map(r => r.Project())
            .Map(account =>
            {
                account.CompanyId = companyId;
                if (userId.HasValue) 
                    account.SetCreatedBy(userId.Value);
                return account;
            })
            .FlatMap(async account => await unitOfWork.Accounts.ExistsCodeAsync(companyId, account.Code, null, ct)
                // The code is unique per company: another tenant may own the same code, so the lookup is scoped.
                ? Either<Error, Account>.ToLeft(new Error(Constants.CodeAlreadyInUseMessage))
                : await EnsureParentIsValidAsync(account, account.Code, account.ParentId, companyId, ct))
            .FlatMap(async account =>
            {
                await unitOfWork.Accounts.AddAccountAsync(account, ct);
                await unitOfWork.CommitAsync(ct);
                return account;
            }, ex => new Error(ex.Message))
            .Map(account => account.MapTo<Account, AccountDto>())
            .Run();
    }

    public async Task<Either<Error, AccountDto>> UpdateAsync(Guid id, UpdateAccountRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default)
    {
        var projected = request.Project();

        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async accountId =>  await unitOfWork.Accounts.GetByIdAsync(accountId, ct),
                error => new Error(error.Message))
            .Ensure(account => account is not null && account.CompanyId == companyId,
                new Error(Constants.AccountNotFoundMessage))
            .Ensure(_ => !string.IsNullOrWhiteSpace(projected.Code),
                new Error(Constants.CodeRequiredMessage))
            .FlatMap(async account => await unitOfWork.Accounts.ExistsCodeAsync(companyId, projected.Code, id, ct)
                // The row being updated is excluded from the lookup: an account may keep its own code.
                ? Either<Error, Account>.ToLeft(new Error(Constants.CodeAlreadyInUseMessage))
                : Either<Error, Account>.ToRight(account!))
            .FlatMap(async account => await EnsureParentIsValidAsync(account, projected.Code, projected.ParentId,
                companyId, ct))
            .FlatMap(async account => await EnsurePostableIsKeptAsync(account, projected, companyId, ct))
            .Map(account =>
            {
                account.Apply(a => a.MapFrom(projected));
                account.MarkUpdated();
                if (userId.HasValue) account.SetUpdatedBy(userId.Value);
                return account;
            })
            .FlatMap(async account =>
            {
                await unitOfWork.Accounts.UpdateAccountAsync(account, ct);
                await unitOfWork.CommitAsync(ct);
                return account;
            }, error => new Error(error.Message))
            .Map(account => account.MapTo<Account, AccountDto>())
            .Run();
    }

    public async Task<Either<Error, Unit>> DeleteAsync(Guid id, Guid companyId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error(Constants.IdMustNotBeEmptyMessage))
            .FlatMap(async accountId => Either<Error, Account?>.ToRight(
                await unitOfWork.Accounts.GetByIdAsync(accountId, ct)))
            .Ensure(account => account is not null && account.CompanyId == companyId,
                new Error(Constants.AccountNotFoundMessage))
            .Map(account => account!)
            .FlatMap(async account => await unitOfWork.Accounts.HasChildrenAsync(companyId, account.Id, ct)
                // Deleting an account with children would leave the chart pointing at a missing parent.
                ? Either<Error, Account>.ToLeft(new Error(Constants.AccountHasChildrenMessage))
                : Either<Error, Account>.ToRight(account))
            .FlatMap(async account => await unitOfWork.HasJournalLinesAsync(companyId, account.Id, ct)
                // The ledger keeps the account alive: a posting would lose the account it names.
                ? Either<Error, Account>.ToLeft(new Error(Constants.AccountHasJournalLinesMessage))
                : Either<Error, Account>.ToRight(account))
            .FlatMap(async account =>
            {
                await unitOfWork.Accounts.DeleteAccountAsync(account.Id, ct);
                await unitOfWork.CommitAsync(ct);
                return new Unit();
            }, error => new Error(error.Message))
            .Run();
    }

    /// <summary>The parent lives in the company, the child code starts with the parent code, and an account is never its own parent.</summary>
    private async Task<Either<Error, Account>> EnsureParentIsValidAsync(Account account, string code, Guid? parentId,
        Guid companyId, CancellationToken ct)
    {
        if (!parentId.HasValue)
            return Either<Error, Account>.ToRight(account);

        // A stored account is never its own parent; a new one has no id yet.
        if (account.Id != Guid.Empty && parentId == account.Id)
            return Either<Error, Account>.ToLeft(new Error(Constants.AccountCannotBeItsOwnParentMessage));

        var parent = await unitOfWork.Accounts.GetByIdAsync(parentId.Value, ct);

        if (parent is null || parent.CompanyId != companyId)
            return Either<Error, Account>.ToLeft(new Error(Constants.ParentNotFoundMessage));

        if (!code.StartsWith(parent.Code, StringComparison.Ordinal))
            return Either<Error, Account>.ToLeft(new Error(Constants.ChildCodeMustStartWithParentMessage));

        return Either<Error, Account>.ToRight(account);
    }

    /// <summary>An account that carries journal lines stays a posting account.</summary>
    private async Task<Either<Error, Account>> EnsurePostableIsKeptAsync(Account account, Account projected,
        Guid companyId, CancellationToken ct)
    {
        // Only a change counts: an account that is already non-postable stays editable.
        if (!account.IsPostable || projected.IsPostable)
            return Either<Error, Account>.ToRight(account);

        return await unitOfWork.HasJournalLinesAsync(companyId, account.Id, ct)
            ? Either<Error, Account>.ToLeft(new Error(Constants.AccountCannotBeUnpostableMessage))
            : Either<Error, Account>.ToRight(account);
    }
}

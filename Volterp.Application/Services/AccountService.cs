using EitherWay;
using Volterp.Application.DTOs.AccountDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;

namespace Volterp.Application.Services;

public class AccountService(IUnitOfWork unitOfWork) : IAccountService
{
    private const string CodeRequiredMessage = "The code is required.";
    private const string CodeAlreadyInUseMessage = "The code is already in use.";
    private const string ParentNotFoundMessage = "The parent account not found.";
    private const string ChildCodeMustStartWithParentMessage = "The child code must start with the parent code.";
    private const string AccountNotFoundMessage = "Account not found.";
    private const string AccountHasChildrenMessage = "The account cannot be deleted because it has child accounts.";

    public async Task<PagedResult<AccountDto>> GetAllAsync(int pageNumber, int pageSize, CancellationToken ct = default)
    {
        var accounts = await unitOfWork.Accounts.GetAllAsync(pageNumber, pageSize, ct);
        return accounts.MapTo<Account, AccountDto>();
    }

    public async Task<Either<Error, AccountDto?>> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async accountId => await unitOfWork.Accounts.GetByIdAsync(accountId, ct),
                ex => new Error(ex.Message))
            .Map(account => account is null ? null : account.MapTo<Account, AccountDto>())
            .Run();
    }

    public async Task<Either<Error, AccountDto>> CreateAsync(CreateAccountRequest request, Guid companyId,
        Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, CreateAccountRequest>
            .FromRight(request)
            .Ensure(r => !string.IsNullOrWhiteSpace(r.Code), new Error(CodeRequiredMessage))
            .Map(r => r.Project())
            .Map(account =>
            {
                account.CompanyId = companyId;
                if (userId.HasValue) account.SetCreatedBy(userId.Value);
                return account;
            })
            .FlatMap(async account =>
            {
                // The code is unique per company: another tenant may own the same code, so the lookup is scoped.
                if (await unitOfWork.Accounts.ExistsCodeAsync(companyId, account.Code, null, ct))
                    throw new Exception(CodeAlreadyInUseMessage);

                await EnsureParentIsValidAsync(account.Code, account.ParentId, companyId, ct);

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
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async accountId => await unitOfWork.Accounts.GetByIdAsync(accountId, ct),
                ex => new Error(ex.Message))
            .Ensure(account => account is not null && account.CompanyId == companyId,
                new Error(AccountNotFoundMessage))
            .Map(account => account!)
            .FlatMap(async account =>
            {
                var projected = request.Project();

                if (string.IsNullOrWhiteSpace(projected.Code))
                    throw new Exception(CodeRequiredMessage);

                // The row being updated is excluded from the lookup: an account may keep its own code.
                if (await unitOfWork.Accounts.ExistsCodeAsync(companyId, projected.Code, id, ct))
                    throw new Exception(CodeAlreadyInUseMessage);

                await EnsureParentIsValidAsync(projected.Code, projected.ParentId, companyId, ct);

                account.Apply(a =>
                {
                    a.Code = projected.Code;
                    a.Name = projected.Name;
                    a.AccountType = projected.AccountType;
                    a.ParentId = projected.ParentId;
                    a.IsPostable = projected.IsPostable;
                    a.IsActive = projected.IsActive;
                    a.Notes = projected.Notes;
                    a.MarkUpdated();
                });

                if (userId.HasValue) account.SetUpdatedBy(userId.Value);

                await unitOfWork.Accounts.UpdateAccountAsync(account, ct);
                await unitOfWork.CommitAsync(ct);
                return account;
            }, ex => new Error(ex.Message))
            .Map(account => account.MapTo<Account, AccountDto>())
            .Run();
    }

    public async Task<Either<Error, Unit>> DeleteAsync(Guid id, Guid companyId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async accountId => await unitOfWork.Accounts.GetByIdAsync(accountId, ct),
                ex => new Error(ex.Message))
            .Ensure(account => account is not null && account.CompanyId == companyId,
                new Error(AccountNotFoundMessage))
            .Map(account => account!)
            .FlatMap(async account =>
            {
                // Deleting an account with children would leave the chart pointing at a missing parent.
                if (await unitOfWork.Accounts.HasChildrenAsync(companyId, account.Id, ct))
                    throw new Exception(AccountHasChildrenMessage);

                await unitOfWork.Accounts.DeleteAccountAsync(account.Id, ct);
                await unitOfWork.CommitAsync(ct);
                return new Unit();
            }, ex => new Error(ex.Message))
            .Run();
    }

    /// <summary>The child code must start with the parent code, so the hierarchy reads from the code alone.</summary>
    private async Task EnsureParentIsValidAsync(string code, Guid? parentId, Guid companyId, CancellationToken ct)
    {
        if (!parentId.HasValue)
            return;

        var parent = await unitOfWork.Accounts.GetByIdAsync(parentId.Value, ct);

        if (parent is null || parent.CompanyId != companyId)
            throw new Exception(ParentNotFoundMessage);

        if (!code.StartsWith(parent.Code, StringComparison.Ordinal))
            throw new Exception(ChildCodeMustStartWithParentMessage);
    }
}

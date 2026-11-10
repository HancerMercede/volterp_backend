using System.Reflection;
using EitherWay;
using FluentAssertions;
using Moq;
using Volterp.Application.DTOs.AccountDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.Services;

public class AccountServiceTests
{
    private static readonly Guid AccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d80");
    private static readonly Guid ParentAccountId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d81");

    private static CreateAccountRequest CreateRequest(
        string code = "1101",
        string name = "Efectivo y equivalentes",
        AccountType accountType = AccountType.Asset,
        Guid? parentId = null,
        bool isPostable = true,
        bool isActive = true,
        string? notes = null)
        => new(code, name, accountType, parentId, isPostable, isActive, notes);

    private static UpdateAccountRequest UpdateRequest(
        string code = "1101",
        string name = "Efectivo y equivalentes",
        AccountType accountType = AccountType.Asset,
        Guid? parentId = null,
        bool isPostable = true,
        bool isActive = true,
        string? notes = null)
        => new(code, name, accountType, parentId, isPostable, isActive, notes);

    private static Account ExistingAccount(
        string code = "1101",
        string name = "Efectivo y equivalentes",
        AccountType accountType = AccountType.Asset,
        Guid? parentId = null,
        bool isPostable = true,
        bool isActive = true,
        Guid? companyId = null)
        => new()
        {
            Id = AccountId,
            CompanyId = companyId ?? Guid7TestValues.CompanyA,
            Code = code,
            Name = name,
            AccountType = accountType,
            ParentId = parentId,
            IsPostable = isPostable,
            IsActive = isActive
        };

    private static (Mock<IUnitOfWork> UnitOfWork, Mock<IAccountRepository> Accounts) BuildUnitOfWork()
    {
        var mockUnitOfWork = new Mock<IUnitOfWork>();
        var mockAccounts = new Mock<IAccountRepository>();

        mockUnitOfWork.Setup(u => u.Accounts).Returns(mockAccounts.Object);
        mockUnitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        return (mockUnitOfWork, mockAccounts);
    }

    // ─────── The code is the accountant's own identifier ───────

    [Fact]
    public async Task CreateAsync_WithABlankCode_ReturnsTheValidationError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(code: "   "), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Left>();
        var error = ((Either<Error, AccountDto>.Left)result).Value;
        error.Message.Should().Be("The code is required.");
        mockAccounts.Verify(
            a => a.AddAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithAPaddedCode_TrimsTheCode()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();

        Account? persisted = null;
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockAccounts
            .Setup(a => a.AddAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()))
            .Callback<Account, CancellationToken>((account, _) => persisted = account)
            .ReturnsAsync((Account account, CancellationToken ct) => account);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT — the code arrives padded, the service trims it
        var result = await service.CreateAsync(
            CreateRequest(code: "  1101  "), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Right>();
        var dto = ((Either<Error, AccountDto>.Right)result).Value;
        dto.Code.Should().Be("1101");
        persisted.Should().NotBeNull();
        persisted!.Code.Should().Be("1101");
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WithADuplicateCodeInTheSameCompany_ReturnsTheCodeAlreadyInUseError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(Guid7TestValues.CompanyA, "1101", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(code: "1101"), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Left>();
        var error = ((Either<Error, AccountDto>.Left)result).Value;
        error.Message.Should().Be("The code is already in use.");
        mockAccounts.Verify(
            a => a.AddAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithACodeUsedInAnotherCompany_CreatesTheAccount()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();

        // The code belongs to another tenant, but the lookup is scoped to this company.
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(Guid7TestValues.CompanyB, "1101", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(Guid7TestValues.CompanyA, "1101", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockAccounts
            .Setup(a => a.AddAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Account account, CancellationToken ct) => account);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(code: "1101"), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Right>();
        var dto = ((Either<Error, AccountDto>.Right)result).Value;
        dto.Code.Should().Be("1101");
        mockAccounts.Verify(
            a => a.ExistsCodeAsync(Guid7TestValues.CompanyA, "1101", null, It.IsAny<CancellationToken>()),
            Times.Once);
        mockAccounts.Verify(
            a => a.ExistsCodeAsync(Guid7TestValues.CompanyB, "1101", null, It.IsAny<CancellationToken>()),
            Times.Never);
    }

    // ─────── The hierarchy: the parent lives in the same company and owns the code ───────

    [Fact]
    public async Task CreateAsync_WithAParentOfAnotherCompany_ReturnsTheParentNotFoundError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockAccounts
            .Setup(a => a.GetByIdAsync(ParentAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingAccount(code: "1101", companyId: Guid7TestValues.CompanyB));

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(code: "1101-01", parentId: ParentAccountId),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Left>();
        var error = ((Either<Error, AccountDto>.Left)result).Value;
        error.Message.Should().Be("The parent account not found.");
        mockAccounts.Verify(
            a => a.AddAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WithAChildCodeThatDoesNotStartWithTheParentCode_ReturnsTheHierarchyError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockAccounts
            .Setup(a => a.GetByIdAsync(ParentAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingAccount(code: "1101", companyId: Guid7TestValues.CompanyA));

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(code: "2201", parentId: ParentAccountId),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Left>();
        var error = ((Either<Error, AccountDto>.Left)result).Value;
        error.Message.Should().Be("The child code must start with the parent code.");
        mockAccounts.Verify(
            a => a.AddAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─────── A non-postable account is still a valid account of the chart ───────

    [Fact]
    public async Task CreateAsync_WithANonPostableAccount_CreatesTheAccount()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockAccounts
            .Setup(a => a.AddAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Account account, CancellationToken ct) => account);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.CreateAsync(
            CreateRequest(code: "1101", isPostable: false), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Right>();
        var dto = ((Either<Error, AccountDto>.Right)result).Value;
        dto.IsPostable.Should().BeFalse(
            "a non-postable account is a valid account of the chart; only the journal rejects it later.");
        mockAccounts.Verify(
            a => a.AddAccountAsync(It.Is<Account>(acc => !acc.IsPostable), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    // ─────── IsActive and IsPostable can be toggled ───────

    [Fact]
    public async Task UpdateAsync_TogglingIsActiveAndIsPostable_PersistsTheFlags()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        var account = ExistingAccount();

        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockAccounts
            .Setup(a => a.UpdateAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(
            AccountId,
            UpdateRequest(code: "1101", isPostable: false, isActive: false),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Right>();
        var dto = ((Either<Error, AccountDto>.Right)result).Value;
        dto.IsPostable.Should().BeFalse();
        dto.IsActive.Should().BeFalse();
        account.IsPostable.Should().BeFalse();
        account.IsActive.Should().BeFalse();
        account.UpdatedAt.Should().NotBeNull("an update must leave the audit trail.");
        mockAccounts.Verify(a => a.UpdateAccountAsync(account, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ─────── An account that carries journal lines stays a posting account ───────

    [Fact]
    public async Task UpdateAsync_OfAnAccountWithJournalLines_CannotBeMadeNonPostable()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        var account = ExistingAccount();

        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUnitOfWork
            .Setup(u => u.HasJournalLinesAsync(Guid7TestValues.CompanyA, AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(
            AccountId,
            UpdateRequest(code: "1101", isPostable: false),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Left>();
        var error = ((Either<Error, AccountDto>.Left)result).Value;
        error.Message.Should().Be("The account cannot be made non-postable because it has journal entries.");
        account.IsPostable.Should().BeTrue("a rejected request changes nothing.");
        mockAccounts.Verify(
            a => a.UpdateAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_OfAnAccountWithJournalLines_CanBeDeactivated()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        var account = ExistingAccount();

        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUnitOfWork
            .Setup(u => u.HasJournalLinesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(
            AccountId,
            UpdateRequest(code: "1101", isActive: false),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT — closing an account stops the new postings; its history stays and stays correctable.
        result.Should().BeOfType<Either<Error, AccountDto>.Right>();
        var dto = ((Either<Error, AccountDto>.Right)result).Value;
        dto.IsActive.Should().BeFalse();
        dto.IsPostable.Should().BeTrue();
        mockAccounts.Verify(a => a.UpdateAccountAsync(account, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_OfAnAccountWithJournalLines_ChangesItsNameAndKeepsItsFlags()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        var account = ExistingAccount();

        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUnitOfWork
            .Setup(u => u.HasJournalLinesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(
            AccountId,
            UpdateRequest(code: "1101", name: "Efectivo y equivalentes reasignado"),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Right>();
        var dto = ((Either<Error, AccountDto>.Right)result).Value;
        dto.Name.Should().Be("Efectivo y equivalentes reasignado");
        dto.IsPostable.Should().BeTrue();
        dto.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateAsync_OfAnAccountWithJournalLinesThatIsAlreadyNonPostable_ChangesItsName()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        var account = ExistingAccount(isPostable: false);

        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockUnitOfWork
            .Setup(u => u.HasJournalLinesAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(
            AccountId,
            UpdateRequest(code: "1101", name: "Grupo reasignado", isPostable: false),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT — the rule is a delta: keeping a flag off is not turning it off.
        result.Should().BeOfType<Either<Error, AccountDto>.Right>();
        var dto = ((Either<Error, AccountDto>.Right)result).Value;
        dto.Name.Should().Be("Grupo reasignado");
        dto.IsPostable.Should().BeFalse();
    }

    [Fact]
    public async Task UpdateAsync_WithADuplicateCodeInTheSameCompany_ReturnsTheCodeAlreadyInUseError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();

        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingAccount(code: "1101"));
        // Another account of the same company already owns the requested code.
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(Guid7TestValues.CompanyA, "2201", AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(
            AccountId,
            UpdateRequest(code: "2201"),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Left>();
        var error = ((Either<Error, AccountDto>.Left)result).Value;
        error.Message.Should().Be("The code is already in use.");
        mockAccounts.Verify(
            a => a.UpdateAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WithAnAccountOfAnotherCompany_ReturnsTheAccountNotFoundError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();

        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingAccount(code: "1101", companyId: Guid7TestValues.CompanyB));

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(
            AccountId,
            UpdateRequest(code: "1101"),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT — the tenant filter is the last line of defence: an account of another company is not reachable.
        result.Should().BeOfType<Either<Error, AccountDto>.Left>();
        var error = ((Either<Error, AccountDto>.Left)result).Value;
        error.Message.Should().Be("Account not found.");
        mockAccounts.Verify(
            a => a.UpdateAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─────── An account with children cannot be deleted ───────

    [Fact]
    public async Task DeleteAsync_WithChildAccounts_ReturnsTheDeleteGuardError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingAccount());
        mockAccounts
            .Setup(a => a.HasChildrenAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.DeleteAsync(AccountId, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Left>();
        var error = ((Either<Error, Unit>.Left)result).Value;
        error.Message.Should().Be("The account cannot be deleted because it has child accounts.");
        mockAccounts.Verify(
            a => a.DeleteAccountAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_WithoutChildAccounts_DeletesTheAccount()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingAccount());
        mockAccounts
            .Setup(a => a.HasChildrenAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.DeleteAsync(AccountId, Guid7TestValues.CompanyA);

        // ASSERT
        result.Should().BeOfType<Either<Error, Unit>.Right>();
        mockAccounts.Verify(a => a.DeleteAccountAsync(AccountId, It.IsAny<CancellationToken>()), Times.Once);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ─────── A failure of the database is not a business outcome ───────

    [Fact]
    public async Task CreateAsync_WhenTheRepositoryFails_SurfacesTheFailureInsteadOfReportingABusinessError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("connection reset by peer"));
        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        Func<Task> act = () => service.CreateAsync(
            CreateRequest(code: "1101"), Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT — a database failure must never reach the client as a 400 carrying the raw database text.
        await act.Should().ThrowAsync<InvalidOperationException>();
        mockAccounts.Verify(
            a => a.AddAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // ─────── An account cannot be its own parent ───────

    [Fact]
    public async Task UpdateAsync_WithTheAccountAsItsOwnParent_ReturnsTheSelfParentError()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        var account = ExistingAccount();
        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(
            AccountId,
            UpdateRequest(code: "1101", parentId: AccountId),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Left>();
        var error = ((Either<Error, AccountDto>.Left)result).Value;
        error.Message.Should().Be("The account cannot be its own parent.");
        mockAccounts.Verify(
            a => a.UpdateAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()), Times.Never);
        mockUnitOfWork.Verify(u => u.CommitAsync(It.IsAny<CancellationToken>()), Times.Never);
        account.ParentId.Should().BeNull("a rejected request changes nothing.");
    }

    // ─────── The DTOs own the mapping ───────

    [Fact]
    public async Task UpdateAsync_CopiesEveryChartFieldOfTheRequest()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        var account = ExistingAccount();

        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(account);
        mockAccounts
            .Setup(a => a.GetByIdAsync(ParentAccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Account
            {
                Id = ParentAccountId,
                CompanyId = Guid7TestValues.CompanyA,
                Code = "22",
                Name = "Grupo 22"
            });
        mockAccounts
            .Setup(a => a.ExistsCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        mockAccounts
            .Setup(a => a.UpdateAccountAsync(It.IsAny<Account>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.UpdateAsync(
            AccountId,
            UpdateRequest(code: "2201", name: "Cuentas por pagar", accountType: AccountType.Liability,
                parentId: ParentAccountId, isPostable: false, isActive: false, notes: "nota"),
            Guid7TestValues.CompanyA, Guid7TestValues.UserA);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto>.Right>();
        var dto = ((Either<Error, AccountDto>.Right)result).Value;
        dto.Id.Should().Be(AccountId);
        dto.Code.Should().Be("2201");
        dto.Name.Should().Be("Cuentas por pagar");
        dto.AccountType.Should().Be(AccountType.Liability);
        dto.ParentId.Should().Be(ParentAccountId);
        dto.IsPostable.Should().BeFalse();
        dto.IsActive.Should().BeFalse();
        dto.Notes.Should().Be("nota");

        // The identity and the audit trail belong to the stored row, never to the request.
        account.Id.Should().Be(AccountId);
        account.CompanyId.Should().Be(Guid7TestValues.CompanyA);
        account.UpdatedBy.Should().Be(Guid7TestValues.UserA);
        account.UpdatedAt.Should().NotBeNull();
    }

    [Fact]
    public void AccountDto_ImplementsMapFromAccount()
    {
        // ASSERT — the response DTO owns the entity projection.
        typeof(AccountDto).Should().Implement<IMapFrom<Account>>();
    }

    [Fact]
    public void CreateAccountRequest_ImplementsMapToAccount()
    {
        // ASSERT — the request DTO owns the entity projection.
        typeof(CreateAccountRequest).Should().Implement<IMapTo<Account>>();
    }

    [Fact]
    public void UpdateAccountRequest_ImplementsMapToAccount()
    {
        // ASSERT — the request DTO owns the entity projection.
        typeof(UpdateAccountRequest).Should().Implement<IMapTo<Account>>();
    }

    [Fact]
    public void AccountRequests_CarryNeitherIdNorCompanyId()
    {
        // ASSERT — the id comes from the route and the tenant from the JWT.
        foreach (var requestType in new[] { typeof(CreateAccountRequest), typeof(UpdateAccountRequest) })
        {
            requestType.GetProperty("Id", BindingFlags.Public | BindingFlags.Instance).Should().BeNull(
                "the id of an account comes from the route, never from the request body.");

            requestType.GetProperty("CompanyId", BindingFlags.Public | BindingFlags.Instance).Should().BeNull(
                "the tenant comes from the JWT-derived company, never from the request body.");
        }
    }

    [Fact]
    public void CreateAccountRequest_ProjectsTheAccountWithTheTrimmedCode()
    {
        // ACT
        var account = new CreateAccountRequest(
            "  1101  ", "Efectivo y equivalentes", AccountType.Asset,
            ParentAccountId, false, true, "nota").Project();

        // ASSERT
        account.Code.Should().Be("1101");
        account.Name.Should().Be("Efectivo y equivalentes");
        account.AccountType.Should().Be(AccountType.Asset);
        account.ParentId.Should().Be(ParentAccountId);
        account.IsPostable.Should().BeFalse();
        account.IsActive.Should().BeTrue();
        account.Notes.Should().Be("nota");
        account.CompanyId.Should().Be(Guid.Empty,
            "the tenant is set by the service, never by the request.");
    }

    [Fact]
    public async Task GetByIdAsync_ProjectsEveryFieldOfTheAccount()
    {
        // ARRANGE
        var (mockUnitOfWork, mockAccounts) = BuildUnitOfWork();
        mockAccounts
            .Setup(a => a.GetByIdAsync(AccountId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(ExistingAccount(code: "1101", name: "Efectivo y equivalentes",
                accountType: AccountType.Asset, parentId: ParentAccountId, isPostable: false, isActive: false));

        var service = new AccountService(mockUnitOfWork.Object);

        // ACT
        var result = await service.GetByIdAsync(AccountId);

        // ASSERT
        result.Should().BeOfType<Either<Error, AccountDto?>.Right>();
        var dto = ((Either<Error, AccountDto?>.Right)result).Value;
        dto.Should().NotBeNull();
        dto!.Id.Should().Be(AccountId);
        dto.Code.Should().Be("1101");
        dto.Name.Should().Be("Efectivo y equivalentes");
        dto.AccountType.Should().Be(AccountType.Asset);
        dto.ParentId.Should().Be(ParentAccountId);
        dto.IsPostable.Should().BeFalse();
        dto.IsActive.Should().BeFalse();
        dto.Notes.Should().BeNull();
    }

    // ─────── The tenant never comes from the body ───────

    [Fact]
    public void AccountDto_HasNoCompanyIdProperty()
    {
        // ASSERT — the tenant comes from the JWT, never from the request body.
        var property = typeof(AccountDto)
            .GetProperty("CompanyId", BindingFlags.Public | BindingFlags.Instance);

        property.Should().BeNull(
            "the request DTO of an account MUST NOT expose CompanyId. " +
            "The tenant is decided exclusively by the JWT-derived companyId " +
            "the controller passes to the application service.");
    }
}

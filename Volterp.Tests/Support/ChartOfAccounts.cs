using Moq;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Infrastructure.Data;

namespace Volterp.Tests.Support;

// The chart of accounts of a company, for the tests: the three accounts a
// sale posting resolves by code, and the default chart the company starts with.
public static class ChartOfAccounts
{
    public const string ReceivableCode = "1102";
    public const string SalesCode = "4011";
    public const string TaxPayableCode = "2102";

    private static readonly string[] PostingCodes = [ReceivableCode, SalesCode, TaxPayableCode];

    // The mocked chart: the accounts a sale posting resolves by code. Any other
    // code stays unanswered, which is the fail-closed the service expects of
    // a company whose chart lacks an account.
    public static Mock<IAccountRepository> MockRepository(Mock<IUnitOfWork> unitOfWork)
    {
        var accounts = new Mock<IAccountRepository>();
        accounts
            .Setup(a => a.GetByCodeAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid companyId, string code, CancellationToken _) => AccountOf(companyId, code));

        unitOfWork.Setup(u => u.Accounts).Returns(accounts.Object);
        return accounts;
    }

    // The seeded chart: the default chart of the company, the way the service
    // writes it when the company is created.
    public static void Seed(VolterpDbContext context, Guid companyId)
    {
        foreach (var account in DefaultChart.CreateFor(companyId, null))
            context.Accounts.Add(account);
    }

    private static Account? AccountOf(Guid companyId, string code)
    {
        if (!PostingCodes.Contains(code))
            return null;

        var entry = DefaultChart.Entries.FirstOrDefault(e => e.Code == code);
        if (entry is null)
            return null;

        return new Account
        {
            Id = Guid.CreateVersion7(),
            CompanyId = companyId,
            Code = entry.Code,
            Name = entry.Name,
            AccountType = entry.AccountType,
            IsPostable = true,
            IsActive = true
        };
    }
}

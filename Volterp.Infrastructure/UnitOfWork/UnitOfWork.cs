using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Infrastructure.Data;
using Volterp.Infrastructure.Repositories;
using Volterp.Infrastructure.Services;

namespace Volterp.Infrastructure.UnitOfWork;

public class UnitOfWork(VolterpDbContext context) : IUnitOfWork
{
    private readonly Lazy<IUserRepository> _users = new(() => new UserRepository(context));
    private readonly Lazy<ICompanyRepository> _companies = new(() => new CompanyRepository(context));
    private readonly Lazy<IAccountRepository> _accounts = new(() => new AccountRepository(context));
    private readonly Lazy<IJournalEntryRepository> _journalEntries = new(() => new JournalEntryRepository(context));
    private readonly Lazy<IProductRepository> _products = new(() => new ProductRepository(context));
    private readonly Lazy<ICategoryRepository> _categories = new(() => new CategoryRepository(context));
    private readonly Lazy<ISaleRepository> _sales = new(() => new SaleRepository(context));
    private readonly Lazy<ISupplierRepository> _suppliers = new(() => new SupplierRepository(context));
    private readonly Lazy<IPurchaseRepository> _purchases = new(() => new PurchaseRepository(context));
    private readonly Lazy<IEmployeeRepository> _employees = new(() => new EmployeeRepository(context));
    private readonly Lazy<IAccountingTransactionRepository> _accountingTransactions = new(() => new AccountingTransactionRepository(context));
    private readonly Lazy<IClientRepository> _clients = new(() => new ClientRepository(context));
    private readonly Lazy<IDashboardRepository> _dashboard = new(() => new DashboardRepository(context));
    private readonly Lazy<IElectronicInvoiceSequenceRepository> _electronicInvoiceSequences = new(() => new ElectronicInvoiceSequenceRepository(context));
    private readonly Lazy<ICompanyCertificateRepository> _companyCertificates = new(() => new CompanyCertificateRepository(context));
    private readonly Lazy<ICodeGenerator> _codes = new(() => new CodeGenerator(new CodeSequenceService(context)));
    private readonly Lazy<IAccountingReportRepository> _reports = new(() => new AccountingReportRepository(context));

    public IUserRepository Users => _users.Value;
    public ICompanyRepository Companies => _companies.Value;
    public IAccountRepository Accounts => _accounts.Value;
    public IJournalEntryRepository JournalEntries => _journalEntries.Value;
    public IProductRepository Products => _products.Value;
    public ICategoryRepository Categories => _categories.Value;
    public ISaleRepository Sales => _sales.Value;
    public ISupplierRepository Suppliers => _suppliers.Value;
    public IPurchaseRepository Purchases => _purchases.Value;
    public IEmployeeRepository Employees => _employees.Value;
    public IAccountingTransactionRepository AccountingTransactions => _accountingTransactions.Value;
    public IClientRepository Clients => _clients.Value;
    public IDashboardRepository Dashboard => _dashboard.Value;
    public IAccountingReportRepository Reports => _reports.Value;
    public IElectronicInvoiceSequenceRepository ElectronicInvoiceSequences => _electronicInvoiceSequences.Value;
    public ICompanyCertificateRepository CompanyCertificates => _companyCertificates.Value;
    public ICodeGenerator Codes => _codes.Value;

    public async Task AddDefaultChartAsync(Guid companyId, Guid? createdBy, CancellationToken ct = default)
    {
        foreach (var account in DefaultChart.CreateFor(companyId, createdBy))
            await Accounts.AddAccountAsync(account, ct);
    }

    public Task<bool> HasJournalLinesAsync(Guid companyId, Guid accountId, CancellationToken ct = default)
        => JournalEntries.HasAccountLinesAsync(companyId, accountId, ct);

    public async Task<int> CommitAsync(CancellationToken ct = default)
    {
        var affected = await context.SaveChangesAsync(ct);

        // A flow that allocated a business code opened a transaction before the
        // insert; committing it here makes the code and its row land together.
        var transaction = context.Database.CurrentTransaction;
        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
            await transaction.DisposeAsync();
        }

        return affected;
    }

    public void Dispose() => context.Dispose();
}
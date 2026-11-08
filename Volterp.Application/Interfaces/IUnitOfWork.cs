namespace Volterp.Application.Interfaces;

public interface IUnitOfWork
{
    IUserRepository Users { get; }
    ICompanyRepository Companies { get; }
    IAccountRepository Accounts { get; }
    IJournalEntryRepository JournalEntries { get; }
    IProductRepository Products { get; }
    ICategoryRepository Categories { get; }
    ISaleRepository Sales { get; }
    ISupplierRepository Suppliers { get; }
    IPurchaseRepository Purchases { get; }
    IEmployeeRepository Employees { get; }
    IAccountingTransactionRepository AccountingTransactions { get; }
    IClientRepository Clients { get; }
    IElectronicInvoiceSequenceRepository ElectronicInvoiceSequences { get; }
    ICompanyCertificateRepository CompanyCertificates { get; }
    ICodeSequenceRepository CodeSequences { get; }
    IDashboardRepository Dashboard { get; }
    IAccountingReportRepository Reports { get; }
    

    /// <summary>The chart is staged with the company so the tenant and its chart land in the same commit.</summary>
    Task AddDefaultChartAsync(Guid companyId, Guid? createdBy, CancellationToken ct = default);

    /// <summary>An account the journal already posted to cannot be deleted.</summary>
    Task<bool> HasJournalLinesAsync(Guid companyId, Guid accountId, CancellationToken ct = default);

    Task<int> CommitAsync(CancellationToken ct = default);
    void Dispose();
}
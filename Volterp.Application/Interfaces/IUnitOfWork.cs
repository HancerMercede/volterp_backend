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
    ICompanyIssuerRepository CompanyIssuers { get; }
    IElectronicInvoiceRepository ElectronicInvoices { get; }
    IReceivedElectronicInvoiceRepository ReceivedElectronicInvoices { get; }
    INormalFiscalDocumentRepository NormalFiscalDocuments { get; }
    INormalFiscalSequenceRepository NormalFiscalSequences { get; }
    ICodeSequenceRepository CodeSequences { get; }
    IDashboardRepository Dashboard { get; }
    IApiCredentialRepository ApiCredentials { get; }
    IAccountingReportRepository Reports { get; }
    IAccountingPeriodRepository AccountingPeriods { get; }
    ICostCenterRepository CostCenters { get; }
    IDgiiReportRepository DgiiReports { get; }
    

    /// <summary>The chart is staged with the company so the tenant and its chart land in the same commit.</summary>
    Task AddDefaultChartAsync(Guid companyId, Guid? createdBy, CancellationToken ct = default);

    /// <summary>A date that falls inside a closed period takes no new entries.</summary>
    Task<bool> IsDateInClosedPeriodAsync(Guid companyId, DateOnly date, CancellationToken ct = default);

    /// <summary>An account the journal already posted to cannot be deleted.</summary>
    Task<bool> HasJournalLinesAsync(Guid companyId, Guid accountId, CancellationToken ct = default);
    Task<int> CommitAsync(CancellationToken ct = default);

    // The transaction that makes a fiscal number and the document that
    // carries it land together.
    Task BeginTransactionAsync(CancellationToken ct = default);
    Task RollbackTransactionAsync(CancellationToken ct = default);
    void Dispose();
}
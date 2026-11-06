namespace Volterp.Application.Interfaces;

public interface IUnitOfWork
{
    IUserRepository Users { get; }
    ICompanyRepository Companies { get; }
    IAccountRepository Accounts { get; }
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
    ICodeGenerator Codes { get; }
    IDashboardRepository Dashboard { get; }

    /// <summary>The chart is staged with the company so the tenant and its chart land in the same commit.</summary>
    Task AddDefaultChartAsync(Guid companyId, Guid? createdBy, CancellationToken ct = default);

    Task<int> CommitAsync(CancellationToken ct = default);
    void Dispose();
}
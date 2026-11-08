namespace Volterp.Application.Interfaces;

public interface IServiceManager
{
    IProductService Products { get; }
    IAccountService Accounts { get; }
    IJournalEntryService JournalEntries { get; }
    ICategoryService Categories { get; }
    IUserService Users { get; }
    ICompanyService Companies { get; }
    ISaleService Sales { get; }
    ISupplierService Suppliers { get; }
    IPurchaseService Purchases { get; }
    IEmployeeService Employees { get; }
    IAccountingTransactionService AccountingTransactions { get; }
    IClientService Clients { get; }
    ICompanyCertificateService CompanyCertificates { get; }
    IDashboardService Dashboard { get; }
    IAccountingReportService AccountingReports { get; }
}
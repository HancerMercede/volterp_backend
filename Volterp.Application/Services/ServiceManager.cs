using Volterp.Application.Interfaces;

namespace Volterp.Application.Services;

public class ServiceManager(IUnitOfWork unitOfWork, 
    IPasswordHasher passwordHasher, 
    ICurrentUserService currentUserService, 
    ICredentialProtector credentialProtector, 
    ICodeGeneratorService codes, 
    IJournalEntryStagerService stager) : IServiceManager
{
    private IProductService? _products;
    public IProductService Products => _products ??= new ProductService(unitOfWork, codes);

    private IAccountService? _accounts;
    public IAccountService Accounts => _accounts ??= new AccountService(unitOfWork);

    private IJournalEntryService? _journalEntries;
    public IJournalEntryService JournalEntries => _journalEntries ??= new JournalEntryService(unitOfWork, stager, codes);

    private ICategoryService? _categories;
    public ICategoryService Categories => _categories ??= new CategoryService(unitOfWork, codes);

    private IUserService? _users;
    public IUserService Users => _users ??= new UserService(unitOfWork, passwordHasher, currentUserService, codes);

    private ICompanyService? _companies;
    public ICompanyService Companies => _companies  ??= new CompanyService(unitOfWork);

    private ISaleService? _sales;
    public ISaleService Sales => _sales ??= new SaleService(unitOfWork, stager, codes);

    private ISupplierService? _suppliers;
    public ISupplierService Suppliers => _suppliers ??= new SupplierService(unitOfWork, codes);

    private IPurchaseService? _purchases;
    public IPurchaseService Purchases => _purchases ??= new PurchaseService(unitOfWork, codes);

    private IEmployeeService? _employees;
    public IEmployeeService Employees => _employees ??= new EmployeeService(unitOfWork, codes);

    private IAccountingTransactionService? _accountingTransactions;
    public IAccountingTransactionService AccountingTransactions => _accountingTransactions ??= new AccountingTransactionService(unitOfWork, codes);

    private IClientService? _clients;
    public IClientService Clients => _clients ??= new ClientService(unitOfWork, codes);

    private ICompanyCertificateService? _companyCertificates;
    public ICompanyCertificateService CompanyCertificates => _companyCertificates ??= new CompanyCertificateService(unitOfWork, credentialProtector);

    private IDashboardService? _dashboard;
    public IDashboardService Dashboard => _dashboard ??= new DashboardService(unitOfWork);

    private IAccountingReportService? _accountingReports;
    public IAccountingReportService AccountingReports => _accountingReports ??= new AccountingReportService(unitOfWork);
}
using Volterp.Application.Interfaces;

namespace Volterp.Application.Services;

public class ServiceManager(IUnitOfWork unitOfWork, 
    IPasswordHasher passwordHasher, 
    ICurrentUserService currentUserService, 
    ICredentialProtector credentialProtector, 
    ICodeGeneratorService codes, 
    IJournalEntryStagerService stager,
    IElectronicInvoiceService electronicInvoices) : IServiceManager
{
    private IProductService? _products;
    public IProductService Products => _products ??= new ProductService(unitOfWork, codes);

    private IAccountService? _accounts;
    public IAccountService Accounts => _accounts ??= new AccountService(unitOfWork);

    private IJournalEntryService? _journalEntries;
    public IJournalEntryService JournalEntries => _journalEntries ??= new JournalEntryService(unitOfWork, stager);

    private ICategoryService? _categories;
    public ICategoryService Categories => _categories ??= new CategoryService(unitOfWork, codes);

    private IUserService? _users;
    public IUserService Users => _users ??= new UserService(unitOfWork, passwordHasher, currentUserService, codes);

    private ICompanyService? _companies;
    public ICompanyService Companies => _companies  ??= new CompanyService(unitOfWork);

    private ISaleService? _sales;
    public ISaleService Sales => _sales ??= new SaleService(unitOfWork, electronicInvoices, NormalFiscalDocuments, stager, codes);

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
    
    private ICompanyIssuerService? _companyIssuers;
    public ICompanyIssuerService CompanyIssuers => _companyIssuers ??= new CompanyIssuerService(unitOfWork);

    private IElectronicInvoiceSequenceService? _electronicInvoiceSequences;
    public IElectronicInvoiceSequenceService ElectronicInvoiceSequences => _electronicInvoiceSequences ??= new ElectronicInvoiceSequenceService(unitOfWork);

    public IElectronicInvoiceService ElectronicInvoices => electronicInvoices;

    private IDashboardService? _dashboard;
    public IDashboardService Dashboard => _dashboard ??= new DashboardService(unitOfWork);
    private IApiCredentialService? _apiCredentials;
    public IApiCredentialService ApiCredentials => _apiCredentials ??= new ApiCredentialService(unitOfWork);

    private INormalFiscalDocumentService? _normalFiscalDocuments;
    public INormalFiscalDocumentService NormalFiscalDocuments => _normalFiscalDocuments ??= new NormalFiscalDocumentService(unitOfWork);

    private IElectronicInvoicePrintService? _electronicInvoicePrints;
    public IElectronicInvoicePrintService ElectronicInvoicePrints => _electronicInvoicePrints ??= new ElectronicInvoicePrintService(unitOfWork);

    private IElectronicInvoiceReceptionService? _electronicInvoiceReceptions;
    public IElectronicInvoiceReceptionService ElectronicInvoiceReceptions => _electronicInvoiceReceptions ??= new ElectronicInvoiceReceptionService(unitOfWork);

    private INormalFiscalSequenceService? _normalFiscalSequences;
    public INormalFiscalSequenceService NormalFiscalSequences => _normalFiscalSequences ??= new NormalFiscalSequenceService(unitOfWork);

    private ICompanyEmissionModeService? _companyEmissionModes;
    public ICompanyEmissionModeService CompanyEmissionModes => _companyEmissionModes ??= new CompanyEmissionModeService(unitOfWork);

    private IAccountingReportService? _accountingReports;
    public IAccountingReportService AccountingReports => _accountingReports ??= new AccountingReportService(unitOfWork);

    private IAccountingPeriodService? _accountingPeriods;
    public IAccountingPeriodService AccountingPeriods => _accountingPeriods ??= new AccountingPeriodService(unitOfWork, stager);

    private ICostCenterService? _costCenters;
    public ICostCenterService CostCenters => _costCenters ??= new CostCenterService(unitOfWork);

    private IDgiiReportService? _dgiiReports;
    public IDgiiReportService DgiiReports => _dgiiReports ??= new DgiiReportService(unitOfWork);
}
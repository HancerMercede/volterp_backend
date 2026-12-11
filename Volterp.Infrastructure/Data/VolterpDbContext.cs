using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Volterp.Application.Abstractions;
using Volterp.Domain.Abstractions;
using Volterp.Domain.Entities;

namespace Volterp.Infrastructure.Data;

public class VolterpDbContext(
    DbContextOptions<VolterpDbContext> options,
    ITenantContext? tenantContext = null) : DbContext(options)
{
    private readonly ITenantContext _tenantContext = tenantContext ?? new NullTenantContext();

    public DbSet<User> Users => Set<User>();
    public DbSet<UserRoleAssignment> UserRoles => Set<UserRoleAssignment>();
    public DbSet<Company> Companies => Set<Company>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalLine> JournalLines => Set<JournalLine>();
    public DbSet<AccountingPeriod> AccountingPeriods => Set<AccountingPeriod>();
    public DbSet<CostCenter> CostCenters => Set<CostCenter>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AccountingTransaction> AccountingTransactions => Set<AccountingTransaction>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<ElectronicInvoiceSequence> ElectronicInvoiceSequences => Set<ElectronicInvoiceSequence>();
    public DbSet<CodeSequence> CodeSequences => Set<CodeSequence>();
    public DbSet<CompanyCertificate> CompanyCertificates => Set<CompanyCertificate>();
    public DbSet<CompanyIssuer> CompanyIssuers => Set<CompanyIssuer>();
    public DbSet<ElectronicInvoice> ElectronicInvoices => Set<ElectronicInvoice>();
    public DbSet<ReceivedElectronicInvoice> ReceivedElectronicInvoices => Set<ReceivedElectronicInvoice>();
    public DbSet<NormalFiscalDocument> NormalFiscalDocuments => Set<NormalFiscalDocument>();
    public DbSet<NormalFiscalSequence> NormalFiscalSequences => Set<NormalFiscalSequence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VolterpDbContext).Assembly);
        ApplyUtcDateTimeConverters(modelBuilder);
        ApplyTenantFilters(modelBuilder);
    }

    // Npgsql 8 only writes a DateTime with Kind=Utc into a 'timestamp with
    // time zone' column. A date that arrives from the JSON of a request
    // without a time zone has Kind=Unspecified, and Npgsql refuses it:
    // "Cannot write DateTime with Kind=Unspecified to PostgreSQL type
    // 'timestamp with time zone', only UTC is supported."
    //
    // The convention of the project re-tags the date at the boundary, where
    // it enters the domain (DateTimeExtensions.AsUtc). This converter is the
    // last line of defence: whatever reaches the database through a path
    // nobody thought about is stored as UTC instead of crashing the request.
    //
    // The days are left alone: a DateOnly goes to a 'date' column and it has
    // no kind to re-tag.
    private static void ApplyUtcDateTimeConverters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(DateTime))
                    property.SetValueConverter(UtcDateTimeConverter);
                else if (property.ClrType == typeof(DateTime?))
                    property.SetValueConverter(NullableUtcDateTimeConverter);
            }
        }
    }

    // The date is re-tagged, the clock does not move: the same convention
    // the boundary uses (AsUtc), so a date that is already UTC keeps its
    // value and a date without a time zone is taken as UTC.
    private static readonly ValueConverter<DateTime, DateTime> UtcDateTimeConverter = new(
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc),
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static readonly ValueConverter<DateTime?, DateTime?> NullableUtcDateTimeConverter = new(
        value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null,
        value => value.HasValue ? DateTime.SpecifyKind(value.Value, DateTimeKind.Utc) : null);

    private void ApplyTenantFilters(ModelBuilder modelBuilder)
    {
        var entityTypes = modelBuilder.Model.GetEntityTypes().ToList();

        TenantScopeGuard.EnsureDeclared(entityTypes);

        foreach (var entityType in entityTypes)
        {
            var clrType = entityType.ClrType;

            if (clrType == typeof(SaleItem))
            {
                modelBuilder.Entity<SaleItem>()
                    .HasQueryFilter(e => _tenantContext.IsUnrestricted || e.Sale.CompanyId == _tenantContext.CompanyId);
            }
            else if (clrType == typeof(PurchaseItem))
            {
                modelBuilder.Entity<PurchaseItem>()
                    .HasQueryFilter(e => _tenantContext.IsUnrestricted || e.Purchase.CompanyId == _tenantContext.CompanyId);
            }
            else if (clrType == typeof(Company))
            {
                continue;
            }
            else if (typeof(ITenantScoped).IsAssignableFrom(clrType))
            {
                ApplyDirectFilter(modelBuilder, clrType);
            }
        }
    }

    private void ApplyDirectFilter(ModelBuilder modelBuilder, Type clrType)
    {
        var method = typeof(VolterpDbContext)
            .GetMethod(nameof(ApplyDirectFilterGeneric), BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(clrType);
        method.Invoke(this, [modelBuilder]);
    }

    private void ApplyDirectFilterGeneric<TEntity>(ModelBuilder modelBuilder) where TEntity : class, ITenantScoped
    {
        modelBuilder.Entity<TEntity>()
            .HasQueryFilter(e => _tenantContext.IsUnrestricted || e.CompanyId == _tenantContext.CompanyId);
    }
}
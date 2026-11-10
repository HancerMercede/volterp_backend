using EitherWay;
using Volterp.Application.DTOs.JournalEntryDtos;
using Volterp.Application.DTOs.SaleDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Domain.Exceptions;
using Volterp.ElectronicInvoicing;

namespace Volterp.Application.Services;

public class SaleService(IUnitOfWork unitOfWork, IJournalEntryStagerService stager, ICodeGeneratorService codes) : ISaleService
{
    private const string CodeAlreadyInUseMessage = "The code is already in use.";
    private const string ReceivableAccountCode = "1102";
    private const string SalesAccountCode = "4011";
    private const string TaxPayableAccountCode = "2102";

    private sealed record ChartAccounts(Account? Receivable, Account? Sales, Account? TaxPayable);

    public async Task<PagedResult<SaleDto>> GetAllSalesAsync(int pageNumber, int pageSize, CancellationToken ct = default)
    {
        var sales = await unitOfWork.Sales.GetAllSalesAsync(pageNumber, pageSize, ct);
        return sales.MapTo<Sale, SaleDto>();
    }

    public async Task<PagedResult<SaleDto>> GetSalesByStatusAsync(SaleStatus status, int pageNumber, int pageSize, CancellationToken ct = default)
    {
        var sales = await unitOfWork.Sales.GetSalesByStatusAsync(status, pageNumber, pageSize, ct);
        return sales.MapTo<Sale, SaleDto>();
    }

    public async Task<Either<Error, SaleDto?>> GetSaleByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async saleId => await unitOfWork.Sales.GetSaleByIdAsync(saleId, ct),
                ex => new Error(ex.Message))
            .Map(sale => sale?.MapTo<Sale, SaleDto>())
            .Run();
    }

    public async Task<Either<Error, SaleDto>> CreateSaleAsync(CreateSaleRequest request, Guid companyId, Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, CreateSaleRequest>
            .FromRight(request)
            .Ensure(r => r.Items.Count > 0, new Error("Sale must have at least one item."))
            .Ensure(r => r.Status != SaleStatus.Cancelled, new Error(Constants.SaleCannotBeCancelledMessage))
            .FlatMap(async req => await BuildSaleAsync(req, companyId, userId, ct), ex => new Error(ex.Message))
            .FlatMap(async sale => await CompleteWhenRequestedAsync(sale, request.Status, companyId, userId, ct))
            .FlatMap(async sale => { await unitOfWork.CommitAsync(ct); return sale; }, ex => new Error(ex.Message))
            .Map(sale => sale.MapTo<Sale, SaleDto>())
            .Run();
    }

    public async Task<Either<Error, SaleDto>> UpdateSaleAsync(Guid id, Guid companyId, UpdateSaleRequest request, Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async saleId => await unitOfWork.Sales.GetSaleByIdAsync(saleId, ct),
                ex => new Error(ex.Message))
            .Ensure(sale => sale is not null, new Error("Sale not found."))
            .Ensure(sale => sale!.Status != SaleStatus.Completed,
                new Error(Constants.SaleCompletedCannotBeEditedMessage))
            .Ensure(sale => sale!.Status != SaleStatus.Cancelled,
                new Error(Constants.SaleCancelledCannotBeChangedMessage))
            .Ensure(_ => request.Status != SaleStatus.Cancelled, new Error(Constants.SaleCannotBeCancelledMessage))
            .FlatMap(async sale => await ApplyUpdateAsync(sale!, request, companyId, userId, ct),
                ex => new Error(ex.Message))
            .FlatMap(async sale => await CompleteWhenRequestedAsync(sale, request.Status, companyId, userId, ct))
            .FlatMap(async sale =>
            {
                await unitOfWork.CommitAsync(ct); 
                return sale;
            }, ex => new Error(ex.Message))
            .Map(sale => sale.MapTo<Sale, SaleDto>())
            .Run();
    }

    public async Task<Either<Error, SaleDto>> CompleteSaleAsync(Guid id, Guid companyId, Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async saleId => await unitOfWork.Sales.GetSaleByIdAsync(saleId, ct),
                ex => new Error(ex.Message))
            .Ensure(sale => sale is not null, new Error("Sale not found."))
            .FlatMap(async sale => await CompleteAsync(sale!, companyId, userId, ct))
            .FlatMap(async sale =>
            {
                // The sale arrives tracked: marking the root is what persists it.
                await unitOfWork.Sales.UpdateSaleAsync(sale, ct);
                await unitOfWork.CommitAsync(ct);
                return sale;
            }, ex => new Error(ex.Message))
            .Map(sale => sale.MapTo<Sale, SaleDto>())
            .Run();
    }

    public async Task<Either<Error, SaleDto>> VoidSaleAsync(Guid id, Guid companyId, VoidSaleRequest request,
        Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async saleId => await unitOfWork.Sales.GetSaleByIdAsync(saleId, ct),
                ex => new Error(ex.Message))
            .Ensure(sale => sale is not null, new Error("Sale not found."))
            .Ensure(sale => sale!.Status != SaleStatus.Voided, new Error(Constants.SaleAlreadyVoidedMessage))
            .Ensure(sale => sale!.Status == SaleStatus.Completed,
                new Error(Constants.SaleVoidRequiresCompletedMessage))
            .Ensure(_ => !string.IsNullOrWhiteSpace(request.Reason),
                new Error(Constants.SaleVoidReasonRequiredMessage))
            .FlatMap(sale => VoidAsync(sale!, request, companyId, userId, ct))
            .FlatMap(async sale =>
            {
                await unitOfWork.CommitAsync(ct);
                return sale;
            }, ex => new Error(ex.Message))
            .Map(sale => sale.MapTo<Sale, SaleDto>())
            .Run();
    }

    public async Task<Either<Error, Unit>> DeleteSaleAsync(Guid id, Guid companyId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async saleId => await unitOfWork.Sales.GetSaleByIdAsync(saleId, ct),
                ex => new Error(ex.Message))
            .Ensure(sale => sale is not null, new Error("Sale not found."))
            .Ensure(sale => sale!.Status != SaleStatus.Completed,
                new Error(Constants.SaleCompletedCannotBeDeletedMessage))
            .Ensure(sale => sale!.Status != SaleStatus.Cancelled,
                new Error(Constants.SaleCancelledCannotBeChangedMessage))
            .FlatMap(async sale =>
            {
                await unitOfWork.Sales.DeleteSaleAsync(sale!.Id, ct);
                await unitOfWork.CommitAsync(ct);
                return new Unit();
            }, ex => new Error(ex.Message))
            .Run();
    }

    private async Task<Sale> BuildSaleAsync(CreateSaleRequest request, Guid companyId, Guid? userId,
        CancellationToken ct)
    {
        var sale = request.Project();
        sale.CompanyId = companyId;
        if (userId.HasValue) sale.SetCreatedBy(userId.Value);

        // The client asks for a status; the service owns it.
        sale.Status = SaleStatus.Pending;

        // The code is resolved before the sale is written: a rejected code
        // must not leave a sale behind.
        sale.Code = await ResolveCodeForCreateAsync(request.Code, companyId, ct);

        var products = await LoadProductsAsync(sale.Items.Select(item => item.ProductId), ct);
        ApplyTaxCodes(sale.Items, products);

        await ResolveReceptorTaxIdAsync(sale, ct);
        sale.CalculateTotals();

        await unitOfWork.Sales.AddSaleAsync(sale, ct);

        return sale;
    }

    private async Task<Sale> ApplyUpdateAsync(Sale sale, UpdateSaleRequest request, Guid companyId, Guid? userId,
        CancellationToken ct)
    {
        // The code is resolved before the sale is written: a rejected code
        // must not leave the sale changed.
        var code = await ResolveCodeForUpdateAsync(request.Code, sale.Code, companyId, sale.Id, ct);

        var products = await LoadProductsAsync(request.Items.Select(item => item.ProductId), ct);
        var newItems = request.Items.Map(item => item.Project());
        ApplyTaxCodes(newItems, products);

        sale.Apply(s =>
        {
            s.ClienteId = request.ClienteId;
            s.ClienteName = request.ClienteName;
            s.DocumentType = request.DocumentType;
            s.Notes = request.Notes;
            s.Code = code;
            s.UpdatedAt = DateTime.UtcNow;
            if (userId.HasValue) s.SetUpdatedBy(userId.Value);
            s.Items = newItems;
        });

        await ResolveReceptorTaxIdAsync(sale, ct);
        sale.CalculateTotals();

        await unitOfWork.Sales.UpdateSaleAsync(sale, ct);

        return sale;
    }

    private async Task<Either<Error, Sale>> CompleteWhenRequestedAsync(Sale sale, SaleStatus requestedStatus,
        Guid companyId, Guid? userId, CancellationToken ct)
    {
        if (requestedStatus != SaleStatus.Completed)
            return await EitherAsync<Error, Sale>.FromRight(sale).Run();

        return await CompleteAsync(sale, companyId, userId, ct);
    }

    /// <summary>The completion is one event: the stock moves, the status flips and the entry posts.</summary>
    private async Task<Either<Error, Sale>> CompleteAsync(Sale sale, Guid companyId, Guid? userId,
        CancellationToken ct)
    {
        var ids = sale.Items.Select(item => item.ProductId);
        var products = await LoadProductsAsync(ids, ct);

        return await EitherAsync<Error, Sale>
            .FromRight(sale)
            .Ensure(s => s.Status == SaleStatus.Pending, s => NotPendingError(s.Status))
            .Ensure(s => StockIsAvailable(s, products), s => InsufficientStockError(s, products))
            // The entry is staged before the stock moves: an entry that cannot be posted leaves the sale pending.
            .FlatMap(async s => await PostEntryAsync(s, companyId, userId, ct))
            .FlatMap(async s =>
            {
                DeductStock(s, products);
                s.Complete();
                s.UpdatedAt = DateTime.UtcNow;
                if (userId.HasValue) 
                    s.SetUpdatedBy(userId.Value);
                return s;
            }, ex => new Error(ex.Message))
            .Run();
    }

    /// <summary>Posts the entry of the sale and answers with the sale, so the flow keeps carrying its document.</summary>
    private async Task<Either<Error, Sale>> PostEntryAsync(Sale sale, Guid companyId, Guid? userId,
        CancellationToken ct)
    {
        return await EitherAsync<Error, Sale>
            .FromRight(sale)
            .FlatMap(async s => await ResolveAccountsAsync(s, companyId, ct))
            .Map(accounts => BuildEntryRequest(sale, accounts))
            .FlatMap(async request => await stager.StageAsync(request, companyId, userId, ct))
            .Map(_ => sale)
            .Run();
    }

    /// <summary>
    /// The void is one event: the entry is reversed, the items return to the inventory
    /// and the sale is annulled. Nothing is committed here: the caller closes it.
    /// </summary>
    private async Task<Either<Error, Sale>> VoidAsync(Sale sale, VoidSaleRequest request, Guid companyId,
        Guid? userId, CancellationToken ct)
    {
        var products = await LoadProductsAsync(sale.Items.Select(item => item.ProductId), ct);
        var entry = await unitOfWork.JournalEntries.GetBySourceAsync(companyId, JournalSource.Sale, sale.Id, ct);

        return await EitherAsync<Error, Sale>
            .FromRight(sale)
            // A void that returns some items and not others leaves the inventory wrong.
            .Ensure(s => EveryProductExists(s, products), new Error(Constants.SaleVoidMissingProductMessage))
            .Ensure(_ => entry is not null && entry.Status == JournalEntryStatus.Posted,
                new Error(Constants.SaleVoidEntryNotPostedMessage))
            // The reversal is staged before the stock moves: an entry that cannot be
            // reversed leaves the sale completed and the stock alone.
            .FlatMap(s => stager.StageReversalAsync(entry!, companyId, userId, ct))
            .Map(_ => sale)
            .FlatMap(async s =>
            {
                s.Void(request.Reason);
                s.VoidedBy = userId;
                RestoreStock(s, products);
                s.UpdatedAt = DateTime.UtcNow;
                if (userId.HasValue) s.SetUpdatedBy(userId.Value);
                await unitOfWork.Sales.UpdateSaleAsync(s, ct);
                return s;
            }, ex => new Error(ex.Message))
            .Run();
    }

    private async Task<Either<Error, ChartAccounts>> ResolveAccountsAsync(Sale sale, Guid companyId,
        CancellationToken ct)
    {
        return await EitherAsync<Error, ChartAccounts>
            .FromRight(new ChartAccounts(null, null, null))
            .FlatMap(async accounts => (await ResolveAccountAsync(companyId, ReceivableAccountCode, ct))
                .Map(receivable => accounts with { Receivable = receivable }))
            .FlatMap(async accounts => (await ResolveAccountAsync(companyId, SalesAccountCode, ct))
                .Map(sales => accounts with { Sales = sales }))
            .FlatMap(async accounts => await ResolveTaxAccountAsync(accounts, sale, companyId, ct))
            .Run();
    }

    private async Task<Either<Error, Account>> ResolveAccountAsync(Guid companyId, string code, CancellationToken ct)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(companyId)
            .FlatMap(async id => await unitOfWork.Accounts.GetByCodeAsync(id, code, ct),
                ex => new Error(ex.Message))
            .Ensure(account => account is not null,
                account => new Error(string.Format(Constants.SalePostingAccountNotFoundMessage, code)))
            .Map(account => account!)
            .Run();
    }

    // The tax account is only resolved when the sale carries a tax.
    private async Task<Either<Error, ChartAccounts>> ResolveTaxAccountAsync(ChartAccounts accounts, Sale sale,
        Guid companyId, CancellationToken ct)
    {
        if (sale.Itbis <= 0m)
            return await EitherAsync<Error, ChartAccounts>.FromRight(accounts).Run();

        var tax = await ResolveAccountAsync(companyId, TaxPayableAccountCode, ct);
        return tax.Map(account => accounts with { TaxPayable = account });
    }

    private static CreateJournalEntryRequest BuildEntryRequest(Sale sale, ChartAccounts accounts)
    {
        var lines = new List<CreateJournalLineRequest>
        {
            new(accounts.Receivable!.Id, Debit: sale.Total),
            new(accounts.Sales!.Id, Credit: sale.Subtotal)
        };

        if (accounts.TaxPayable is not null)
            lines.Add(new CreateJournalLineRequest(accounts.TaxPayable.Id, Credit: sale.Itbis));

        return new CreateJournalEntryRequest(
            $"Sale {sale.Code}",
            lines,
            sale.BusinessDate,
            JournalEntryStatus.Posted,
            JournalSource.Sale,
            sale.Id,
            sale.Code);
    }

    private async Task<Dictionary<Guid, Product>> LoadProductsAsync(IEnumerable<Guid> productIds, CancellationToken ct)
    {
        var ids = productIds.ToHashSet();
        if (ids.Count == 0)
            return new Dictionary<Guid, Product>();

        var products = await unitOfWork.Products.GetProductsByIdsAsync(ids, ct);
        return products.ToDictionary(product => product.Id);
    }

    private static void ApplyTaxCodes(IEnumerable<SaleItem> items, Dictionary<Guid, Product> products)
    {
        foreach (var item in items)
        {
            // The tax code comes from the product. Without it the line
            // cannot be taxed, so it is declared not taxable instead of
            // inventing a rate.
            item.TaxCode = products.TryGetValue(item.ProductId, out var product)
                ? product.TaxCode
                : TaxCode.NoFacturable;
        }
    }

    private static IEnumerable<(Guid ProductId, int Quantity)> RequestedQuantities(Sale sale,
        Dictionary<Guid, Product> products)
        => sale.Items
            .Where(item => products.ContainsKey(item.ProductId))
            .GroupBy(item => item.ProductId)
            .Select(group => (group.Key, group.Sum(item => item.Quantity)));

    private static bool StockIsAvailable(Sale sale, Dictionary<Guid, Product> products)
        => RequestedQuantities(sale, products)
            .All(line => line.Quantity <= products[line.ProductId].Stock);

    // The domain owns the wording of an invalid transition and of an insufficient stock.
    private static Error NotPendingError(SaleStatus status)
        => new(new InvalidSaleStateTransitionException(status.ToString(), SaleStatus.Completed.ToString()).Message);

    private static Error InsufficientStockError(Sale sale, Dictionary<Guid, Product> products)
    {
        var line = RequestedQuantities(sale, products)
            .First(l => l.Quantity > products[l.ProductId].Stock);

        return new Error(new InsufficientStockException(line.Quantity, products[line.ProductId].Stock).Message);
    }

    private static void DeductStock(Sale sale, Dictionary<Guid, Product> products)
    {
        foreach (var line in RequestedQuantities(sale, products))
            products[line.ProductId].DeductStock(line.Quantity);
    }

    private static void RestoreStock(Sale sale, Dictionary<Guid, Product> products)
    {
        foreach (var line in RequestedQuantities(sale, products))
            products[line.ProductId].IncrementStock(line.Quantity);
    }

    private static bool EveryProductExists(Sale sale, Dictionary<Guid, Product> products)
        => sale.Items.All(item => products.ContainsKey(item.ProductId));

    private async Task ResolveReceptorTaxIdAsync(Sale sale, CancellationToken ct)
    {
        if (sale.ClienteId is null)
            return;

        var client = await unitOfWork.Clients.GetClientByIdAsync(sale.ClienteId.Value, ct);

        sale.ReceptorTaxId = client?.TaxId;
    }

    // The user may bring its own code; otherwise the per-company sequence
    // provides one. A user-provided code must be free inside the company.
    private async Task<string> ResolveCodeForCreateAsync(string? requestedCode, Guid companyId, CancellationToken ct)
    {
        var trimmed = requestedCode?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return await codes.NextAsync(companyId, CodeEntityType.Sale, ct);

        if (await unitOfWork.Sales.ExistsCodeAsync(companyId, trimmed, null, ct))
            throw new Exception(CodeAlreadyInUseMessage);

        return trimmed;
    }

    // Resolves the code of an existing sale: the user-provided one (trimmed) when it
    // comes with a value, otherwise the code the sale already has. The row being
    // updated is excluded so keeping its own code is not a conflict.
    private async Task<string> ResolveCodeForUpdateAsync(string? requestedCode, string currentCode, Guid companyId, Guid id, CancellationToken ct)
    {
        var trimmed = requestedCode?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return currentCode;

        if (await unitOfWork.Sales.ExistsCodeAsync(companyId, trimmed, id, ct))
            throw new Exception(CodeAlreadyInUseMessage);

        return trimmed;
    }
}

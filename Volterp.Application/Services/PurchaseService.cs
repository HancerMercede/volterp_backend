using EitherWay;
using Volterp.Application.DTOs.PurchaseDtos;
using Volterp.Application.Exceptions.AppErrors;
using Volterp.Application.Helpers;
using Volterp.Application.Interfaces;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Domain.ValueObjects;
using Volterp.ElectronicInvoicing;

namespace Volterp.Application.Services;

public class PurchaseService(IUnitOfWork unitOfWork, ICodeGeneratorService codes) : IPurchaseService
{
    private const string CodeAlreadyInUseMessage = "The code is already in use.";

    public async Task<PagedResult<PurchaseDto>> GetAllPurchasesAsync(int pageNumber, int pageSize, CancellationToken ct = default)
    {
        var purchases = await unitOfWork.Purchases.GetAllPurchasesAsync(pageNumber, pageSize, ct);
        return purchases.MapTo<Purchase, PurchaseDto>();
    }

    public async Task<Either<Error, PurchaseDto?>> GetPurchaseByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async purchaseId => await unitOfWork.Purchases.GetPurchaseByIdAsync(purchaseId, ct),
                ex => new Error(ex.Message))
            .Map(purchase => purchase is null ? null : purchase.MapTo<Purchase, PurchaseDto>())
            .Run();
    }

    public async Task<Either<Error, PurchaseDto>> CreatePurchaseAsync(CreatePurchaseRequest request, Guid companyId, Guid? userId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, CreatePurchaseRequest>
            .FromRight(request)
            .Ensure(r => r.Items is { Count: > 0 }, new Error("Purchase must have at least one item."))
            // The NCF of a purchase is 11 or 13 alphanumeric positions: the
            // instructivo of the format 606 says that the fiscal document of
            // a purchase may be a "registro de gastos menores", a "comprobante
            // de compras" or a debit or credit note, and that it is 11 or 13
            // positions.
            .Ensure(r => IsAnNcf(r.Ncf), new Error(Constants.PurchaseNcfInvalidMessage))
            .Ensure(r => IsAnNcf(r.ModifiedNcf), new Error(Constants.PurchaseNcfInvalidMessage))
            // The API binds the enums by name but accepts any number: a value
            // that is not a casilla of the format cannot reach a purchase.
            .Ensure(r => !r.PaymentMethod.HasValue || Enum.IsDefined(r.PaymentMethod.Value),
                new Error(Constants.PurchasePaymentMethodInvalidMessage))
            .Ensure(r => !r.PurchaseKind.HasValue || Enum.IsDefined(r.PurchaseKind.Value),
                new Error(Constants.PurchaseKindInvalidMessage))
            .Ensure(r => r.Items?.All(i => !i.SupplyKind.HasValue || Enum.IsDefined(i.SupplyKind.Value)) != false,
                new Error(Constants.PurchaseSupplyKindInvalidMessage))
            .Map(r => r.Project())
            .FlatMap(async purchase =>
            {
                // The code is resolved before any stock movement: a rejected code
                // must not leave the inventory half-updated.
                var code = await ResolveCodeForCreateAsync(purchase.Code, companyId, ct);
                purchase.CompanyId = companyId;
                purchase.CreatedAt = DateTime.UtcNow;
                purchase.Code = code;

                if (userId.HasValue) purchase.SetCreatedBy(userId.Value);

                // The purchase keeps the identification the supplier had when
                // it was made: the fiscal facts of a document do not move.
                purchase.SupplierTaxId = await TheTaxIdOfTheSupplierAsync(purchase.SupplierId, ct);

                // Batch query: single SELECT for all products (avoids N+1)
                var productIds = purchase.Items
                    .Where(i => i.ProductId.HasValue)
                    .Select(i => i.ProductId!.Value)
                    .ToHashSet();

                var products = await unitOfWork.Products.GetProductsByIdsAsync(productIds, ct);
                var productMap = products.ToDictionary(p => p.Id);

                // Apply stock increments for each item (one item per product expected)
                // and copy the rate of the product into the line: the purchase
                // keeps the rate it was made at, the way the sale copies the
                // rate of its product. A line without a product is declared
                // not taxable instead of inventing a rate.
                foreach (var item in purchase.Items)
                {
                    var product = item.ProductId.HasValue && productMap.TryGetValue(item.ProductId.Value, out var found)
                        ? found
                        : null;

                    item.TaxCode = product?.TaxCode ?? TaxCode.NoFacturable;

                    if (product is not null)
                        product.IncrementStock(item.Quantity);
                }

                await unitOfWork.Purchases.AddPurchaseAsync(purchase, ct);
                await unitOfWork.CommitAsync(ct);
                return purchase;
            }, ex => new Error(ex.Message))
            .Map(purchase => purchase.MapTo<Purchase, PurchaseDto>())
            .Run();
    }

    public async Task<Either<Error, PurchaseDto>> UpdatePurchaseAsync(Guid id, Guid companyId, UpdatePurchaseRequest request, Guid? userId, CancellationToken ct = default)
    {
        // The fiscal facts of the request are checked before the purchase is
        // touched: a rejected request does not move a document.
        return await EitherAsync<Error, UpdatePurchaseRequest>
            .FromRight(request)
            .Ensure(r => IsAnNcf(r.Ncf), new Error(Constants.PurchaseNcfInvalidMessage))
            .Ensure(r => IsAnNcf(r.ModifiedNcf), new Error(Constants.PurchaseNcfInvalidMessage))
            // The API binds the enums by name but accepts any number: a value
            // that is not a casilla of the format cannot reach a purchase.
            .Ensure(r => !r.PaymentMethod.HasValue || Enum.IsDefined(r.PaymentMethod.Value),
                new Error(Constants.PurchasePaymentMethodInvalidMessage))
            .Ensure(r => !r.PurchaseKind.HasValue || Enum.IsDefined(r.PurchaseKind.Value),
                new Error(Constants.PurchaseKindInvalidMessage))
            .Ensure(r => r.Items?.All(i => !i.SupplyKind.HasValue || Enum.IsDefined(i.SupplyKind.Value)) != false,
                new Error(Constants.PurchaseSupplyKindInvalidMessage))
            .FlatMap(async r => await ApplyUpdateAsync(id, companyId, r, userId, ct))
            .Map(purchase => purchase.MapTo<Purchase, PurchaseDto>())
            .Run();
    }

    private async Task<Either<Error, Purchase>> ApplyUpdateAsync(Guid id, Guid companyId, UpdatePurchaseRequest request, Guid? userId, CancellationToken ct)
    {
        var projected = request.Project();

        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async purchaseId => await unitOfWork.Purchases.GetPurchaseByIdAsync(purchaseId, ct),
                ex => new Error(ex.Message))
            .Ensure(purchase => purchase is not null, new Error("Purchase not found."))
            .FlatMap(async purchase =>
            {
                // The code is resolved before any stock movement: a rejected code
                // must not leave the inventory half-updated.
                var code = await ResolveCodeForUpdateAsync(projected.Code, purchase.Code, companyId, purchase.Id, ct);

                // The snapshot of the tax id of the supplier follows the
                // supplier while the purchase is pending: once the document is
                // settled, the identification it had when it was made does not
                // move.
                var taxIdOfTheSupplier = purchase.Status == EntityStatus.Completed
                    ? purchase.SupplierTaxId
                    : await TheTaxIdOfTheSupplierAsync(projected.SupplierId, ct);

                // Collect all product IDs (old items + new items)
                var oldProductIds = purchase.Items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value);
                var newProductIds = projected.Items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value);
                var allProductIds = oldProductIds.Concat(newProductIds).ToHashSet();

                // Batch query: single SELECT for all products involved
                var products = await unitOfWork.Products.GetProductsByIdsAsync(allProductIds, ct);
                var productMap = products.ToDictionary(p => p.Id);

                // First: restore stock from old items being removed (using DeductStock with allowNegative for reversal)
                foreach (var item in purchase.Items.Where(i => i.ProductId.HasValue))
                {
                    if (productMap.TryGetValue(item.ProductId!.Value, out var product))
                        product.DeductStock(item.Quantity, allowNegative: true);
                }

                // Then: add stock from new items and copy the rate of the
                // product into the new lines: the purchase keeps the rate it
                // was made at.
                foreach (var item in projected.Items)
                {
                    var product = item.ProductId.HasValue && productMap.TryGetValue(item.ProductId.Value, out var found)
                        ? found
                        : null;

                    item.TaxCode = product?.TaxCode ?? TaxCode.NoFacturable;

                    if (product is not null)
                        product.IncrementStock(item.Quantity);
                }

                purchase.Apply(p =>
                {
                    p.SupplierId = projected.SupplierId;
                    p.SupplierName = projected.SupplierName;
                    p.Status = projected.Status;
                    p.Total = projected.Total;
                    p.Notes = projected.Notes;
                    p.Code = code;
                    p.SupplierTaxId = taxIdOfTheSupplier;

                    // The fiscal facts of the document: a request that brings
                    // them replaces them, a request that does not bring one
                    // keeps the fact the purchase already had.
                    if (!string.IsNullOrWhiteSpace(projected.Ncf))
                        p.Ncf = projected.Ncf;

                    if (!string.IsNullOrWhiteSpace(projected.ModifiedNcf))
                        p.ModifiedNcf = projected.ModifiedNcf;

                    if (projected.PaymentDate.HasValue)
                        p.PaymentDate = projected.PaymentDate;

                    if (request.PaymentMethod.HasValue)
                        p.PaymentMethod = request.PaymentMethod.Value;

                    if (request.PurchaseKind.HasValue)
                        p.PurchaseKind = request.PurchaseKind.Value;

                    p.UpdatedAt = DateTime.UtcNow;
                    if (userId.HasValue) p.SetUpdatedBy(userId.Value);
                    p.Items = projected.Items;
                });

                await unitOfWork.Purchases.UpdatePurchaseAsync(purchase, ct);
                await unitOfWork.CommitAsync(ct);
                return purchase;
            }, ex => new Error(ex.Message))
            .Run();
    }

    public async Task<Either<Error, Unit>> DeletePurchaseAsync(Guid id, Guid companyId, CancellationToken ct = default)
    {
        return await EitherAsync<Error, Guid>
            .FromRight(id)
            .Ensure(x => x != Guid.Empty, new Error("id must not be empty."))
            .FlatMap(async purchaseId => await unitOfWork.Purchases.GetPurchaseByIdAsync(purchaseId, ct),
                ex => new Error(ex.Message))
            .Ensure(purchase => purchase is not null, new Error("Purchase not found."))
            .FlatMap(async purchase =>
            {
                // Only decrement stock if there are items with product IDs
                var productIds = purchase.Items
                    .Where(i => i.ProductId.HasValue)
                    .Select(i => i.ProductId!.Value)
                    .ToHashSet();

                if (productIds.Count > 0)
                {
                    var products = await unitOfWork.Products.GetProductsByIdsAsync(productIds, ct);
                    var productMap = products.ToDictionary(p => p.Id);

                    // Decrement stock for each item using allowNegative for delete-recovery path
                    foreach (var item in purchase.Items.Where(i => i.ProductId.HasValue))
                    {
                        if (productMap.TryGetValue(item.ProductId!.Value, out var product))
                            product.DeductStock(item.Quantity, allowNegative: true);
                    }
                }

                await unitOfWork.Purchases.DeletePurchaseAsync(id, ct);
                await unitOfWork.CommitAsync(ct);
                return new Unit();
            }, ex => new Error(ex.Message))
            .Run();
    }

    // The NCF of a purchase: 11 or 13 alphanumeric positions. The instructivo
    // of the format 606 says that the fiscal document of a purchase may be a
    // "registro de gastos menores", a "comprobante de compras" or a debit or
    // credit note, and that it is 11 or 13 positions. A purchase without a
    // document is still a purchase: the column stays empty.
    private static bool IsAnNcf(string? ncf)
    {
        if (string.IsNullOrWhiteSpace(ncf))
            return true;

        var trimmed = ncf.Trim();

        if (trimmed.Length is not (11 or 13))
            return false;

        return trimmed.All(char.IsLetterOrDigit);
    }

    // The tax id of the supplier in the form the project uses everywhere: the
    // value object is the only source of truth of what a tax id looks like.
    private static string? TheTaxIdOfTheSupplier(string? taxId)
        => Rnc.TryParse(taxId, out var rnc) ? rnc.Value : null;

    // The identification the supplier had when the purchase was made: the
    // purchase keeps the fact it had, the way the sale keeps the tax id of its
    // buyer.
    private async Task<string?> TheTaxIdOfTheSupplierAsync(Guid? supplierId, CancellationToken ct)
    {
        if (!supplierId.HasValue)
            return null;

        var supplier = await unitOfWork.Suppliers.GetSupplierByIdAsync(supplierId.Value, ct);

        return TheTaxIdOfTheSupplier(supplier?.TaxId);
    }

    // The user may bring its own code; otherwise the per-company sequence
    // provides one. A user-provided code must be free inside the company.
    private async Task<string> ResolveCodeForCreateAsync(string? requestedCode, Guid companyId, CancellationToken ct)
    {
        var trimmed = requestedCode?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return await codes.NextAsync(companyId, CodeEntityType.Purchase, ct);

        if (await unitOfWork.Purchases.ExistsCodeAsync(companyId, trimmed, null, ct))
            throw new Exception(CodeAlreadyInUseMessage);

        return trimmed;
    }

    // Resolves the code of an existing purchase: the user-provided one (trimmed) when it
    // comes with a value, otherwise the code the purchase already has. The row being
    // updated is excluded so keeping its own code is not a conflict.
    private async Task<string> ResolveCodeForUpdateAsync(string? requestedCode, string currentCode, Guid companyId, Guid id, CancellationToken ct)
    {
        var trimmed = requestedCode?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return currentCode;

        if (await unitOfWork.Purchases.ExistsCodeAsync(companyId, trimmed, id, ct))
            throw new Exception(CodeAlreadyInUseMessage);

        return trimmed;
    }
}

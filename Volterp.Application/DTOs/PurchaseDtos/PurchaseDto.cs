using Volterp.Domain.Entities;
using Volterp.Domain.Enums;

namespace Volterp.Application.DTOs.PurchaseDtos;

public record PurchaseDto : IMapFrom<Purchase>
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;

    /// <summary>
    /// The identification the supplier had when the purchase was made: the
    /// format 606 reports it in its first two casillas.
    /// </summary>
    public string? SupplierTaxId { get; set; }

    /// <summary>The fiscal document of the purchase: 11 or 13 positions.</summary>
    public string? Ncf { get; set; }

    /// <summary>The fiscal document a debit or credit note modifies.</summary>
    public string? ModifiedNcf { get; set; }

    /// <summary>The day the document was paid: empty when it was not paid.</summary>
    public DateOnly? PaymentDate { get; set; }

    /// <summary>The form the purchase was paid in.</summary>
    public PurchasePaymentMethod PaymentMethod { get; set; }

    /// <summary>The kind of goods and services the purchase is.</summary>
    public PurchaseKind PurchaseKind { get; set; }

    public EntityStatus Status { get; set; }
    public decimal Total { get; set; }
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public Guid? CreatedBy { get; set; }
    public Guid? UpdatedBy { get; set; }
    public List<PurchaseItemDto> Items { get; set; } = new();

    public void MapFrom(Purchase source)
    {
        Id = source.Id;
        Code = source.Code;
        SupplierId = source.SupplierId;
        SupplierName = source.SupplierName;
        SupplierTaxId = source.SupplierTaxId;
        Ncf = source.Ncf;
        ModifiedNcf = source.ModifiedNcf;
        PaymentDate = source.PaymentDate;
        PaymentMethod = source.PaymentMethod;
        PurchaseKind = source.PurchaseKind;
        Status = source.Status;
        Total = source.Total;
        Notes = source.Notes;
        CreatedAt = source.CreatedAt;
        UpdatedAt = source.UpdatedAt;
        CreatedBy = source.CreatedBy;
        UpdatedBy = source.UpdatedBy;
        Items = source.Items.Select(i =>
        {
            var dto = new PurchaseItemDto();
            dto.MapFrom(i);
            return dto;
        }).ToList();
    }
}

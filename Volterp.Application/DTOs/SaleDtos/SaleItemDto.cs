using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;

namespace Volterp.Application.DTOs.SaleDtos;

public record SaleItemDto:IMapFrom<SaleItem>
{
    public Guid Id { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string? ProductCategory { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductImageUrl { get; set; }
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Subtotal { get; set; }
    public TaxCode TaxCode { get; set; } = TaxCode.ItbisTasa1;
    public void MapFrom(SaleItem source)
    {
       Id =  source.Id;
       ProductId =  source.ProductId;
       ProductName = source.ProductName;
       ProductCategory = source.ProductCategory;
       ProductCode = source.ProductCode;
       ProductImageUrl = source.ProductImageUrl;
       Quantity = source.Quantity;
       UnitPrice = source.UnitPrice;
       Subtotal = source.Subtotal;
       TaxCode = source.TaxCode;
    }
}

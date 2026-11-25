using FluentAssertions;
using Volterp.Application.DTOs.PurchaseDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.DTOs;

public class PurchaseDtoTests
{
    [Fact]
    public void MapFrom_FillsTheDtoFromTheEntity()
    {
        var purchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA,
            CompanyId = Guid7TestValues.CompanyA,
            Code = "Comp-001",
            SupplierId = Guid7TestValues.SupplierA,
            SupplierName = "Test Supplier",
            Status = EntityStatus.Pending,
            Total = 500,
            Notes = "Test",
            Items = new List<PurchaseItem>
            {
                new()
                {
                    Id = Guid7TestValues.PurchaseA,
                    ProductId = Guid7TestValues.ProductA,
                    ProductName = "Test Product",
                    ProductCode = "CODE123",
                    Quantity = 5,
                    UnitPrice = 100,
                    Subtotal = 500
                }
            }
        };

        var dto = purchase.MapTo<Purchase, PurchaseDto>();

        dto.Id.Should().Be(Guid7TestValues.PurchaseA);
        dto.Code.Should().Be("Comp-001");
        dto.SupplierId.Should().Be(Guid7TestValues.SupplierA);
        dto.SupplierName.Should().Be("Test Supplier");
        dto.Status.Should().Be(EntityStatus.Pending);
        dto.Total.Should().Be(500);
        dto.Notes.Should().Be("Test");

        dto.Items.Should().ContainSingle();
        dto.Items.Single().ProductName.Should().Be("Test Product");
    }
}

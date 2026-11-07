using FluentAssertions;
using Volterp.Application.DTOs.PurchaseDtos;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.DTOs;

public class PurchaseDtoTests
{
    [Fact]
    public void MapTo_ProjectsTheRequestOntoTheEntity()
    {
        var dto = new PurchaseDto
        {
            SupplierId = Guid7TestValues.SupplierA,
            SupplierName = "Test Supplier",
            Status = EntityStatus.Pending,
            Total = 500,
            Notes = "Test",
            Items = new List<PurchaseItemDto>
            {
                new()
                {
                    ProductId = Guid7TestValues.ProductA,
                    ProductName = "Test Product",
                    ProductCode = "CODE123",
                    Quantity = 5,
                    UnitPrice = 100,
                    Subtotal = 500
                }
            }
        };

        var purchase = dto.Project();

        purchase.SupplierId.Should().Be(Guid7TestValues.SupplierA);
        purchase.SupplierName.Should().Be("Test Supplier");
        purchase.Status.Should().Be(EntityStatus.Pending);
        purchase.Total.Should().Be(500);
        purchase.Notes.Should().Be("Test");

        purchase.Items.Should().ContainSingle();
        var item = purchase.Items.Single();
        item.ProductId.Should().Be(Guid7TestValues.ProductA);
        item.ProductName.Should().Be("Test Product");
        item.ProductCode.Should().Be("CODE123");
        item.Quantity.Should().Be(5);
        item.UnitPrice.Should().Be(100);
        item.Subtotal.Should().Be(500);
    }

    [Fact]
    public void MapTo_CarriesTheRequestedCode()
    {
        var dto = new PurchaseDto { Code = "PC-001" };

        var purchase = dto.Project();

        purchase.Code.Should().Be("PC-001");
    }

    [Fact]
    public void MapTo_LeavesTheServerOwnedFieldsToTheService()
    {
        var dto = new PurchaseDto
        {
            Id = Guid7TestValues.PurchaseA,
            Code = "PC-001",
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            CreatedBy = Guid7TestValues.UserA,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = Guid7TestValues.UserA
        };

        var purchase = dto.Project();

        purchase.Id.Should().Be(Guid.Empty);
        purchase.CompanyId.Should().Be(Guid.Empty);
        purchase.CreatedBy.Should().BeNull();
        purchase.UpdatedBy.Should().BeNull();
        purchase.UpdatedAt.Should().BeNull();
    }
}

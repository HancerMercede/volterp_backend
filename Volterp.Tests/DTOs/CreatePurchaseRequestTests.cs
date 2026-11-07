using FluentAssertions;
using Volterp.Application.DTOs.PurchaseDtos;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.DTOs;

public class CreatePurchaseRequestTests
{
    [Fact]
    public void MapTo_ProjectsTheRequestOntoTheEntity()
    {
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            });

        var purchase = request.Project();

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
    public void MapTo_LeavesTheTenantAndTheAuditFieldsToTheService()
    {
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            });

        var purchase = request.Project();

        purchase.Id.Should().Be(Guid.Empty);
        purchase.CompanyId.Should().Be(Guid.Empty);
        purchase.CreatedBy.Should().BeNull();
        purchase.UpdatedBy.Should().BeNull();
        purchase.UpdatedAt.Should().BeNull();
    }

    [Fact]
    public void MapTo_CarriesTheRequestedCode()
    {
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            null,
            "PC-001");

        request.Project().Code.Should().Be("PC-001");
    }
}

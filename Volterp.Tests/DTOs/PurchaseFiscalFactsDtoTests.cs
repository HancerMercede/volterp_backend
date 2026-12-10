using FluentAssertions;
using Volterp.Application.DTOs.PurchaseDtos;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.Tests.TestHelpers;
using Xunit;

namespace Volterp.Tests.DTOs;

// The fiscal facts of the format 606 travel through the API of the purchase:
// the request carries them and the DTO returns them, so the screen of the
// purchase shows what was filed.
public class PurchaseFiscalFactsDtoTests
{
    [Fact]
    public void MapTo_CarriesTheFiscalFactsOfThePurchase()
    {
        // ARRANGE
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            },
            Ncf: "B0200000001",
            ModifiedNcf: "B0100000002",
            PaymentDate: new DateOnly(2026, 12, 10),
            PaymentMethod: PurchasePaymentMethod.CreditSale,
            PurchaseKind: PurchaseKind.Rentals);

        // ACT
        var purchase = request.Project();

        // ASSERT
        purchase.Ncf.Should().Be("B0200000001");
        purchase.ModifiedNcf.Should().Be("B0100000002");
        purchase.PaymentDate.Should().Be(new DateOnly(2026, 12, 10));
        purchase.PaymentMethod.Should().Be(PurchasePaymentMethod.CreditSale);
        purchase.PurchaseKind.Should().Be(PurchaseKind.Rentals);
    }

    [Fact]
    public void MapTo_WithoutTheFiscalFacts_KeepsTheDefaultsOfThePurchase()
    {
        // ARRANGE: a request that does not name the fiscal facts leaves the
        // defaults of the model, the same ones the purchases already in the
        // database carry.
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

        // ACT
        var purchase = request.Project();

        // ASSERT
        purchase.Ncf.Should().BeNull();
        purchase.ModifiedNcf.Should().BeNull();
        purchase.PaymentDate.Should().BeNull();
        purchase.PaymentMethod.Should().Be(PurchasePaymentMethod.Cash);
        purchase.PurchaseKind.Should().Be(PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale);
    }

    [Fact]
    public void MapTo_CarriesTheFiscalFactsOfTheUpdate()
    {
        // ARRANGE
        var request = new UpdatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500)
            },
            Ncf: "B0200000003",
            ModifiedNcf: "B0100000004",
            PaymentDate: new DateOnly(2026, 12, 11),
            PaymentMethod: PurchasePaymentMethod.Barter,
            PurchaseKind: PurchaseKind.InsuranceExpenses);

        // ACT
        var purchase = request.Project();

        // ASSERT
        purchase.Ncf.Should().Be("B0200000003");
        purchase.ModifiedNcf.Should().Be("B0100000004");
        purchase.PaymentDate.Should().Be(new DateOnly(2026, 12, 11));
        purchase.PaymentMethod.Should().Be(PurchasePaymentMethod.Barter);
        purchase.PurchaseKind.Should().Be(PurchaseKind.InsuranceExpenses);
    }

    [Fact]
    public void MapTo_CarriesTheSupplyKindOfTheLine()
    {
        // ARRANGE
        var request = new CreatePurchaseRequest(
            Guid7TestValues.SupplierA,
            "Test Supplier",
            EntityStatus.Pending,
            500,
            "Test",
            new List<CreatePurchaseItemRequest>
            {
                new(Guid7TestValues.ProductA, "Test Product", "CODE123", 5, 100, 500, SupplyKind.Service)
            });

        // ACT
        var purchase = request.Project();

        // ASSERT - the line says whether it is a good or a service: it is
        // what splits the amount of the line in the format 606.
        purchase.Items.Single().SupplyKind.Should().Be(SupplyKind.Service);
    }

    [Fact]
    public void MapTo_WithoutTheSupplyKind_LeavesTheLineAsAGood()
    {
        // ARRANGE: the company works with inventory and products, so a line
        // that does not say what it is is a good.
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

        // ACT
        var purchase = request.Project();

        // ASSERT
        purchase.Items.Single().SupplyKind.Should().Be(SupplyKind.Good);
    }

    [Fact]
    public void TheRequestOfTheLineDoesNotCarryTheTaxCode()
    {
        // The rate of the line is a copy of the rate of the product: it is
        // not something a person writes. A request that carries one is not
        // a request the API knows.
        typeof(CreatePurchaseItemRequest).GetProperties()
            .Should().NotContain(property => property.Name.Contains("TaxCode"),
                "the rate of the line is the copy of the rate of the product: the request does not carry it.");
    }

    [Fact]
    public void MapFrom_ReturnsTheFiscalFactsOfThePurchase()
    {
        // ARRANGE
        var purchase = new Purchase
        {
            Id = Guid7TestValues.PurchaseA,
            CompanyId = Guid7TestValues.CompanyA,
            Code = "Comp-001",
            SupplierId = Guid7TestValues.SupplierA,
            SupplierName = "Test Supplier",
            SupplierTaxId = "101010101",
            Ncf = "B0200000001",
            ModifiedNcf = "B0100000002",
            PaymentDate = new DateOnly(2026, 12, 10),
            PaymentMethod = PurchasePaymentMethod.DebitCreditCard,
            PurchaseKind = PurchaseKind.AssetAcquisitions,
            Status = EntityStatus.Pending,
            Total = 500,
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
                    Subtotal = 500,
                    SupplyKind = SupplyKind.Service
                }
            }
        };

        // ACT
        var dto = purchase.MapTo<Purchase, PurchaseDto>();

        // ASSERT
        dto.SupplierTaxId.Should().Be("101010101");
        dto.Ncf.Should().Be("B0200000001");
        dto.ModifiedNcf.Should().Be("B0100000002");
        dto.PaymentDate.Should().Be(new DateOnly(2026, 12, 10));
        dto.PaymentMethod.Should().Be(PurchasePaymentMethod.DebitCreditCard);
        dto.PurchaseKind.Should().Be(PurchaseKind.AssetAcquisitions);
        dto.Items.Single().SupplyKind.Should().Be(SupplyKind.Service);
    }
}

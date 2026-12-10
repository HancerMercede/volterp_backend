using System.Reflection;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.Infrastructure.Data;
using Xunit;

namespace Volterp.Tests.Infrastructure;

// The fiscal facts of the format 606 have their default in the model: the
// migration seeds the purchases that are already there with it, and a
// purchase that does not name them keeps it. A default that is not in the
// model leaves those purchases with a value that belongs to no casilla of the
// format.
//
// The model of the purchase is checked here, next to the model of the sale:
// the defaults of the format 606 live in the model, like the ones of the 607.
public class PurchaseFiscalDefaultsTests
{
    private static VolterpDbContext Context()
    {
        var options = new DbContextOptionsBuilder<VolterpDbContext>()
            .UseNpgsql("Host=localhost;Database=volterp;Username=volterp;Password=temppassword123;Port=5432")
            .Options;

        return new VolterpDbContext(options);
    }

    [Fact]
    public void TheDefaultsOfThePurchaseAreTheCasillasOfThe606AndTheStoreNeverGeneratesThem()
    {
        using var context = Context();

        var purchase = context.Model.FindEntityType(typeof(Purchase))!;

        var payment = purchase.FindProperty(nameof(Purchase.PaymentMethod))!;
        var kind = purchase.FindProperty(nameof(Purchase.PurchaseKind))!;

        Convert.ToInt32(payment.GetDefaultValue()).Should().Be((int)PurchasePaymentMethod.Cash,
            "the purchases that are already there have to stay reportable: the format 606 needs the form they were paid in.");
        Convert.ToInt32(kind.GetDefaultValue()).Should().Be((int)PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale,
            "the purchases that are already there have to stay reportable: the format 606 needs the kind of goods and services bought.");

        payment.IsNullable.Should().BeFalse();
        kind.IsNullable.Should().BeFalse();
        payment.ValueGenerated.Should().Be(ValueGenerated.Never,
            "the store must not generate the form of payment: the value the operator chose has to reach the database.");
        kind.ValueGenerated.Should().Be(ValueGenerated.Never,
            "the store must not generate the kind of purchase: the value the operator chose has to reach the database.");
    }

    [Fact]
    public void TheDefaultOfTheLineIsAGoodAndTheStoreNeverGeneratesIt()
    {
        using var context = Context();

        var item = context.Model.FindEntityType(typeof(PurchaseItem))!;

        var supply = item.FindProperty(nameof(PurchaseItem.SupplyKind))!;
        var tax = item.FindProperty(nameof(PurchaseItem.TaxCode))!;

        Convert.ToInt32(supply.GetDefaultValue()).Should().Be((int)SupplyKind.Good,
            "the purchases that are already there are merchandise: the format 606 splits their amount as goods.");
        Convert.ToInt32(tax.GetDefaultValue()).Should().Be((int)TaxCode.NoFacturable,
            "the purchases that are already there have no rate: they are declared not taxable instead of a rate that never happened.");

        supply.IsNullable.Should().BeFalse();
        tax.IsNullable.Should().BeFalse();
        supply.ValueGenerated.Should().Be(ValueGenerated.Never,
            "the store must not generate the classification: the one the operator chose has to reach the database.");
        tax.ValueGenerated.Should().Be(ValueGenerated.Never,
            "the store must not generate the rate: the copy of the product has to reach the database.");
    }

    [Fact]
    public void TheOptionalFactsOfThePurchaseStayEmptyInThePurchasesThatAreAlreadyThere()
    {
        using var context = Context();

        var purchase = context.Model.FindEntityType(typeof(Purchase))!;

        purchase.FindProperty(nameof(Purchase.SupplierTaxId))!.IsNullable.Should().BeTrue(
            "the purchases that are already there were made without a supplier identification: the column stays empty for them.");
        purchase.FindProperty(nameof(Purchase.Ncf))!.IsNullable.Should().BeTrue(
            "the purchases that are already there have no fiscal document: the column stays empty for them.");
        purchase.FindProperty(nameof(Purchase.ModifiedNcf))!.IsNullable.Should().BeTrue(
            "the purchases that are already there modify no document: the column stays empty for them.");
        purchase.FindProperty(nameof(Purchase.PaymentDate))!.IsNullable.Should().BeTrue(
            "the format 606 leaves the payment date blank when the document was not paid: the column stays empty for them.");
    }

    [Fact]
    public void EveryFormOfPaymentAndEveryKindOfPurchaseIsACasillaOfThe606()
    {
        Enum.GetValues<PurchasePaymentMethod>().Select(value => (int)value).OrderBy(value => value)
            .Should().BeEquivalentTo(new[] { 1, 2, 3, 4, 5, 6, 7 },
                "the values are the casillas of the format 606: the seven forms of payment go in the last one.");
        Enum.GetValues<PurchaseKind>().Select(value => (int)value).OrderBy(value => value)
            .Should().BeEquivalentTo(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 },
                "the values are the casillas of the format 606: the eleven kinds of goods and services bought go in 1 to 11.");
        Enum.GetValues<SupplyKind>().Select(value => (int)value).OrderBy(value => value)
            .Should().BeEquivalentTo(new[] { 1, 2 },
                "the classification is what splits the amount of the line between goods and services.");
    }

    [Fact]
    public void TheMigrationSeedsThePurchasesThatAreAlreadyThereWithACasilla()
    {
        var migration = (Migration)Activator.CreateInstance(
            typeof(Volterp.Infrastructure.Migrations.AddPurchaseFiscalFacts))!;

        var operations = UpOperationsOf(migration);

        var payment = operations.OfType<AddColumnOperation>().Single(operation => operation.Name == "PaymentMethod");
        payment.Table.Should().Be("Purchases");
        payment.IsNullable.Should().BeFalse();
        payment.DefaultValue.Should().Be((int)PurchasePaymentMethod.Cash,
            "the purchases that are already there have to be seeded with a form of payment that exists.");

        var kind = operations.OfType<AddColumnOperation>().Single(operation => operation.Name == "PurchaseKind");
        kind.Table.Should().Be("Purchases");
        kind.IsNullable.Should().BeFalse();
        kind.DefaultValue.Should().Be((int)PurchaseKind.PurchasesAndExpensesThatFormPartOfCostOfSale,
            "the purchases that are already there have to be seeded with a kind of purchase that exists.");

        var supply = operations.OfType<AddColumnOperation>().Single(operation => operation.Name == "SupplyKind");
        supply.Table.Should().Be("PurchaseItems");
        supply.IsNullable.Should().BeFalse();
        supply.DefaultValue.Should().Be((int)SupplyKind.Good,
            "the purchases that are already there are merchandise: the format 606 splits their amount as goods.");

        var tax = operations.OfType<AddColumnOperation>().Single(operation => operation.Name == "TaxCode");
        tax.Table.Should().Be("PurchaseItems");
        tax.IsNullable.Should().BeFalse();
        tax.DefaultValue.Should().Be((int)TaxCode.NoFacturable,
            "the purchases that are already there have no rate: they are declared not taxable instead of a rate that never happened.");

        var taxId = operations.OfType<AddColumnOperation>().Single(operation => operation.Name == "TaxId");
        taxId.Table.Should().Be("Suppliers");
        taxId.IsNullable.Should().BeTrue(
            "the suppliers that are already there have no identification: the column stays empty for them.");
    }

    [Fact]
    public void TheDownOfTheMigrationOfThePurchaseRemovesItsColumns()
    {
        var migration = (Migration)Activator.CreateInstance(
            typeof(Volterp.Infrastructure.Migrations.AddPurchaseFiscalFacts))!;

        var operations = DownOperationsOf(migration);

        operations.OfType<DropColumnOperation>().Select(operation => operation.Name)
            .Should().BeEquivalentTo(new[] { "TaxId", "ModifiedNcf", "Ncf", "PaymentDate", "PaymentMethod", "PurchaseKind", "SupplierTaxId", "SupplyKind", "TaxCode" },
                "a rollback that does nothing leaves the schema of the client in the state of the migration.");
    }

    // The operations of the up are built the first time the migration runs.
    // Here they are asked for directly, so the test does not need a database.
    private static IReadOnlyList<MigrationOperation> UpOperationsOf(Migration migration)
    {
        var operations = migration.UpOperations;

        if (operations is { Count: > 0 })
            return operations;

        var builder = Builder();
        var up = migration.GetType().GetMethod("Up", BindingFlags.Instance | BindingFlags.NonPublic);

        up.Should().NotBeNull("a migration without an up is not a migration of this chain");

        up!.Invoke(migration, [builder]);

        return builder.Operations;
    }

    // The operations of the down are built the first time the migration runs.
    // Here they are asked for directly, so the test does not need a database.
    private static IReadOnlyList<MigrationOperation> DownOperationsOf(Migration migration)
    {
        var operations = migration.DownOperations;

        if (operations is { Count: > 0 })
            return operations;

        var builder = Builder();
        var down = migration.GetType().GetMethod("Down", BindingFlags.Instance | BindingFlags.NonPublic);

        down.Should().NotBeNull("a migration without a down is not a migration of this chain");

        down!.Invoke(migration, [builder]);

        return builder.Operations;
    }

    private static MigrationBuilder Builder()
    {
        var constructor = typeof(MigrationBuilder)
            .GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .First(candidate => candidate.GetParameters().Length == 1);

        var activeProvider = Activator.CreateInstance(
            constructor.GetParameters()[0].ParameterType,
            "Npgsql.EntityFrameworkCore.PostgreSQL",
            "10.0.0");

        return (MigrationBuilder)constructor.Invoke([activeProvider]);
    }
}
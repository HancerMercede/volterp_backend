using Volterp.ElectronicInvoicing;
using Volterp.ElectronicInvoicing.Xml;

namespace Volterp.Application.Mappers;

// The summary of a consumption invoice below RD$250,000: the projection of
// the invoice it summarizes ("Formato de Resumen Factura de Consumo
// Electrónica <DOP250,000").
//
// It is built from the invoice and not from the sale, because the invoice is
// what the DGII received: the two documents cannot say different amounts.
// The security code it carries is the one of the signature of that invoice,
// which is what lets the DGII know which invoice the summary stands for.
public static class RfceDocumentMapper
{
    public static RfceDocument Map(EcfDocument invoice, string securityCode)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentException.ThrowIfNullOrWhiteSpace(securityCode);

        // Only the consumption invoice travels as a summary: the other types
        // travel whole.
        if (invoice.DocumentType != EcfDocumentType.Consumer)
            throw new InvalidOperationException(
                $"The e-CF {(int)invoice.DocumentType} does not travel as a summary.");

        return new RfceDocument
        {
            Identity = new RfceIdentity
            {
                ENCF = invoice.Identity.ENCF,
                TypeIncome = invoice.Identity.TypeIncome,
                PaymentType = invoice.Identity.PaymentType,
                Payments = invoice.Identity.Payments
                    .Select(payment => new RfcePayment
                    {
                        Method = payment.Method,
                        Amount = payment.Amount
                    })
                    .ToList()
            },
            Issuer = new RfceIssuer
            {
                TaxId = invoice.Issuer.TaxId,
                BusinessName = invoice.Issuer.BusinessName,
                IssuedAt = invoice.Issuer.IssuedAt
            },
            Buyer = MapBuyer(invoice.Buyer),
            Totals = MapTotals(invoice.Totals),
            SecurityCode = securityCode
        };
    }

    // The buyer of a consumption invoice is not always identified, and the
    // area of the buyer is a conditional one: an unidentified buyer is left
    // out instead of written empty.
    private static RfceBuyer? MapBuyer(EcfBuyer? buyer)
    {
        if (buyer is null)
            return null;

        if (string.IsNullOrWhiteSpace(buyer.TaxId))
            return null;

        return new RfceBuyer
        {
            TaxId = buyer.TaxId,
            BusinessName = buyer.BusinessName
        };
    }

    // The amounts of the summary are the amounts of the invoice, and the
    // ones that do not apply stay out: a zero is not the same as an absent
    // one.
    private static RfceTotals MapTotals(EcfTotals totals) => new()
    {
        TaxableTotal = totals.TaxableTotal,
        TaxableAtRate1 = totals.TaxableAtRate1,
        TaxableAtRate2 = totals.TaxableAtRate2,
        TaxableAtRate3 = totals.TaxableAtRate3,
        ExemptTotal = totals.ExemptTotal,
        ItbisTotal = totals.ItbisTotal,
        ItbisAtRate1 = totals.ItbisAtRate1,
        ItbisAtRate2 = totals.ItbisAtRate2,
        ItbisAtRate3 = totals.ItbisAtRate3,
        AdditionalTaxTotal = totals.AdditionalTaxTotal,
        Total = totals.Total,
        NonBillableTotal = totals.NonBillableTotal,
        PeriodTotal = totals.PeriodTotal
    };
}

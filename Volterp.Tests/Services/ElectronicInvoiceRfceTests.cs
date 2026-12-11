using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using FluentAssertions;
using Moq;
using Volterp.Application.Interfaces;
using Volterp.Application.Services;
using Volterp.Domain.Entities;
using Volterp.Domain.Enums;
using Volterp.ElectronicInvoicing;
using Volterp.ElectronicInvoicing.Abstractions;
using Volterp.ElectronicInvoicing.Dgii;
using Volterp.ElectronicInvoicing.Signing;
using Volterp.ElectronicInvoicing.Xml;
using Xunit;

namespace Volterp.Tests.Services;

// The consumption invoice below RD$250,000 does not travel to the DGII as
// the invoice itself: it travels as a summary, to the consumption host of
// the DGII, and its verdict is asked there.
public class ElectronicInvoiceRfceTests
{
    private const string IssuerRnc = "10100000101";

    // The code of security comes out of the signature, which is base64, so
    // it carries characters that would break the query if they travelled
    // raw. The signature of the test is pinned, so the code is the same on
    // every run and the timbre can be compared with what it carries.
    private const string PinnedSignatureValue = "a/b+c=ZmFrQnVuZXZlck9yaWdpbmFs";
    private const string PinnedSecurityCode = "a/b+c=";

    private static readonly Guid CompanyId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d6e");
    private static readonly Guid SaleId = Guid.Parse("0192b9c7-b6a3-7def-8c5e-1f2a3b4c5d74");

    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Mock<ISaleRepository> _sales = new();
    private readonly Mock<ICompanyRepository> _companies = new();
    private readonly Mock<IElectronicInvoiceRepository> _invoices = new();
    private readonly Mock<IElectronicInvoiceSequenceRepository> _sequences = new();
    private readonly Mock<INormalFiscalDocumentRepository> _normalFiscalDocuments = new();
    private readonly Mock<ICompanyIssuerRepository> _issuers = new();
    private readonly Mock<ISigningCertificateProvider> _certificates = new();
    private readonly DgiiStub _dgii = new();

    private ElectronicInvoice? _persisted;

    public ElectronicInvoiceRfceTests()
    {
        _unitOfWork.Setup(u => u.Sales).Returns(_sales.Object);
        _unitOfWork.Setup(u => u.Companies).Returns(_companies.Object);
        _unitOfWork.Setup(u => u.ElectronicInvoices).Returns(_invoices.Object);
        _unitOfWork.Setup(u => u.ElectronicInvoiceSequences).Returns(_sequences.Object);
        _unitOfWork.Setup(u => u.NormalFiscalDocuments).Returns(_normalFiscalDocuments.Object);
        _unitOfWork.Setup(u => u.CompanyIssuers).Returns(_issuers.Object);
        _unitOfWork.Setup(u => u.CommitAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _issuers.Setup(i => i.ResolveIssuerTaxIdAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(IssuerRnc);

        _sequences.Setup(s => s.NextSequenceAsync(
                It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<EcfDocumentType>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        _invoices.Setup(i => i.AddAsync(It.IsAny<ElectronicInvoice>(), It.IsAny<CancellationToken>()))
            .Callback((ElectronicInvoice invoice, CancellationToken _) => _persisted = invoice)
            .Returns(Task.CompletedTask);

        _invoices.Setup(i => i.UpdateAsync(It.IsAny<ElectronicInvoice>(), It.IsAny<CancellationToken>()))
            .Callback((ElectronicInvoice invoice, CancellationToken _) => _persisted = invoice)
            .Returns(Task.CompletedTask);

        _certificates.Setup(c => c.GetSigningCertificateAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateCertificate());
    }

    [Fact]
    public async Task ProcessPendingAsync_WithAConsumptionInvoiceBelowTheLimit_SendsTheSummaryToTheConsumptionHost()
    {
        Given(Sale(), Company());

        await Service().IssueAsync(SaleId, CompanyId);
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        // The invoice does not travel to the host of the taxpayer: it
        // travels as a summary to the consumption host.
        _dgii.SendRequests.Should().Be(0);
        _dgii.SummaryRequests.Should().Be(1);

        _dgii.SummaryXml.Should().Contain("<RFCE>");
        _dgii.SummaryXml.Should().Contain("<eNCF>E320000000001</eNCF>");
        _dgii.SummaryXml.Should().Contain($"<RNCEmisor>{IssuerRnc}</RNCEmisor>");
    }

    [Fact]
    public async Task ProcessPendingAsync_WithAConsumptionInvoiceBelowTheLimit_SendsTheSummarySigned()
    {
        Given(Sale(), Company());

        await Service().IssueAsync(SaleId, CompanyId);
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        // The summary travels signed with the certificate of the issuer: the
        // DGII does not take it otherwise.
        _dgii.SummaryXml.Should().Contain("<Signature");
    }

    [Fact]
    public async Task ProcessPendingAsync_WithAConsumptionInvoiceBelowTheLimit_SendsTheSecurityCodeOfTheInvoiceItSummarizes()
    {
        Given(Sale(), Company());

        await Service().IssueAsync(SaleId, CompanyId);
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        // The code of the summary is the code of the invoice it summarizes:
        // it is what tells the DGII which invoice the summary stands for.
        _dgii.SummaryXml.Should().Contain($"<CodigoSeguridadeCF>{_persisted!.SecurityCode}</CodigoSeguridadeCF>");
    }

    [Fact]
    public async Task ProcessPendingAsync_WithAConsumptionInvoiceBelowTheLimit_LeavesTheDocumentAcceptedWhenTheDgiiAcceptsTheSummary()
    {
        Given(Sale(), Company());
        _dgii.SummaryVerdict = DgiiVerdict.Accepted;

        await Service().IssueAsync(SaleId, CompanyId);
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        // The reception of a summary answers with its verdict.
        _persisted!.Status.Should().Be(EcfStatus.Accepted);
        _persisted.TrackId.Should().BeNull("a summary has no track id");
    }

    [Fact]
    public async Task ProcessPendingAsync_WithAConsumptionInvoiceBelowTheLimit_LeavesTheDocumentRejectedWithTheReasonOfTheDgii()
    {
        Given(Sale(), Company());
        _dgii.SummaryVerdict = DgiiVerdict.Rejected;
        _dgii.SummaryMessages = [new DgiiMessage("El RNC Emisor no existe", 7)];

        await Service().IssueAsync(SaleId, CompanyId);
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        _persisted!.Status.Should().Be(EcfStatus.Rejected);
        _persisted.VerdictNote.Should().Contain("El RNC Emisor no existe");
    }

    [Fact]
    public async Task RetrackAsync_ForASummary_AsksTheConsumptionHostForItsVerdict()
    {
        Given(Sale(), Company());

        await Service().IssueAsync(SaleId, CompanyId);
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        _dgii.StatusRequests.Should().Be(0);

        GivenDueForCheck(_persisted!);
        await Service().RetrackAsync(CompanyId);

        // A summary has no track id: the DGII knows it by the issuer, the
        // e-NCF and the security code of the invoice it summarizes.
        _dgii.StatusRequests.Should().Be(1);
        _dgii.ConsultedEncf.Should().Be("E320000000001");
        _dgii.ConsultedSecurityCode.Should().Be(_persisted!.SecurityCode);
        _dgii.ConsultedIssuer.Should().Be(IssuerRnc);
    }

    [Fact]
    public async Task ProcessPendingAsync_WithAConsumptionInvoiceAtTheLimit_KeepsThePathOfTheInvoice()
    {
        // The norm sends the invoice whole from RD$250,000 on: the summary
        // is only for the ones below it.
        var sale = SaleWithOneLine(250000m, TaxCode.Exento);
        Given(sale, Company());

        await Service().IssueAsync(SaleId, CompanyId);
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        _persisted!.Total.Should().Be(250000m);
        _dgii.SendRequests.Should().Be(1);
        _dgii.SummaryRequests.Should().Be(0);
    }

    [Fact]
    public async Task ProcessPendingAsync_WithAConsumptionInvoiceAboveTheLimit_KeepsThePathOfTheInvoice()
    {
        var sale = SaleWithOneLine(250000m, TaxCode.ItbisTasa1);
        Given(sale, Company());

        await Service().IssueAsync(SaleId, CompanyId);
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        _persisted!.Total.Should().Be(295000m);
        _dgii.SendRequests.Should().Be(1);
        _dgii.SummaryRequests.Should().Be(0);
    }

    [Fact]
    public async Task ProcessPendingAsync_ForASummaryWhoseAnswerWasLost_AsksTheDgiiBeforeItSendsItAgain()
    {
        Given(Sale(), Company());

        await Service().IssueAsync(SaleId, CompanyId);
        // The claim of the attempt adds one to the count of the attempts.
        _persisted!.AttemptCount = 2;
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        // The answer of the first attempt may have been lost: the DGII is
        // asked whether it has the summary before it is sent again, because
        // a second send of the same e-NCF would burn the number twice.
        _dgii.StatusRequests.Should().Be(1);
        _dgii.SummaryRequests.Should().Be(0);
        _persisted!.Status.Should().Be(EcfStatus.Accepted);
    }

    [Fact]
    public async Task RetrackAsync_ForASummaryTheDgiiDoesNotKnowYet_LeavesTheDocumentWaiting()
    {
        Given(Sale(), Company());
        _dgii.SummaryVerdict = DgiiVerdict.InProcess;

        await Service().IssueAsync(SaleId, CompanyId);
        GivenPending(_persisted!);
        await Service().ProcessPendingAsync(CompanyId);

        _dgii.ConsultedVerdict = DgiiVerdict.NotFound;
        GivenDueForCheck(_persisted!);
        await Service().RetrackAsync(CompanyId);

        // The DGII has not reported the summary yet: the document waits and
        // the question is asked again later.
        _persisted!.Status.Should().Be(EcfStatus.InProcess);
        _persisted.NextCheckAt.Should().NotBeNull();
    }

    [Fact]
    public async Task IssueAsync_WithAConsumptionInvoiceBelowTheLimit_RecordsTheTimbreOfTheSummary()
    {
        Given(Sale(), Company());

        await Service().IssueAsync(SaleId, CompanyId);

        // The QR of the printed representation points at the timbre of the
        // summary: that is the one the DGII answers.
        _persisted!.QrUrl.Should().StartWith("https://fc.dgii.gov.do/testecf/consultatimbrefc");
        _persisted.QrUrl.Should().Contain("encf=E320000000001");

        // The code of security travels escaped, because the query would
        // break with it raw: the value the query gives back is the code of
        // the invoice. The test does not compare it with the raw code,
        // because the code comes out of the signature and the characters it
        // happens to carry are not the same on every run.
        TheValueOfTheParameter("codigoseguridad", _persisted.QrUrl)
            .Should().Be(_persisted.SecurityCode);
    }

    [Fact]
    public async Task IssueAsync_WithAConsumptionInvoiceBelowTheLimit_EscapesTheSecurityCodeOfTheTimbre()
    {
        Given(Sale(), Company());

        await Service(ASignerThatSignsWith(PinnedSignatureValue).Object).IssueAsync(SaleId, CompanyId);

        // The code of security comes out of the signature, which is base64,
        // so it carries characters that would break the query if they
        // travelled raw: the timbre carries them escaped.
        _persisted!.SecurityCode.Should().Be(PinnedSecurityCode);
        _persisted.QrUrl.Should().Contain("codigoseguridad=a%2Fb%2Bc%3D");
        _persisted.QrUrl.Should().NotContain($"codigoseguridad={PinnedSecurityCode}");
    }

    [Fact]
    public async Task RetryAsync_ForASummaryThatWaitsForAReview_SignsTheInvoiceAgainAndTheSummaryFollows()
    {
        Given(Sale(), Company());

        var invoice = new ElectronicInvoice
        {
            Id = Guid.CreateVersion7(),
            CompanyId = CompanyId,
            SaleId = SaleId,
            ENCF = "E320000000001",
            DocumentType = EcfDocumentType.Consumer,
            IssuerTaxId = IssuerRnc,
            Status = EcfStatus.Draft,
            RequiresReview = true,
            VerdictNote = "The previous signature attempt failed."
        };

        _invoices.Setup(r => r.GetByCompanyAndIdAsync(CompanyId, invoice.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(invoice);

        var result = await Service().RetryAsync(invoice.Id, CompanyId);

        result.Should().NotBeNull();
        invoice.Status.Should().Be(EcfStatus.Signed);
        invoice.SignedXml.Should().NotBeEmpty();

        // The summary is built from what was signed, so it carries the
        // signature of the invoice that was signed again.
        GivenPending(invoice);
        await Service().ProcessPendingAsync(CompanyId);

        _dgii.SummaryRequests.Should().Be(1);
        _dgii.SummaryXml.Should().Contain($"<CodigoSeguridadeCF>{invoice.SecurityCode}</CodigoSeguridadeCF>");
    }

    private void Given(Sale sale, Company company)
    {
        _sales.Setup(r => r.GetSaleByIdAsync(sale.Id, It.IsAny<CancellationToken>())).ReturnsAsync(sale);
        _companies.Setup(r => r.GetCompanyByIdAsync(company.Id, It.IsAny<CancellationToken>())).ReturnsAsync(company);
        _invoices.Setup(r => r.GetBySaleIdAsync(sale.Id, It.IsAny<CancellationToken>())).ReturnsAsync((ElectronicInvoice?)null);
    }

    // The document the issue leaves behind is the one the queue takes.
    private void GivenPending(ElectronicInvoice invoice)
    {
        _invoices.Setup(i => i.GetPendingForEmissionAsync(
                CompanyId, It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([invoice]);

        _invoices.Setup(i => i.TryClaimAsync(
                CompanyId, It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        _invoices.Setup(i => i.GetByCompanyAndIdAsync(CompanyId, invoice.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(invoice);
    }

    private void GivenDueForCheck(ElectronicInvoice invoice)
    {
        _invoices.Setup(i => i.GetDueForCheckAsync(CompanyId, It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([invoice]);
    }

    private ElectronicInvoiceService Service(IEcfSigner? signer = null)
    {
        var realSigner = new XmlDsigEcfSigner();
        var authenticator = new DgiiAuthenticator(_dgii, realSigner, new DgiiTokenCache());

        return new ElectronicInvoiceService(
            _unitOfWork.Object,
            new EcfXmlWriter(),
            signer ?? realSigner,
            _certificates.Object,
            authenticator,
            _dgii,
            dgiiOptions: new DgiiOptions { Environment = DgiiEnvironment.PreCertification });
    }

    // The value of a parameter of the query, as the one who opens the URL
    // reads it: the URL carries it escaped.
    private static string TheValueOfTheParameter(string parameter, string url)
    {
        var query = url[(url.IndexOf('?') + 1)..];

        var pair = query.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Single(p => p.StartsWith($"{parameter}=", StringComparison.Ordinal));

        return Uri.UnescapeDataString(pair[(parameter.Length + 1)..]);
    }

    // A signer that signs with a fixed signature value, so the code of
    // security is the same on every run.
    private static Mock<IEcfSigner> ASignerThatSignsWith(string signatureValue)
    {
        var signer = new Mock<IEcfSigner>();

        signer.Setup(s => s.Sign(It.IsAny<string>(), It.IsAny<X509Certificate2>()))
            .Returns(
                "<ECF Signed=\"true\"><Signature xmlns=\"http://www.w3.org/2000/09/xmldsig#\">"
                + $"<SignatureValue>{signatureValue}</SignatureValue></Signature></ECF>");

        return signer;
    }

    private static Sale Sale()
    {
        var sale = new Sale
        {
            Id = SaleId,
            CompanyId = CompanyId,
            Code = "V-0001",
            Status = SaleStatus.Completed,
            DocumentType = EcfDocumentType.Consumer,
            CreatedAt = new DateTime(2026, 11, 4)
        };

        sale.AddItem(Guid.CreateVersion7(), "Café molido", 2, 100m, TaxCode.ItbisTasa1);

        return sale;
    }

    private static Sale SaleWithOneLine(decimal unitPrice, TaxCode taxCode)
    {
        var sale = Sale();
        sale.Items.Clear();
        sale.AddItem(Guid.CreateVersion7(), "Licuadora", 1, unitPrice, taxCode);

        return sale;
    }

    private static Company Company() => new()
    {
        Id = CompanyId,
        Name = "Distribuidora del Norte",
        LegalName = "Distribuidora del Norte SRL",
        TaxId = IssuerRnc,
        Address = "Calle Principal 1, Santo Domingo",
        Phone = "809-555-1234",
        Email = "facturacion@distribuidora.do"
    };

    private static X509Certificate2 CreateCertificate()
    {
        const string password = "volterp-test-password";

        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=Volterp Test Emisor, C=DO",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);

        var certificate = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddDays(-1),
            DateTimeOffset.UtcNow.AddDays(365));

        return X509CertificateLoader.LoadPkcs12(
            certificate.Export(X509ContentType.Pfx, password),
            password,
            X509KeyStorageFlags.EphemeralKeySet);
    }

    // The DGII as the tests see it: the seed, the token, the reception of
    // the invoice, the reception of the summary and the two consultations.
    private sealed class DgiiStub : IDgiiClient, IDgiiRfceClient
    {
        public DgiiVerdict SummaryVerdict { get; set; } = DgiiVerdict.Accepted;

        public DgiiVerdict ConsultedVerdict { get; set; } = DgiiVerdict.Accepted;

        public IReadOnlyList<DgiiMessage> SummaryMessages { get; set; } = [];

        public int SendRequests { get; private set; }
        public int SummaryRequests { get; private set; }
        public int StatusRequests { get; private set; }
        public string? SummaryXml { get; private set; }
        public string? ConsultedIssuer { get; private set; }
        public string? ConsultedEncf { get; private set; }
        public string? ConsultedSecurityCode { get; private set; }

        public Task<string> GetSeedAsync(CancellationToken cancellationToken = default)
            => Task.FromResult("<SemillaModel><valor>abc</valor><fecha>2019-03-13T14:33:32-04:00</fecha></SemillaModel>");

        public Task<DgiiToken> RequestTokenAsync(string signedSeedXml, CancellationToken cancellationToken = default)
            => Task.FromResult(new DgiiToken("jwt", DateTimeOffset.UtcNow.AddHours(1), DateTimeOffset.UtcNow));

        public Task<DgiiReceipt> SendElectronicInvoiceAsync(string signedEcfXml, string token, CancellationToken cancellationToken = default)
        {
            SendRequests++;

            return Task.FromResult(new DgiiReceipt("track-1", null, null));
        }

        public Task<DgiiStatus> GetStatusAsync(string trackId, string token, CancellationToken cancellationToken = default)
        {
            StatusRequests++;

            return Task.FromResult(new DgiiStatus(
                trackId, DgiiVerdict.Accepted, "Aceptado", IssuerRnc, "E320000000001", true, DateTimeOffset.UtcNow, []));
        }

        public Task<DgiiTrackLookup> GetTrackIdAsync(string issuerTaxId, string encf, string token, CancellationToken cancellationToken = default)
            => Task.FromResult(new DgiiTrackLookup("track-1", "Aceptado", DateTimeOffset.UtcNow));

        public Task<DgiiStatus> SendRfceAsync(string signedSummaryXml, string token, CancellationToken cancellationToken = default)
        {
            SummaryRequests++;
            SummaryXml = signedSummaryXml;

            return Task.FromResult(new DgiiStatus(
                null,
                SummaryVerdict,
                SummaryVerdict.ToString(),
                IssuerRnc,
                "E320000000001",
                true,
                DateTimeOffset.UtcNow,
                SummaryMessages));
        }

        public Task<DgiiStatus> GetRfceStatusAsync(
            string issuerTaxId,
            string encf,
            string securityCode,
            string token,
            CancellationToken cancellationToken = default)
        {
            StatusRequests++;
            ConsultedIssuer = issuerTaxId;
            ConsultedEncf = encf;
            ConsultedSecurityCode = securityCode;

            return Task.FromResult(new DgiiStatus(
                null,
                ConsultedVerdict,
                ConsultedVerdict.ToString(),
                issuerTaxId,
                encf,
                true,
                DateTimeOffset.UtcNow,
                SummaryMessages));
        }
    }
}

using System.Net;
using FluentAssertions;
using Volterp.ElectronicInvoicing.Dgii;
using Xunit;

namespace Volterp.ElectronicInvoicing.Tests.Dgii;

// The summary of a consumption invoice below RD$250,000 travels to the
// consumption host of the DGII: it is received there and its verdict is asked
// there. Every URL asserted here comes from the "Descripción Técnica
// Servicios DGII" and not from the client that implements it.
public class DgiiRfceClientTests
{
    [Theory]
    [InlineData(DgiiEnvironment.PreCertification, "testecf")]
    [InlineData(DgiiEnvironment.Certification, "certecf")]
    [InlineData(DgiiEnvironment.Production, "ecf")]
    public async Task SendRfceAsync_AsksTheEnvironmentTheClientIsConfiguredFor(
        DgiiEnvironment environment,
        string expectedSegment)
    {
        var handler = StubHttpMessageHandler.ReturningJson("""{"codigo":1,"estado":"Aceptado"}""");
        var client = CreateClient(handler, environment);

        await client.SendRfceAsync(Summary(), "jwt");

        // "Descripción Técnica Servicios DGII", p. 17:
        // POST https://fc.dgii.gov.do/{ambiente}/recepcionfc/api/recepcion/ecf
        handler.LastUri.Should().Be(
            $"https://fc.dgii.gov.do/{expectedSegment}/recepcionfc/api/recepcion/ecf");
    }

    [Fact]
    public async Task SendRfceAsync_SendsTheSignedSummaryAsTheXmlFieldOfAMultipartForm()
    {
        var handler = StubHttpMessageHandler.ReturningJson("""{"codigo":1,"estado":"Aceptado"}""");
        var client = CreateClient(handler);

        await client.SendRfceAsync(Summary(), "jwt");

        handler.LastMethod.Should().Be("POST");
        handler.LastAuthorization.Should().Be("bearer jwt");
        handler.LastContentType.Should().StartWith("multipart/form-data");
        handler.LastBody.Should().MatchRegex("name=\"?xml\"?");
        handler.LastBody.Should().Contain("<RFCE>");
    }

    [Fact]
    public async Task SendRfceAsync_NamesTheFileAfterTheIssuerAndTheEncf()
    {
        var handler = StubHttpMessageHandler.ReturningJson("""{"codigo":1,"estado":"Aceptado"}""");
        var client = CreateClient(handler);

        await client.SendRfceAsync(Summary(), "jwt");

        // p. 16: the files of the e-CF and of their summaries follow the same
        // standard of name, RNC + e-NCF.
        handler.LastBody.Should().Contain("101500018E320000000001.xml");
    }

    [Fact]
    public async Task SendRfceAsync_ReadsTheVerdictOfTheReception()
    {
        const string body =
            """{"codigo":1,"estado":"Aceptado","mensajes":[],"encf":"E320000000001","secuenciaUtilizada":true}""";
        var handler = StubHttpMessageHandler.ReturningJson(body);
        var client = CreateClient(handler);

        var answer = await client.SendRfceAsync(Summary(), "jwt");

        // The reception of a summary answers with its verdict: the host
        // validates it as it receives it.
        answer.Verdict.Should().Be(DgiiVerdict.Accepted);
        answer.StatusText.Should().Be("Aceptado");
        answer.Encf.Should().Be("E320000000001");
        answer.SequenceConsumed.Should().BeTrue();
        answer.Messages.Should().BeEmpty();

        // What the DGII answered travels with the document: the codes of its
        // messages only live in the body.
        answer.RawBody.Should().Be(body);
    }

    [Fact]
    public async Task SendRfceAsync_ReadsTheRejectionWithTheReasonOfTheDgii()
    {
        var handler = StubHttpMessageHandler.ReturningJson(
            """{"codigo":2,"estado":"Rechazado","mensajes":[{"valor":"El RNC Emisor no existe","codigo":7}],"encf":"E320000000001","secuenciaUtilizada":true}""");
        var client = CreateClient(handler);

        var answer = await client.SendRfceAsync(Summary(), "jwt");

        answer.Verdict.Should().Be(DgiiVerdict.Rejected);
        answer.Messages.Should().ContainSingle(message => message.Code == 7 && message.Value == "El RNC Emisor no existe");
    }

    [Fact]
    public async Task SendRfceAsync_WhenTheDgiiFails_ThrowsWithTheBodyItSent()
    {
        var handler = StubHttpMessageHandler.ReturningText("no disponible", HttpStatusCode.ServiceUnavailable);
        var client = CreateClient(handler);

        var act = () => client.SendRfceAsync(Summary(), "jwt");

        var exception = await act.Should().ThrowAsync<DgiiException>();
        exception.Which.RawBody.Should().Be("no disponible");
        exception.Which.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task GetRfceStatusAsync_AsksTheConsumptionHostForTheVerdictOfTheSummary()
    {
        var handler = StubHttpMessageHandler.ReturningJson(
            """{"rnc":"101500018","encf":"E320000000001","secuenciaUtilizada":true,"codigo":1,"estado":"Aceptado","mensajes":[]}""");
        var client = CreateClient(handler);

        await client.GetRfceStatusAsync("101500018", "E320000000001", "BoXjC8", "jwt");

        // "Descripción Técnica Servicios DGII", p. 20:
        // GET {host}/{ambiente}/consultarfce/api/Consultas/Consulta
        //      ?RNC_Emisor=&ENCF=&Cod_Seguridad_eCF=
        handler.LastMethod.Should().Be("GET");
        handler.LastUri.Should().Be(
            "https://fc.dgii.gov.do/testecf/consultarfce/api/Consultas/Consulta"
            + "?RNC_Emisor=101500018&ENCF=E320000000001&Cod_Seguridad_eCF=BoXjC8");
        handler.LastAuthorization.Should().Be("bearer jwt");
    }

    [Fact]
    public async Task GetRfceStatusAsync_ReadsTheVerdictAndTheMessages()
    {
        var handler = StubHttpMessageHandler.ReturningJson(
            """{"rnc":"101500018","encf":"E320000000001","secuenciaUtilizada":false,"codigo":2,"estado":"Rechazado","mensajes":[{"valor":"El resumen no cumple con el formato","codigo":3}]}""");
        var client = CreateClient(handler);

        var status = await client.GetRfceStatusAsync("101500018", "E320000000001", "BoXjC8", "jwt");

        status.Verdict.Should().Be(DgiiVerdict.Rejected);
        status.Rnc.Should().Be("101500018");
        status.Encf.Should().Be("E320000000001");
        status.SequenceConsumed.Should().BeFalse();
        status.Messages.Should().ContainSingle(message => message.Code == 3);
    }

    [Fact]
    public async Task GetRfceStatusAsync_ReadsTheConditionalAcceptanceThatTheCodeDoesNotName()
    {
        // The note of p. 21-22 lets the service show a summary that was
        // accepted with an observation and publishes no code for that state:
        // the state itself decides.
        var handler = StubHttpMessageHandler.ReturningJson(
            """{"rnc":"101500018","encf":"E320000000001","secuenciaUtilizada":true,"codigo":"0","estado":"Aceptado condicional","mensajes":[]}""");
        var client = CreateClient(handler);

        var status = await client.GetRfceStatusAsync("101500018", "E320000000001", "BoXjC8", "jwt");

        status.Verdict.Should().Be(DgiiVerdict.AcceptedConditionally);
    }

    [Fact]
    public async Task GetRfceStatusAsync_WhenTheSummaryIsNotInTheRecords_SaysItWasNotFound()
    {
        var handler = StubHttpMessageHandler.ReturningJson(
            """{"rnc":"101500018","encf":"E320000000001","secuenciaUtilizada":false,"codigo":0,"estado":"No encontrado","mensajes":[]}""");
        var client = CreateClient(handler);

        var status = await client.GetRfceStatusAsync("101500018", "E320000000001", "BoXjC8", "jwt");

        status.Verdict.Should().Be(DgiiVerdict.NotFound);
    }

    [Fact]
    public async Task GetRfceStatusAsync_WhenTheDgiiFails_ThrowsWithTheBodyItSent()
    {
        var handler = StubHttpMessageHandler.ReturningText("no disponible", HttpStatusCode.ServiceUnavailable);
        var client = CreateClient(handler);

        var act = () => client.GetRfceStatusAsync("101500018", "E320000000001", "BoXjC8", "jwt");

        var exception = await act.Should().ThrowAsync<DgiiException>();
        exception.Which.RawBody.Should().Be("no disponible");
    }

    [Fact]
    public async Task TheSummaryTravelsToTheConsumptionHostAndNotToTheHostOfTheTaxpayer()
    {
        // They are two hosts of the DGII: the summary is received in the one
        // of the consumption and the e-CF in the one of the taxpayer.
        var handler = StubHttpMessageHandler.ReturningJson("""{"codigo":1,"estado":"Aceptado"}""");
        var client = CreateClient(handler);

        await client.SendRfceAsync(Summary(), "jwt");

        handler.LastUri.Should().StartWith("https://fc.dgii.gov.do/");
        handler.LastUri.Should().NotContain("ecf.dgii.gov.do/recepcion");
    }

    [Fact]
    public async Task TheConsumptionHostIsTheOneTheOptionsName()
    {
        var handler = StubHttpMessageHandler.ReturningJson("""{"codigo":1,"estado":"Aceptado"}""");
        var httpClient = new HttpClient(handler);
        var client = new DgiiClient(httpClient, new DgiiOptions
        {
            Environment = DgiiEnvironment.PreCertification,
            ConsumptionBaseUrl = "https://consumo.local"
        });

        await client.SendRfceAsync(Summary(), "jwt");

        handler.LastUri.Should().StartWith("https://consumo.local/testecf/recepcionfc/");
    }

    private static string Summary()
        => "<RFCE><Encabezado><IdDoc><TipoeCF>32</TipoeCF><eNCF>E320000000001</eNCF></IdDoc>"
           + "<Emisor><RNCEmisor>101500018</RNCEmisor></Emisor></Encabezado></RFCE>";

    private static DgiiClient CreateClient(
        StubHttpMessageHandler handler,
        DgiiEnvironment environment = DgiiEnvironment.PreCertification)
    {
        var httpClient = new HttpClient(handler);
        return new DgiiClient(httpClient, new DgiiOptions { Environment = environment });
    }
}

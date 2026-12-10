using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace Volterp.ElectronicInvoicing.Dgii;

// The transport of the summary of a consumption invoice below RD$250,000.
//
// It is a service of the consumption host of the DGII and not of the host of
// the taxpayer, so it has a contract of its own: the summary is received
// there and its verdict is asked there.
public interface IDgiiRfceClient
{
    /// <summary>
    /// Sends the signed summary of a consumption invoice to the consumption
    /// host of the DGII. The answer is the verdict: the host validates the
    /// summary as it receives it.
    /// </summary>
    Task<DgiiStatus> SendRfceAsync(string signedSummaryXml, string token, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asks the consumption host for the verdict of a summary. A summary has
    /// no track id: the DGII knows it by the issuer, the e-NCF and the
    /// security code of the invoice it summarizes.
    /// </summary>
    Task<DgiiStatus> GetRfceStatusAsync(
        string issuerTaxId,
        string encf,
        string securityCode,
        string token,
        CancellationToken cancellationToken = default);
}

// Every DGII service lives under its own path segment of the same host, and the
// environment is the segment right after it: testecf, certecf or ecf.
public sealed class DgiiClient(HttpClient httpClient, DgiiOptions options) : IDgiiClient, IDgiiRfceClient
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    // p. 17: POST {host}/{ambiente}/recepcionfc/api/recepcion/ecf
    private const string ReceiveRfce = "recepcionfc/api/recepcion/ecf";

    // p. 20: GET {host}/{ambiente}/consultarfce/api/Consultas/Consulta
    private const string ConsultRfce = "consultarfce/api/Consultas/Consulta";

    private readonly HttpClient _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
    private readonly DgiiOptions _options = options ?? throw new ArgumentNullException(nameof(options));

    public async Task<string> GetSeedAsync(CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, BuildUrl(DgiiEndpoints.Seed));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new DgiiException(
                $"The DGII refused to hand out a seed ({response.StatusCode}).",
                body,
                statusCode: response.StatusCode);

        return body;
    }

    public async Task<DgiiToken> RequestTokenAsync(string signedSeedXml, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signedSeedXml);

        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUrl(DgiiEndpoints.ValidateSeed));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Content = BuildXmlForm(signedSeedXml, ResponseFileName());

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new DgiiException(
                $"The DGII rejected the signed seed ({response.StatusCode}).",
                body,
                statusCode: response.StatusCode);

        var parsed = Deserialize<DgiiTokenResponse>(body, "token");
        if (string.IsNullOrWhiteSpace(parsed.Token))
            throw new DgiiException("The DGII answered the seed without a token.", body);

        return new DgiiToken(
            parsed.Token,
            ParseDate(parsed.Expira),
            ParseDate(parsed.Expedido));
    }

    public async Task<DgiiReceipt> SendElectronicInvoiceAsync(string signedEcfXml, string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signedEcfXml);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUrl(DgiiEndpoints.ReceiveElectronicInvoice));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("Authorization", $"bearer {token}");
        request.Content = BuildXmlForm(signedEcfXml, EcfFileName(signedEcfXml));

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new DgiiException(
                $"The DGII rejected the e-CF file ({response.StatusCode}).",
                body,
                statusCode: response.StatusCode);

        var parsed = Deserialize<DgiiReceiptResponse>(body, "acknowledgement");

        return new DgiiReceipt(parsed.TrackId, parsed.Error, parsed.Message) { RawBody = body };
    }

    public async Task<DgiiStatus> GetStatusAsync(string trackId, string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(trackId);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        var url = BuildUrl(DgiiEndpoints.StatusByTrackId)
                  + "?trackid=" + Uri.EscapeDataString(trackId);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("Authorization", $"bearer {token}");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new DgiiException(
                $"The DGII failed to answer the status of {trackId} ({response.StatusCode}).",
                body,
                statusCode: response.StatusCode);

        var parsed = Deserialize<DgiiStatusResponse>(body, "status");

        return StatusOf(parsed, body);
    }

    public async Task<DgiiTrackLookup> GetTrackIdAsync(string issuerTaxId, string encf, string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issuerTaxId);
        ArgumentException.ThrowIfNullOrWhiteSpace(encf);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        var url = BuildUrl(DgiiEndpoints.TrackIdByEncf)
                  + "?rncemisor=" + Uri.EscapeDataString(issuerTaxId)
                  + "&encf=" + Uri.EscapeDataString(encf);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("Authorization", $"bearer {token}");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new DgiiException(
                $"The DGII failed to answer for the e-CF {encf} ({response.StatusCode}).",
                body,
                statusCode: response.StatusCode);

        var parsed = Deserialize<DgiiTrackLookupResponse>(body, "track id");

        return new DgiiTrackLookup(parsed.TrackId, parsed.Estado, ParseDate(parsed.FechaRecepcion));
    }

    public async Task<DgiiRangeAnnulmentAnswer> AnnulRangesAsync(string signedAnecfXml, string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signedAnecfXml);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUrl(DgiiEndpoints.AnnulRanges));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("Authorization", $"bearer {token}");
        request.Content = BuildXmlForm(signedAnecfXml, ResponseFileName());

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new DgiiException(
                $"The DGII rejected the annulment of the ranges ({response.StatusCode}).",
                body,
                statusCode: response.StatusCode);

        var parsed = Deserialize<DgiiRangeAnnulmentResponse>(body, "annulment");

        return new DgiiRangeAnnulmentAnswer(
            parsed.Rnc,
            parsed.Codigo,
            parsed.Nombre,
            parsed.Mensajes ?? [])
        { RawBody = body };
    }

    public async Task<DgiiStatus> SendRfceAsync(string signedSummaryXml, string token, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(signedSummaryXml);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        using var request = new HttpRequestMessage(HttpMethod.Post, ConsumptionUrl(ReceiveRfce));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("Authorization", $"bearer {token}");
        request.Content = BuildXmlForm(signedSummaryXml, EcfFileName(signedSummaryXml));

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new DgiiException(
                $"The DGII rejected the summary of the consumption invoice ({response.StatusCode}).",
                body,
                statusCode: response.StatusCode);

        // The reception of a summary answers with the verdict: the host
        // validates it as it receives it, and there is no track id after it.
        var parsed = Deserialize<DgiiStatusResponse>(body, "summary of the consumption invoice");

        return StatusOf(parsed, body);
    }

    public async Task<DgiiStatus> GetRfceStatusAsync(
        string issuerTaxId,
        string encf,
        string securityCode,
        string token,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issuerTaxId);
        ArgumentException.ThrowIfNullOrWhiteSpace(encf);
        ArgumentException.ThrowIfNullOrWhiteSpace(securityCode);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        var url = ConsumptionUrl(ConsultRfce)
                  + "?RNC_Emisor=" + Uri.EscapeDataString(issuerTaxId)
                  + "&ENCF=" + Uri.EscapeDataString(encf)
                  + "&Cod_Seguridad_eCF=" + Uri.EscapeDataString(securityCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("Authorization", $"bearer {token}");

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
            throw new DgiiException(
                $"The DGII failed to answer the state of the summary {encf} ({response.StatusCode}).",
                body,
                statusCode: response.StatusCode);

        var parsed = Deserialize<DgiiStatusResponse>(body, "summary of the consumption invoice");

        return StatusOf(parsed, body);
    }

    private string BuildUrl(string relativePath)
    {
        var baseUrl = _options.BaseUrl.TrimEnd('/');
        return $"{baseUrl}/{_options.Environment.ToPathSegment()}/{relativePath}";
    }

    // The consumption services live in a host of their own, with the same
    // environment segment ("Descripción Técnica Servicios DGII", p. 16-17).
    private string ConsumptionUrl(string relativePath)
    {
        var baseUrl = _options.ConsumptionBaseUrl.TrimEnd('/');
        return $"{baseUrl}/{_options.Environment.ToPathSegment()}/{relativePath}";
    }

    private static DgiiStatus StatusOf(DgiiStatusResponse parsed, string body)
    {
        var messages = parsed.Mensajes?
            .Select(m => new DgiiMessage(m.Value, m.Code))
            .ToList() ?? [];

        return new DgiiStatus(
            parsed.TrackId,
            VerdictOf(parsed.Codigo, parsed.Estado),
            parsed.Estado,
            parsed.Rnc,
            parsed.Encf,
            parsed.SecuenciaUtilizada,
            ParseDate(parsed.FechaRecepcion),
            messages)
        { RawBody = body };
    }

    // The codes the DGII publishes for the verdict ("Descripción Técnica
    // Servicios DGII", p. 25 for the e-CF and p. 21 for the summary). The
    // conditional acceptance of a summary is the exception: the note of p. 21
    // names the state but publishes no code for it, so the state itself
    // decides when the code does not name it.
    private static DgiiVerdict VerdictOf(int code, string? estado)
    {
        if (estado is not null && estado.Contains("condicional", StringComparison.OrdinalIgnoreCase))
            return DgiiVerdict.AcceptedConditionally;

        return code switch
        {
            1 => DgiiVerdict.Accepted,
            2 => DgiiVerdict.Rejected,
            3 => DgiiVerdict.InProcess,
            4 => DgiiVerdict.AcceptedConditionally,
            _ => DgiiVerdict.NotFound
        };
    }

    // The DGII takes the XML as a multipart file named xml, typed as text/xml.
    // The name of the file is part of the contract: the seed is named
    // response_{timestamp}.xml and a document RNC{e-NCF}.xml.
    private static MultipartFormDataContent BuildXmlForm(string xml, string fileName)
    {
        var form = new MultipartFormDataContent();
        var content = new ByteArrayContent(Encoding.UTF8.GetBytes(xml));
        content.Headers.ContentType = new MediaTypeHeaderValue("text/xml");
        form.Add(content, "xml", fileName);
        return form;
    }

    // The name of a file that is not named after an e-NCF: the seed and the
    // annulment of the ranges take the shape of the response.
    private static string ResponseFileName()
        => $"response_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}.xml";

    // The name the DGII expects for a document: the issuer RNC followed by the
    // e-NCF, as the "Descripción Técnica Servicios DGII" says.
    private static string EcfFileName(string xml)
    {
        var document = XDocument.Parse(xml);

        var issuer = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "RNCEmisor")?.Value;
        var encf = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "eNCF")?.Value
                   ?? document.Descendants().FirstOrDefault(e => e.Name.LocalName == "NcfElectronico")?.Value;

        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(encf))
            throw new DgiiException("The document has no issuer RNC and e-NCF to name the file with.");

        return $"{issuer}{encf}.xml";
    }

    private static T Deserialize<T>(string body, string what)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<T>(body, Json);
            if (parsed is null)
                throw new DgiiException($"The DGII answered the {what} with an empty body.", body);

            return parsed;
        }
        catch (JsonException exception)
        {
            throw new DgiiException($"The DGII answered the {what} with a body that is not the expected JSON.", body, exception);
        }
    }

    // A date we cannot read must not cost us the whole answer.
    private static DateTimeOffset? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        return DateTimeOffset.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var parsed)
            ? parsed
            : null;
    }
}

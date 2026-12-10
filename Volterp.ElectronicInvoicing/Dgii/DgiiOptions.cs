using Volterp.ElectronicInvoicing.Qr;

namespace Volterp.ElectronicInvoicing.Dgii;

/// <summary>
/// Where the DGII client talks to and which environment it talks to.
/// </summary>
public sealed class DgiiOptions
{
    /// <summary>The configuration section the host binds the options from.</summary>
    public const string SectionName = "Dgii";

    /// <summary>The DGII host. Every service lives under it, one path segment per service.</summary>
    public string BaseUrl { get; set; } = "https://ecf.dgii.gov.do";

    /// <summary>
    /// The host of the consumption services of the DGII. The summary of a
    /// consumption invoice below RD$250,000 does not travel to the host of
    /// the taxpayer: it travels here, and it is asked about there
    /// ("Descripción Técnica Servicios DGII", p. 16-17 and p. 19-20).
    /// </summary>
    public string ConsumptionBaseUrl { get; set; } = EcfVerificationUrl.ConsumptionHost;

    /// <summary>
    /// Pre-certification by default: sending to production before the client is
    /// certified would burn real sequences.
    /// </summary>
    public DgiiEnvironment Environment { get; set; } = DgiiEnvironment.PreCertification;
}

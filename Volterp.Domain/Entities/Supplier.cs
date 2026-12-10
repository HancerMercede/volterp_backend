using Volterp.Domain.Abstractions;
using Volterp.Domain.ValueObjects;

namespace Volterp.Domain.Entities;

public class Supplier : AuditEntity, ITenantScoped
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public Guid CompanyId { get; set; }
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// The RNC or cédula of the supplier: the format 606 reports it in its
    /// first two casillas. The type of the identification is not stored: it
    /// is derived when the report is read.
    /// </summary>
    public string? TaxId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string ContactPerson { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public Company Company { get; set; } = null!;

    public void Activate() => IsActive = true;
    public void Deactivate() => IsActive = false;

    public void UpdateEmail(Email email) => Email = email.Value;
    public void UpdatePhone(string? phone) => Phone = phone ?? string.Empty;
}
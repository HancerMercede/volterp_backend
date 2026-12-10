using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.SupplierDtos;

public record UpdateSupplierRequest
{
    public Guid Id { get; set; }

    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Category { get; set; }
    public string? ContactPerson { get; set; }
    public string? ImageUrl { get; set; }
    public string? Code { get; set; }

    /// <summary>
    /// The RNC or cedula of the supplier: the format 606 reports it in its
    /// first two casillas. The type of the identification is not stored: it
    /// is derived when the report is read.
    /// </summary>
    public string? TaxId { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime? UpdatedAt { get; set; }
}

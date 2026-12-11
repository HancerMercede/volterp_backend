using Volterp.Application.Helpers;
using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.SupplierDtos;

public record SupplierCreateDto:IMapTo<Supplier>
{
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
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    public Supplier MapTo()
    {
        // CompanyId is NOT copied here — SupplierService.CreateSupplierAsync sets
        // it from the companyId parameter (which the controller reads from the JWT).
        // Code is copied as requested; SupplierService.CreateSupplierAsync resolves it
        // (user code or generated sequence) and validates its uniqueness.
        // TaxId is copied as requested; SupplierService keeps it in the form the
        // project uses everywhere (the value object decides what a tax id is).
        return new Domain.Entities.Supplier
        {
            Name = Name,
            Email = Email,
            Phone = Phone,
            Address = Address,
            Category = Category,
            ContactPerson = ContactPerson,
            ImageUrl = ImageUrl,
            TaxId = TaxId,
            IsActive = IsActive,
            // The dates of the request arrive without a time zone: they are
            // re-tagged as UTC before they reach the database.
            CreatedAt = CreatedAt.AsUtc(),
            UpdatedAt = UpdatedAt.AsUtc(),
            Code = Code?.Trim() ?? string.Empty
        };
    }
}
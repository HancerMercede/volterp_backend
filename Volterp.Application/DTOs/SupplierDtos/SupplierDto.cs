using Volterp.Domain.Entities;

namespace Volterp.Application.DTOs.SupplierDtos;

public record SupplierDto:IMapFrom<Supplier>
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;

    public Guid CompanyId { get; set; }
    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Category { get; set; }
    public string? ContactPerson { get; set; }
    public string? ImageUrl { get; set; }

    /// <summary>
    /// The RNC or cedula of the supplier: the format 606 reports it in its
    /// first two casillas. The type of the identification is not stored: it
    /// is derived when the report is read.
    /// </summary>
    public string? TaxId { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime? CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; }

    public void MapFrom(Supplier source)
    {
        Id = source.Id;
        CompanyId = source.CompanyId;
        Code = source.Code;
        Name = source.Name;
        Email = source.Email;
        Phone = source.Phone;
        Address = source.Address;
        Category = source.Category;
        ContactPerson = source.ContactPerson;
        ImageUrl = source.ImageUrl;
        TaxId = source.TaxId;
        IsActive = source.IsActive;
        CreatedAt = source.CreatedAt;
        UpdatedAt = source.UpdatedAt;
    }
}

using System.ComponentModel.DataAnnotations;

namespace ShopSphere.Application.DTOs.Orders;

public class AddressDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Line1 { get; set; } = string.Empty;
    public string? Line2 { get; set; }
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

// Used for "add" and "edit".
public class AddressRequest
{
    [Required(ErrorMessage = "Full name is required."), MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Phone is required.")]
    [RegularExpression(@"^[0-9]{10}$", ErrorMessage = "Phone must be 10 digits.")]
    public string Phone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Address line 1 is required."), MaxLength(200)]
    public string Line1 { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Line2 { get; set; }

    [Required(ErrorMessage = "City is required."), MaxLength(100)]
    public string City { get; set; } = string.Empty;

    [Required(ErrorMessage = "State is required."), MaxLength(100)]
    public string State { get; set; } = string.Empty;

    [Required(ErrorMessage = "PIN code is required.")]
    [RegularExpression(@"^[0-9]{6}$", ErrorMessage = "PIN code must be 6 digits.")]
    public string PostalCode { get; set; } = string.Empty;

    public bool IsDefault { get; set; }
}

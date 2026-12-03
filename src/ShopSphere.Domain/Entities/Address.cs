using ShopSphere.Domain.Common;

namespace ShopSphere.Domain.Entities;

// A saved address of a customer (used for shipping and billing).
public class Address : BaseEntity
{
    public int UserId { get; set; }

    public string FullName { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string Line1 { get; set; } = string.Empty;

    public string? Line2 { get; set; }

    public string City { get; set; } = string.Empty;

    public string State { get; set; } = string.Empty;

    public string PostalCode { get; set; } = string.Empty;

    public string Country { get; set; } = "India";

    public bool IsDefault { get; set; }

    // The address as one line of text. We copy this text into the order.
    public string ToSingleLine()
    {
        string line2 = string.IsNullOrWhiteSpace(Line2) ? "" : $", {Line2}";
        return $"{Line1}{line2}, {City}, {State} - {PostalCode}, {Country}";
    }
}

using System.ComponentModel.DataAnnotations;
using TabulaWMS.Constants;

namespace TabulaWMS.Models;

public class Order
{
    public Guid Id { get; set; } = Guid.NewGuid();

    [Required]
    [StringLength(32)]
    public string Status { get; set; } = OrderStatuses.Pending;

    [Required]
    [StringLength(150)]
    public string CustomerName { get; set; } = string.Empty;

    [EmailAddress]
    [StringLength(254)]
    public string? CustomerEmail { get; set; }

    [StringLength(32)]
    public string? CustomerPhoneNumber { get; set; }

    [Required]
    [StringLength(200)]
    public string AddressLine1 { get; set; } = string.Empty;

    [StringLength(200)]
    public string? AddressLine2 { get; set; }

    [Required]
    [StringLength(100)]
    public string City { get; set; } = string.Empty;

    [StringLength(100)]
    public string? StateProvince { get; set; }

    [StringLength(20)]
    public string? PostalCode { get; set; }

    [Required]
    [StringLength(100)]
    public string Country { get; set; } = string.Empty;

    [Required]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}

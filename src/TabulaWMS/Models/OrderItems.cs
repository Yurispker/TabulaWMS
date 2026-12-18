using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace TabulaWMS.Models;

[Index(nameof(OrderId), nameof(ProductId), IsUnique = true)]
public class OrderItem
{
    public int Id { get; set; }

    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;

    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;

    [Range(1, int.MaxValue, ErrorMessage = "Quantity must be greater than 0.")]
    public int Quantity { get; set; } = 1;

    [Required]
    [StringLength(10)]
    public string SKU { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string Name { get; set; } = string.Empty;

    [Range(0.0, double.MaxValue, ErrorMessage = "Unit price must be greater than or equal to 0.")]
    public decimal UnitPrice { get; set; }
}

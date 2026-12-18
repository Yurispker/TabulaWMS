using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace TabulaWMS.Models;

[Index(nameof(OrderId), nameof(ChangedAt))]
public class OrderAuditLog
{
    public long Id { get; set; }

    public Guid OrderId { get; set; }
    public Order Order { get; set; } = null!;

    [Required]
    [StringLength(32)]
    public string EntityType { get; set; } = string.Empty;

    [StringLength(128)]
    public string? EntityId { get; set; }

    [Required]
    [StringLength(16)]
    public string Action { get; set; } = string.Empty;

    public string? OldValues { get; set; }

    public string? NewValues { get; set; }

    [StringLength(256)]
    public string? ChangedBy { get; set; }

    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

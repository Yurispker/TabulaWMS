using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using TabulaWMS.Models;
using TabulaWMS.Services;
using Npgsql;

namespace TabulaWMS.Data;

public class TabulaContext : IdentityDbContext<User, IdentityRole, string>
{
    private readonly ITenantService _tenantService;
    private readonly IConfiguration _configuration;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public TabulaContext(
        DbContextOptions<TabulaContext> options,
        ITenantService tenantService,
        IConfiguration configuration,
        IHttpContextAccessor httpContextAccessor) : base(options)
    {
        _tenantService = tenantService;
        _configuration = configuration;
        _httpContextAccessor = httpContextAccessor;
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderAuditLog> OrderAuditLogs => Set<OrderAuditLog>();
    public DbSet<TenantUserDirectory> TenantUserDirectories { get; set; } = null!;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {

        base.OnConfiguring(optionsBuilder);

        // Dynamically shift the PostgreSQL search path based on the resolved tenant header
        var baseConnString = _configuration.GetConnectionString("DefaultConnection");
        var tenantId = _tenantService.GetTenantId();

        var builder = new NpgsqlConnectionStringBuilder(baseConnString);
        builder.SearchPath = string.IsNullOrEmpty(tenantId) ? "public" : $"{tenantId}, public";

        optionsBuilder.UseNpgsql(builder.ConnectionString);
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Build db tables (including ASP.NET Core Identity tables)
        base.OnModelCreating(builder);

        // Product rules
        builder.Entity<Product>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.SKU).IsRequired();
            entity.Property(p => p.IsDeleted).HasDefaultValue(false);
            entity.HasIndex(p => p.SKU).IsUnique(); // Duplicate SKUs are blocked
        });

        // Order rules
        builder.Entity<Order>(entity =>
        {
            entity.HasKey(o => o.Id);
        });

        builder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(item => item.Id);
            entity.HasOne(item => item.Order)
                .WithMany()
                .HasForeignKey(item => item.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.Product)
                .WithMany()
                .HasForeignKey(item => item.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<OrderAuditLog>(entity =>
        {
            entity.HasKey(log => log.Id);
            entity.Property(log => log.OldValues).HasColumnType("jsonb");
            entity.Property(log => log.NewValues).HasColumnType("jsonb");
            entity.HasOne(log => log.Order)
                .WithMany()
                .HasForeignKey(log => log.OrderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // User rules
        builder.Entity<User>(entity =>
        {
            entity.Property(u => u.Name).IsRequired();
            entity.Property(u => u.Role).IsRequired();
            entity.Property(u => u.CreatedBy).IsRequired();
        });

        //Email lookup table for tenant-user mapping
        builder.Entity<TenantUserDirectory>(entity => 
        {
            entity.ToTable("TenantUserDirectory", "public"); // Ensure this table is always in the public schema
            entity.HasKey(t => t.Email);
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareOrderAudit();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        PrepareOrderAudit();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void PrepareOrderAudit()
    {
        ChangeTracker.DetectChanges();

        var changedEntries = ChangeTracker.Entries()
            .Where(entry =>
                (entry.Entity is Order || entry.Entity is OrderItem) &&
                entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        if (changedEntries.Count == 0)
        {
            return;
        }

        var changedAt = DateTime.UtcNow;
        foreach (var entry in changedEntries)
        {
            var orderId = GetOrderId(entry);
            if (orderId == Guid.Empty)
            {
                throw new InvalidOperationException("Order changes must be associated with a valid order ID.");
            }

            var action = entry.State switch
            {
                EntityState.Added => "Created",
                EntityState.Modified => "Updated",
                EntityState.Deleted => "Deleted",
                _ => throw new InvalidOperationException($"Unexpected order entity state: {entry.State}.")
            };

            OrderAuditLogs.Add(new OrderAuditLog
            {
                OrderId = orderId,
                EntityType = entry.Entity is Order ? nameof(Order) : nameof(OrderItem),
                EntityId = GetEntityId(entry),
                Action = action,
                OldValues = entry.State == EntityState.Added
                    ? null
                    : GetAuditValues(entry, useOriginalValues: true),
                NewValues = entry.State == EntityState.Deleted
                    ? null
                    : GetAuditValues(entry, useOriginalValues: false),
                ChangedBy = GetCurrentActor(),
                ChangedAt = changedAt
            });

            if (entry.Entity is Order order && entry.State == EntityState.Modified)
            {
                order.UpdatedAt = changedAt;
                entry.Property(nameof(Order.UpdatedAt)).IsModified = true;
            }
        }

        foreach (var orderId in changedEntries
                     .Where(entry => entry.Entity is OrderItem)
                     .Select(GetOrderId)
                     .Distinct())
        {
            UpdateOrderTimestamp(orderId, changedAt);
        }
    }

    private void UpdateOrderTimestamp(Guid orderId, DateTime updatedAt)
    {
        var trackedOrder = ChangeTracker.Entries<Order>()
            .FirstOrDefault(entry => entry.Entity.Id == orderId);

        if (trackedOrder is not null)
        {
            if (trackedOrder.State is EntityState.Added or EntityState.Deleted)
            {
                return;
            }

            trackedOrder.Entity.UpdatedAt = updatedAt;
            trackedOrder.Property(order => order.UpdatedAt).IsModified = true;
            return;
        }

        var orderEntry = Orders.Attach(new Order { Id = orderId });
        var updatedAtProperty = orderEntry.Property(order => order.UpdatedAt);
        updatedAtProperty.CurrentValue = updatedAt;
        updatedAtProperty.IsModified = true;
    }

    private static Guid GetOrderId(EntityEntry entry) =>
        entry.Entity switch
        {
            Order order => order.Id,
            OrderItem item => item.OrderId != Guid.Empty ? item.OrderId : item.Order?.Id ?? Guid.Empty,
            _ => Guid.Empty
        };

    private static string? GetEntityId(EntityEntry entry)
    {
        var primaryKey = entry.Metadata.FindPrimaryKey();
        if (primaryKey is null)
        {
            return null;
        }

        var keyValues = primaryKey.Properties
            .Select(property => entry.Property(property.Name).CurrentValue)
            .ToArray();

        if (entry.State == EntityState.Added && keyValues.Any(value => value is int id && id == 0))
        {
            return null;
        }

        return string.Join(",", keyValues);
    }

    private static string? GetAuditValues(EntityEntry entry, bool useOriginalValues)
    {
        var properties = entry.Properties
            .Where(property => entry.State != EntityState.Modified || property.IsModified)
            .ToDictionary(
                property => property.Metadata.Name,
                property => useOriginalValues ? property.OriginalValue : property.CurrentValue);

        return properties.Count == 0 ? null : JsonSerializer.Serialize(properties);
    }

    private string? GetCurrentActor()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        return user?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user?.FindFirstValue(ClaimTypes.Email)
            ?? user?.FindFirstValue(ClaimTypes.Name);
    }
}
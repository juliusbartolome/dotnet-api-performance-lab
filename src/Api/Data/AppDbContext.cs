using DotNetApiPerformanceLab.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace DotNetApiPerformanceLab.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(180).IsRequired();
            entity.Property(x => x.Region).HasMaxLength(40).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(40).IsRequired();
            entity.Property(x => x.TotalAmount).HasColumnType("decimal(18,2)");
            entity.HasOne(x => x.Customer)
                .WithMany(x => x.Orders)
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(x => new { x.Status, x.CreatedAt, x.Id })
                .HasDatabaseName("IX_Orders_Status_CreatedAt_Id");
            entity.HasIndex(x => new { x.CustomerId, x.CreatedAt, x.Id })
                .HasDatabaseName("IX_Orders_CustomerId_CreatedAt_Id");
            entity.HasIndex(x => x.TotalAmount)
                .HasDatabaseName("IX_Orders_TotalAmount");
        });

        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ProductSku).HasMaxLength(80).IsRequired();
            entity.Property(x => x.UnitPrice).HasColumnType("decimal(18,2)");
            entity.HasOne(x => x.Order)
                .WithMany(x => x.Items)
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.OrderId)
                .HasDatabaseName("IX_OrderItems_OrderId");
        });
    }
}

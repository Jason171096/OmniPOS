using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Features.CashRegister;
using OmniPOS.Api.Features.Categories;
using OmniPOS.Api.Features.Inventory;
using OmniPOS.Api.Features.Products;
using OmniPOS.Api.Features.Sales;
using OmniPOS.Api.Features.Stores;

namespace OmniPOS.Api.Infrastructure.Persistence;

public sealed class OmniPosDbContext(DbContextOptions<OmniPosDbContext> options) : DbContext(options)
{
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StoreInventory> StoreInventories => Set<StoreInventory>();
    public DbSet<InventoryLedger> InventoryLedger => Set<InventoryLedger>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<SalePayment> SalePayments => Set<SalePayment>();
    public DbSet<CashRegisterSession> CashRegisterSessions => Set<CashRegisterSession>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasSequence<long>(ProductEndpoints.SkuSequenceName)
            .StartsAt(1011)
            .IncrementsBy(1);

        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("Categories");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Name).HasMaxLength(80).IsRequired();
            entity.HasIndex(c => c.Name).IsUnique();
        });

        modelBuilder.Entity<Store>(entity =>
        {
            entity.ToTable("Stores");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Code).HasMaxLength(20).IsRequired();
            entity.Property(s => s.Name).HasMaxLength(120).IsRequired();
            entity.Property(s => s.FolioPrefix).HasMaxLength(10).IsRequired();
            entity.Property(s => s.Address).HasMaxLength(250).IsRequired();
            entity.Property(s => s.Phone).HasMaxLength(30).IsRequired();

            entity.HasIndex(s => s.Code).IsUnique();
            entity.HasIndex(s => s.FolioPrefix).IsUnique();
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Sku).HasMaxLength(50).IsRequired();
            entity.Property(p => p.Name).HasMaxLength(160).IsRequired();
            entity.Property(p => p.Description).HasMaxLength(500);
            entity.Property(p => p.CategoryId).IsRequired();
            entity.Property(p => p.CostPrice).HasPrecision(18, 2).IsRequired();
            entity.Property(p => p.SalePrice).HasPrecision(18, 2).IsRequired();

            entity.HasIndex(p => p.Sku).IsUnique();
            entity.HasIndex(p => p.CategoryId);

            entity.HasOne(p => p.Category)
                .WithMany()
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StoreInventory>(entity =>
        {
            entity.ToTable("StoreInventories", table =>
            {
                table.HasCheckConstraint(
                    "CK_StoreInventories_QuantityOnHand_NonNegative",
                    "\"QuantityOnHand\" >= 0");
            });

            entity.HasKey(i => i.Id);
            entity.Property(i => i.QuantityOnHand).IsRequired();
            entity.Property(i => i.ReorderPoint).IsRequired();
            entity.Property(i => i.Version).IsRowVersion();

            entity.HasIndex(i => new { i.StoreId, i.ProductId }).IsUnique();

            entity.HasOne(i => i.Store)
                .WithMany()
                .HasForeignKey(i => i.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(i => i.Product)
                .WithMany()
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InventoryLedger>(entity =>
        {
            entity.ToTable("InventoryLedger");
            entity.HasKey(l => l.Id);
            entity.Property(l => l.MovementType).HasConversion<string>().HasMaxLength(40).IsRequired();
            entity.Property(l => l.ReferenceType).HasMaxLength(40).IsRequired();
            entity.Property(l => l.ReferenceFolio).HasMaxLength(40);
            entity.Property(l => l.Notes).HasMaxLength(300);
            entity.Property(l => l.CreatedBy).HasMaxLength(80).IsRequired();

            entity.HasIndex(l => new { l.StoreId, l.CreatedAt });
            entity.HasIndex(l => new { l.StoreId, l.ProductId, l.CreatedAt });

            entity.HasOne(l => l.Store)
                .WithMany()
                .HasForeignKey(l => l.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.Product)
                .WithMany()
                .HasForeignKey(l => l.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Sale>(entity =>
        {
            entity.ToTable("Sales");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Folio).HasMaxLength(30).IsRequired();
            entity.Property(s => s.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(s => s.PaymentMethod).HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(s => s.Subtotal).HasPrecision(18, 2);
            entity.Property(s => s.TaxAmount).HasPrecision(18, 2);
            entity.Property(s => s.TotalAmount).HasPrecision(18, 2);
            entity.Property(s => s.TotalCost).HasPrecision(18, 2);
            entity.Property(s => s.AmountPaid).HasPrecision(18, 2);
            entity.Property(s => s.ChangeAmount).HasPrecision(18, 2);
            entity.Property(s => s.CashierName).HasMaxLength(80).IsRequired();
            entity.Property(s => s.Notes).HasMaxLength(300);
            entity.Property(s => s.CancellationReason).HasMaxLength(300);

            entity.HasIndex(s => s.Folio).IsUnique();
            entity.HasIndex(s => new { s.StoreId, s.CreatedAt });
            entity.HasIndex(s => new { s.StoreId, s.Status });

            entity.HasOne(s => s.Store)
                .WithMany()
                .HasForeignKey(s => s.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(s => s.CashRegisterSession)
                .WithMany()
                .HasForeignKey(s => s.CashRegisterSessionId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SaleItem>(entity =>
        {
            entity.ToTable("SaleItems");
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Sku).HasMaxLength(50).IsRequired();
            entity.Property(i => i.ProductName).HasMaxLength(160).IsRequired();
            entity.Property(i => i.UnitPrice).HasPrecision(18, 2);
            entity.Property(i => i.UnitCost).HasPrecision(18, 2);
            entity.Property(i => i.LineTotal).HasPrecision(18, 2);
            entity.Property(i => i.LineProfit).HasPrecision(18, 2);

            entity.HasIndex(i => new { i.StoreId, i.ProductId });

            entity.HasOne(i => i.Sale)
                .WithMany(s => s.Items)
                .HasForeignKey(i => i.SaleId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(i => i.Product)
                .WithMany()
                .HasForeignKey(i => i.ProductId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalePayment>(entity =>
        {
            entity.ToTable("SalePayments");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Method).HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(p => p.Amount).HasPrecision(18, 2);
            entity.Property(p => p.TenderedAmount).HasPrecision(18, 2);
            entity.Property(p => p.Reference).HasMaxLength(100);

            entity.HasIndex(p => new { p.StoreId, p.Method });

            entity.HasOne(p => p.Sale)
                .WithMany(s => s.Payments)
                .HasForeignKey(p => p.SaleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CashRegisterSession>(entity =>
        {
            entity.ToTable("CashRegisterSessions");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.OpenedBy).HasMaxLength(80).IsRequired();
            entity.Property(c => c.ClosedBy).HasMaxLength(80);
            entity.Property(c => c.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(c => c.OpeningBalance).HasPrecision(18, 2);
            entity.Property(c => c.CashSalesTotal).HasPrecision(18, 2);
            entity.Property(c => c.CardSalesTotal).HasPrecision(18, 2);
            entity.Property(c => c.TransferSalesTotal).HasPrecision(18, 2);
            entity.Property(c => c.ManualCashInTotal).HasPrecision(18, 2);
            entity.Property(c => c.ManualCashOutTotal).HasPrecision(18, 2);
            entity.Property(c => c.ExpectedCash).HasPrecision(18, 2);
            entity.Property(c => c.ActualCountedCash).HasPrecision(18, 2);
            entity.Property(c => c.Difference).HasPrecision(18, 2);
            entity.Property(c => c.ClosingNotes).HasMaxLength(300);
            entity.Property(c => c.Version).IsRowVersion();

            entity.HasIndex(c => new { c.StoreId, c.OpenedAt });
            entity.HasIndex(c => c.StoreId)
                .IsUnique()
                .HasFilter("\"Status\" = 'Open'")
                .HasDatabaseName("IX_CashRegisterSessions_OneOpenPerStore");

            entity.HasOne(c => c.Store)
                .WithMany()
                .HasForeignKey(c => c.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CashMovement>(entity =>
        {
            entity.ToTable("CashMovements");
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Type).HasConversion<string>().HasMaxLength(30).IsRequired();
            entity.Property(m => m.Amount).HasPrecision(18, 2);
            entity.Property(m => m.Reason).HasMaxLength(250).IsRequired();
            entity.Property(m => m.CreatedBy).HasMaxLength(80).IsRequired();

            entity.HasIndex(m => new { m.StoreId, m.CreatedAt });

            entity.HasOne(m => m.CashRegisterSession)
                .WithMany(s => s.Movements)
                .HasForeignKey(m => m.CashRegisterSessionId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

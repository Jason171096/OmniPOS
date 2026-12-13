using OmniPOS.Api.Features.Products;
using OmniPOS.Api.Features.Stores;

namespace OmniPOS.Api.Features.Inventory;

public enum InventoryMovementType
{
    InitialSeed = 0,
    Restock = 1,
    SaleDeduction = 2,
    SaleCancellationRestock = 3,
    Adjustment = 4
}

public sealed class InventoryLedger
{
    public Guid Id { get; set; }
    public Guid StoreId { get; set; }
    public Guid ProductId { get; set; }
    public InventoryMovementType MovementType { get; set; }
    public int QuantityDelta { get; set; }
    public int BalanceBefore { get; set; }
    public int BalanceAfter { get; set; }
    public string ReferenceType { get; set; } = string.Empty;
    public Guid? ReferenceId { get; set; }
    public string? ReferenceFolio { get; set; }
    public string? Notes { get; set; }
    public string CreatedBy { get; set; } = "System";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Store Store { get; set; } = null!;
    public Product Product { get; set; } = null!;
}

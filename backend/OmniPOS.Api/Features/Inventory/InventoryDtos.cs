namespace OmniPOS.Api.Features.Inventory;

public sealed record StoreInventoryDto(
    Guid Id,
    Guid StoreId,
    string StoreName,
    Guid ProductId,
    string Sku,
    string ProductName,
    Guid CategoryId,
    string Category,
    decimal CostPrice,
    decimal SalePrice,
    int QuantityOnHand,
    int ReorderPoint,
    bool IsLowStock,
    DateTimeOffset UpdatedAt);

public sealed record RestockInventoryRequest(
    Guid StoreId,
    Guid ProductId,
    int Quantity,
    string? Notes,
    string? PerformedBy);

public sealed record AdjustInventoryRequest(
    Guid StoreId,
    Guid ProductId,
    int NewQuantity,
    string? Notes,
    string? PerformedBy);

public sealed record InventoryLedgerDto(
    Guid Id,
    Guid StoreId,
    string StoreName,
    Guid ProductId,
    string Sku,
    string ProductName,
    InventoryMovementType MovementType,
    int QuantityDelta,
    int BalanceBefore,
    int BalanceAfter,
    string ReferenceType,
    Guid? ReferenceId,
    string? ReferenceFolio,
    string? Notes,
    string CreatedBy,
    DateTimeOffset CreatedAt);

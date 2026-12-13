namespace OmniPOS.Api.Features.Products;

public sealed record ProductDto(
    Guid Id,
    string Sku,
    string Name,
    string? Description,
    string Category,
    decimal CostPrice,
    decimal SalePrice,
    bool IsActive,
    int? StockOnHand,
    int? ReorderPoint,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateProductRequest(
    string Sku,
    string Name,
    string? Description,
    string Category,
    decimal CostPrice,
    decimal SalePrice,
    int ReorderPoint = 5,
    Dictionary<Guid, int>? InitialStockByStore = null);

public sealed record UpdateProductRequest(
    string Name,
    string? Description,
    string Category,
    decimal CostPrice,
    decimal SalePrice,
    bool IsActive = true);

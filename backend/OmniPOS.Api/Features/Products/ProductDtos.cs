namespace OmniPOS.Api.Features.Products;

public sealed record ProductDto(
    Guid Id,
    string Sku,
    string Name,
    string? Description,
    Guid CategoryId,
    string Category,
    decimal CostPrice,
    decimal SalePrice,
    bool IsActive,
    int? StockOnHand,
    int? ReorderPoint,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateProductRequest(
    string Name,
    Guid CategoryId,
    decimal CostPrice,
    decimal SalePrice,
    string? Sku = null,
    string? Description = null,
    int ReorderPoint = 5,
    Dictionary<Guid, int>? InitialStockByStore = null);

public sealed record UpdateProductRequest(
    string Name,
    Guid? CategoryId = null,
    string? Description = null,
    decimal? CostPrice = null,
    decimal? SalePrice = null,
    bool? IsActive = null);

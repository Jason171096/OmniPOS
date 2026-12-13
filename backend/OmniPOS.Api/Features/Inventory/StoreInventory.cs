using OmniPOS.Api.Features.Products;
using OmniPOS.Api.Features.Stores;

namespace OmniPOS.Api.Features.Inventory;

public sealed class StoreInventory
{
    public Guid Id { get; set; }
    public Guid StoreId { get; set; }
    public Guid ProductId { get; set; }
    public int QuantityOnHand { get; set; }
    public int ReorderPoint { get; set; } = 5;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>
    /// Mapeado a la columna de sistema PostgreSQL xmin para concurrencia optimista.
    /// </summary>
    public uint Version { get; set; }

    public Store Store { get; set; } = null!;
    public Product Product { get; set; } = null!;
}

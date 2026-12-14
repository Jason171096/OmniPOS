using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Common;
using OmniPOS.Api.Infrastructure.Persistence;

namespace OmniPOS.Api.Features.Inventory;

public static class InventoryEndpoints
{
    public static IEndpointRouteBuilder MapInventoryEndpoints(this IEndpointRouteBuilder group)
    {
        var inventory = group.MapGroup("/inventory").WithTags("Inventory");

        inventory.MapGet("/", async (
            [FromQuery] Guid storeId,
            [FromQuery] string? search,
            [FromQuery] Guid? categoryId,
            OmniPosDbContext db,
            [FromQuery] bool lowStockOnly = false,
            CancellationToken ct = default) =>
        {
            if (storeId == Guid.Empty)
            {
                throw new ValidationDomainException("El parámetro storeId es obligatorio.");
            }

            var storeExists = await db.Stores.AnyAsync(s => s.Id == storeId, ct);
            if (!storeExists)
            {
                throw new NotFoundException($"No se encontró la sucursal '{storeId}'.", "STORE_NOT_FOUND");
            }

            var query = db.StoreInventories
                .AsNoTracking()
                .Where(i => i.StoreId == storeId && i.Product.IsActive);

            if (categoryId.HasValue)
            {
                query = query.Where(i => i.Product.CategoryId == categoryId.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(i =>
                    i.Product.Name.ToLower().Contains(term) ||
                    i.Product.Sku.ToLower().Contains(term) ||
                    i.Product.Category.Name.ToLower().Contains(term));
            }

            if (lowStockOnly)
            {
                query = query.Where(i => i.QuantityOnHand <= i.ReorderPoint);
            }

            var result = await query
                .OrderBy(i => i.QuantityOnHand <= i.ReorderPoint ? 0 : 1)
                .ThenBy(i => i.Product.Name)
                .Select(i => new StoreInventoryDto(
                    i.Id,
                    i.StoreId,
                    i.Store.Name,
                    i.ProductId,
                    i.Product.Sku,
                    i.Product.Name,
                    i.Product.CategoryId,
                    i.Product.Category.Name,
                    i.Product.CostPrice,
                    i.Product.SalePrice,
                    i.QuantityOnHand,
                    i.ReorderPoint,
                    i.QuantityOnHand <= i.ReorderPoint,
                    i.UpdatedAt))
                .ToListAsync(ct);

            return Results.Ok(result);
        })
        .WithName("GetStoreInventory")
        .WithSummary("Consulta el inventario exclusivo de una sucursal")
        .Produces<List<StoreInventoryDto>>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        inventory.MapPost("/restock", async (
            RestockInventoryRequest request,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            if (request.StoreId == Guid.Empty || request.ProductId == Guid.Empty)
            {
                throw new ValidationDomainException("StoreId y ProductId son obligatorios.");
            }

            if (request.Quantity <= 0)
            {
                throw new ValidationDomainException("La cantidad a reabastecer debe ser mayor a cero.");
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var store = await db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.StoreId, ct)
                ?? throw new NotFoundException($"No se encontró la sucursal '{request.StoreId}'.", "STORE_NOT_FOUND");

            var product = await db.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == request.ProductId && p.IsActive, ct)
                ?? throw new NotFoundException($"No se encontró el producto activo '{request.ProductId}'.", "PRODUCT_NOT_FOUND");

            var stock = await db.StoreInventories
                .FirstOrDefaultAsync(i => i.StoreId == request.StoreId && i.ProductId == request.ProductId, ct);

            var now = DateTimeOffset.UtcNow;
            int balanceBefore;

            if (stock is null)
            {
                balanceBefore = 0;
                stock = new StoreInventory
                {
                    Id = Guid.NewGuid(),
                    StoreId = request.StoreId,
                    ProductId = request.ProductId,
                    QuantityOnHand = request.Quantity,
                    ReorderPoint = 5,
                    UpdatedAt = now
                };
                db.StoreInventories.Add(stock);
            }
            else
            {
                balanceBefore = stock.QuantityOnHand;
                stock.QuantityOnHand += request.Quantity;
                stock.UpdatedAt = now;
            }

            var actor = string.IsNullOrWhiteSpace(request.PerformedBy) ? "Almacén" : request.PerformedBy.Trim();

            db.InventoryLedger.Add(new InventoryLedger
            {
                Id = Guid.NewGuid(),
                StoreId = request.StoreId,
                ProductId = request.ProductId,
                MovementType = InventoryMovementType.Restock,
                QuantityDelta = request.Quantity,
                BalanceBefore = balanceBefore,
                BalanceAfter = stock.QuantityOnHand,
                ReferenceType = "Restock",
                ReferenceId = stock.Id,
                ReferenceFolio = $"RST-{now:yyyyMMddHHmmss}",
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? "Reabastecimiento manual" : request.Notes.Trim(),
                CreatedBy = actor,
                CreatedAt = now
            });

            try
            {
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync(ct);
                throw new ConflictDomainException(
                    $"Conflicto de concurrencia al actualizar el inventario del SKU '{product.Sku}'. Intenta nuevamente.",
                    "INVENTORY_CONCURRENCY_CONFLICT",
                    new Dictionary<string, object?> { ["sku"] = product.Sku, ["productId"] = product.Id });
            }

            return Results.Ok(new StoreInventoryDto(
                stock.Id,
                stock.StoreId,
                store.Name,
                stock.ProductId,
                product.Sku,
                product.Name,
                product.CategoryId,
                product.Category.Name,
                product.CostPrice,
                product.SalePrice,
                stock.QuantityOnHand,
                stock.ReorderPoint,
                stock.QuantityOnHand <= stock.ReorderPoint,
                stock.UpdatedAt));
        })
        .WithName("RestockInventory")
        .WithSummary("Reabastece stock de un producto en la sucursal y registra el movimiento en InventoryLedger")
        .Produces<StoreInventoryDto>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        inventory.MapPost("/adjust", async (
            AdjustInventoryRequest request,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            if (request.StoreId == Guid.Empty || request.ProductId == Guid.Empty)
            {
                throw new ValidationDomainException("StoreId y ProductId son obligatorios.");
            }

            if (request.NewQuantity < 0)
            {
                throw new ValidationDomainException("La existencia ajustada no puede ser negativa.");
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var store = await db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.StoreId, ct)
                ?? throw new NotFoundException($"No se encontró la sucursal '{request.StoreId}'.", "STORE_NOT_FOUND");

            var product = await db.Products
                .AsNoTracking()
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == request.ProductId && p.IsActive, ct)
                ?? throw new NotFoundException($"No se encontró el producto activo '{request.ProductId}'.", "PRODUCT_NOT_FOUND");

            var stock = await db.StoreInventories
                .FirstOrDefaultAsync(i => i.StoreId == request.StoreId && i.ProductId == request.ProductId, ct);

            var now = DateTimeOffset.UtcNow;
            var balanceBefore = stock?.QuantityOnHand ?? 0;
            var delta = request.NewQuantity - balanceBefore;

            if (stock is null)
            {
                stock = new StoreInventory
                {
                    Id = Guid.NewGuid(),
                    StoreId = request.StoreId,
                    ProductId = request.ProductId,
                    QuantityOnHand = request.NewQuantity,
                    ReorderPoint = 5,
                    UpdatedAt = now
                };
                db.StoreInventories.Add(stock);
            }
            else
            {
                stock.QuantityOnHand = request.NewQuantity;
                stock.UpdatedAt = now;
            }

            if (delta != 0)
            {
                db.InventoryLedger.Add(new InventoryLedger
                {
                    Id = Guid.NewGuid(),
                    StoreId = request.StoreId,
                    ProductId = request.ProductId,
                    MovementType = InventoryMovementType.Adjustment,
                    QuantityDelta = delta,
                    BalanceBefore = balanceBefore,
                    BalanceAfter = request.NewQuantity,
                    ReferenceType = "ManualAdjustment",
                    ReferenceId = stock.Id,
                    ReferenceFolio = $"ADJ-{now:yyyyMMddHHmmss}",
                    Notes = string.IsNullOrWhiteSpace(request.Notes) ? "Ajuste físico de inventario" : request.Notes.Trim(),
                    CreatedBy = string.IsNullOrWhiteSpace(request.PerformedBy) ? "Supervisor" : request.PerformedBy.Trim(),
                    CreatedAt = now
                });
            }

            try
            {
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync(ct);
                throw new ConflictDomainException(
                    $"Conflicto de concurrencia al ajustar el SKU '{product.Sku}'. Intenta nuevamente.",
                    "INVENTORY_CONCURRENCY_CONFLICT",
                    new Dictionary<string, object?> { ["sku"] = product.Sku, ["productId"] = product.Id });
            }

            return Results.Ok(new StoreInventoryDto(
                stock.Id,
                stock.StoreId,
                store.Name,
                stock.ProductId,
                product.Sku,
                product.Name,
                product.CategoryId,
                product.Category.Name,
                product.CostPrice,
                product.SalePrice,
                stock.QuantityOnHand,
                stock.ReorderPoint,
                stock.QuantityOnHand <= stock.ReorderPoint,
                stock.UpdatedAt));
        })
        .WithName("AdjustInventory")
        .WithSummary("Ajusta manualmente la existencia física en sucursal y registra el cambio en InventoryLedger")
        .Produces<StoreInventoryDto>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        inventory.MapGet("/ledger", async (
            [FromQuery] Guid storeId,
            [FromQuery] Guid? productId,
            [FromQuery] int? limit,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            if (storeId == Guid.Empty)
            {
                throw new ValidationDomainException("El parámetro storeId es obligatorio.");
            }

            var take = Math.Clamp(limit ?? 100, 1, 500);

            var query = db.InventoryLedger
                .AsNoTracking()
                .Where(l => l.StoreId == storeId);

            if (productId.HasValue)
            {
                query = query.Where(l => l.ProductId == productId.Value);
            }

            var ledger = await query
                .OrderByDescending(l => l.CreatedAt)
                .Take(take)
                .Select(l => new InventoryLedgerDto(
                    l.Id,
                    l.StoreId,
                    l.Store.Name,
                    l.ProductId,
                    l.Product.Sku,
                    l.Product.Name,
                    l.MovementType,
                    l.QuantityDelta,
                    l.BalanceBefore,
                    l.BalanceAfter,
                    l.ReferenceType,
                    l.ReferenceId,
                    l.ReferenceFolio,
                    l.Notes,
                    l.CreatedBy,
                    l.CreatedAt))
                .ToListAsync(ct);

            return Results.Ok(ledger);
        })
        .WithName("GetInventoryLedger")
        .WithSummary("Consulta el kardex inmutable (InventoryLedger) de una sucursal")
        .Produces<List<InventoryLedgerDto>>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);

        return group;
    }
}

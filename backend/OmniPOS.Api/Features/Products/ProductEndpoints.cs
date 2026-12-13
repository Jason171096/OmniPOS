using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Common;
using OmniPOS.Api.Features.Inventory;
using OmniPOS.Api.Infrastructure.Persistence;

namespace OmniPOS.Api.Features.Products;

public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder group)
    {
        var products = group.MapGroup("/products").WithTags("Products");

        products.MapGet("/", async (
            [FromQuery] Guid? storeId,
            [FromQuery] string? search,
            [FromQuery] string? category,
            OmniPosDbContext db,
            [FromQuery] bool includeInactive = false,
            CancellationToken ct = default) =>
        {
            if (storeId.HasValue)
            {
                var storeExists = await db.Stores.AnyAsync(s => s.Id == storeId.Value, ct);
                if (!storeExists)
                {
                    throw new NotFoundException($"No se encontró la sucursal '{storeId}'.", "STORE_NOT_FOUND");
                }
            }

            var query = db.Products.AsNoTracking();

            if (!includeInactive)
            {
                query = query.Where(p => p.IsActive);
            }

            if (!string.IsNullOrWhiteSpace(category))
            {
                var cat = category.Trim().ToLower();
                query = query.Where(p => p.Category.ToLower() == cat);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p =>
                    p.Name.ToLower().Contains(term) ||
                    p.Sku.ToLower().Contains(term) ||
                    p.Category.ToLower().Contains(term));
            }

            if (storeId.HasValue)
            {
                var sid = storeId.Value;
                var items = await (
                    from p in query
                    join inv in db.StoreInventories.AsNoTracking().Where(i => i.StoreId == sid)
                        on p.Id equals inv.ProductId into invGroup
                    from inv in invGroup.DefaultIfEmpty()
                    orderby p.Name
                    select new ProductDto(
                        p.Id,
                        p.Sku,
                        p.Name,
                        p.Description,
                        p.Category,
                        p.CostPrice,
                        p.SalePrice,
                        p.IsActive,
                        inv != null ? inv.QuantityOnHand : 0,
                        inv != null ? inv.ReorderPoint : 5,
                        p.CreatedAt,
                        p.UpdatedAt))
                    .ToListAsync(ct);

                return Results.Ok(items);
            }

            var catalog = await query
                .OrderBy(p => p.Name)
                .Select(p => new ProductDto(
                    p.Id,
                    p.Sku,
                    p.Name,
                    p.Description,
                    p.Category,
                    p.CostPrice,
                    p.SalePrice,
                    p.IsActive,
                    null,
                    null,
                    p.CreatedAt,
                    p.UpdatedAt))
                .ToListAsync(ct);

            return Results.Ok(catalog);
        })
        .WithName("GetProducts")
        .WithSummary("Lista productos del catálogo con filtro opcional por sucursal, categoría y búsqueda por nombre/SKU")
        .Produces<List<ProductDto>>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        products.MapPost("/", async (
            CreateProductRequest request,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            var normalizedSku = request.Sku?.Trim().ToUpperInvariant() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(normalizedSku) || string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ValidationDomainException("El SKU y el nombre del producto son obligatorios.");
            }

            if (request.CostPrice <= 0 || request.SalePrice <= 0)
            {
                throw new ValidationDomainException("El costo de compra y el precio de venta deben ser mayores a 0.");
            }

            if (request.ReorderPoint < 0)
            {
                throw new ValidationDomainException("El punto de reorden no puede ser negativo.");
            }

            var skuExists = await db.Products.AnyAsync(p => p.Sku.ToUpper() == normalizedSku, ct);
            if (skuExists)
            {
                throw new ConflictDomainException(
                    $"Ya existe un producto registrado con el SKU '{normalizedSku}'.",
                    "SKU_ALREADY_EXISTS",
                    new Dictionary<string, object?> { ["sku"] = normalizedSku });
            }

            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var now = DateTimeOffset.UtcNow;
            var product = new Product
            {
                Id = Guid.NewGuid(),
                Sku = normalizedSku,
                Name = request.Name.Trim(),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Category = string.IsNullOrWhiteSpace(request.Category) ? "General" : request.Category.Trim(),
                CostPrice = decimal.Round(request.CostPrice, 2),
                SalePrice = decimal.Round(request.SalePrice, 2),
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.Products.Add(product);

            var stores = await db.Stores.AsNoTracking().ToListAsync(ct);
            foreach (var store in stores)
            {
                var initialQty = 0;
                if (request.InitialStockByStore is not null &&
                    request.InitialStockByStore.TryGetValue(store.Id, out var qty))
                {
                    if (qty < 0)
                    {
                        throw new ValidationDomainException($"El stock inicial para {store.Name} no puede ser negativo.");
                    }
                    initialQty = qty;
                }

                db.StoreInventories.Add(new StoreInventory
                {
                    Id = Guid.NewGuid(),
                    StoreId = store.Id,
                    ProductId = product.Id,
                    QuantityOnHand = initialQty,
                    ReorderPoint = request.ReorderPoint,
                    UpdatedAt = now
                });

                if (initialQty > 0)
                {
                    db.InventoryLedger.Add(new InventoryLedger
                    {
                        Id = Guid.NewGuid(),
                        StoreId = store.Id,
                        ProductId = product.Id,
                        MovementType = InventoryMovementType.Restock,
                        QuantityDelta = initialQty,
                        BalanceBefore = 0,
                        BalanceAfter = initialQty,
                        ReferenceType = "InitialProductStock",
                        ReferenceId = product.Id,
                        ReferenceFolio = product.Sku,
                        Notes = "Stock inicial al dar de alta el producto",
                        CreatedBy = "Admin",
                        CreatedAt = now
                    });
                }
            }

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            var dto = new ProductDto(
                product.Id,
                product.Sku,
                product.Name,
                product.Description,
                product.Category,
                product.CostPrice,
                product.SalePrice,
                product.IsActive,
                null,
                request.ReorderPoint,
                product.CreatedAt,
                product.UpdatedAt);

            return Results.Created($"/api/products/{product.Id}", dto);
        })
        .WithName("CreateProduct")
        .WithSummary("Crea un producto en el catálogo e inicializa su inventario por sucursal")
        .Produces<ProductDto>(StatusCodes.Status201Created)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        products.MapPut("/{id:guid}", async (
            Guid id,
            UpdateProductRequest request,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (product is null)
            {
                throw new NotFoundException($"No se encontró el producto '{id}'.", "PRODUCT_NOT_FOUND");
            }

            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ValidationDomainException("El nombre del producto es obligatorio.");
            }

            if (request.CostPrice <= 0 || request.SalePrice <= 0)
            {
                throw new ValidationDomainException("El costo y el precio de venta deben ser mayores a 0.");
            }

            product.Name = request.Name.Trim();
            product.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
            product.Category = string.IsNullOrWhiteSpace(request.Category) ? product.Category : request.Category.Trim();
            product.CostPrice = decimal.Round(request.CostPrice, 2);
            product.SalePrice = decimal.Round(request.SalePrice, 2);
            product.IsActive = request.IsActive;
            product.UpdatedAt = DateTimeOffset.UtcNow;

            await db.SaveChangesAsync(ct);

            return Results.Ok(new ProductDto(
                product.Id,
                product.Sku,
                product.Name,
                product.Description,
                product.Category,
                product.CostPrice,
                product.SalePrice,
                product.IsActive,
                null,
                null,
                product.CreatedAt,
                product.UpdatedAt));
        })
        .WithName("UpdateProduct")
        .WithSummary("Actualiza los datos comerciales de un producto")
        .Produces<ProductDto>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return group;
    }
}

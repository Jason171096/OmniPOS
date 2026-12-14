using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Common;
using OmniPOS.Api.Features.Inventory;
using OmniPOS.Api.Infrastructure.Persistence;

namespace OmniPOS.Api.Features.Products;

public static class ProductEndpoints
{
    public const string SkuSequenceName = "ProductSkuSeq";

    public static string FormatSku(long sequenceNumber) => $"SKU-{sequenceNumber:D4}";

    private static async Task<string> GenerateNextSkuAsync(OmniPosDbContext db, CancellationToken ct)
    {
        while (true)
        {
            var nextNumber = await db.Database
                .SqlQueryRaw<long>($"SELECT nextval('\"{SkuSequenceName}\"') AS \"Value\"")
                .SingleAsync(ct);

            var candidate = FormatSku(nextNumber);
            var exists = await db.Products.AsNoTracking().AnyAsync(p => p.Sku == candidate, ct);
            if (!exists)
            {
                return candidate;
            }
        }
    }

    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder group)
    {
        var products = group.MapGroup("/products").WithTags("Products");

        products.MapGet("/", async (
            [FromQuery] Guid? storeId,
            [FromQuery] string? search,
            [FromQuery] string? category,
            [FromQuery] Guid? categoryId,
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

            if (categoryId.HasValue)
            {
                query = query.Where(p => p.CategoryId == categoryId.Value);
            }
            else if (!string.IsNullOrWhiteSpace(category))
            {
                var cat = category.Trim().ToLower();
                query = query.Where(p => p.Category.Name.ToLower() == cat);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p =>
                    p.Name.ToLower().Contains(term) ||
                    p.Sku.ToLower().Contains(term) ||
                    p.Category.Name.ToLower().Contains(term));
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
                        p.CategoryId,
                        p.Category.Name,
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
                    p.CategoryId,
                    p.Category.Name,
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
        .WithSummary("Lista productos activos del catálogo con filtro opcional por sucursal, categoría y búsqueda por nombre/SKU")
        .Produces<List<ProductDto>>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        products.MapPost("/", async (
            CreateProductRequest request,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.Name))
            {
                throw new ValidationDomainException("El nombre del producto es obligatorio.");
            }

            if (request.CategoryId == Guid.Empty)
            {
                throw new ValidationDomainException("Debes seleccionar una categoría válida del catálogo.");
            }

            if (request.CostPrice <= 0 || request.SalePrice <= 0)
            {
                throw new ValidationDomainException("El costo de compra y el precio de venta deben ser mayores a 0.");
            }

            if (request.ReorderPoint < 0)
            {
                throw new ValidationDomainException("El punto de reorden no puede ser negativo.");
            }

            var category = await db.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.CategoryId && c.IsActive, ct)
                ?? throw new NotFoundException(
                    $"No se encontró la categoría activa '{request.CategoryId}'.",
                    "CATEGORY_NOT_FOUND");

            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var generatedSku = await GenerateNextSkuAsync(db, ct);
            var now = DateTimeOffset.UtcNow;

            var product = new Product
            {
                Id = Guid.NewGuid(),
                Sku = generatedSku,
                Name = request.Name.Trim(),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                CategoryId = category.Id,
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
                category.Id,
                category.Name,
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
        .WithSummary("Crea un producto con SKU autoincremental en servidor e inicializa su inventario por sucursal")
        .Produces<ProductDto>(StatusCodes.Status201Created)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        products.MapPut("/{id:guid}", UpdateProductAsync)
            .WithName("UpdateProduct")
            .WithSummary("Actualiza nombre, categoría y/o datos comerciales de un producto")
            .Produces<ProductDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        products.MapPatch("/{id:guid}", UpdateProductAsync)
            .WithName("PatchProduct")
            .WithSummary("Actualiza parcialmente nombre, categoría y/o datos comerciales de un producto")
            .Produces<ProductDto>(StatusCodes.Status200OK)
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
            .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        products.MapDelete("/{id:guid}", async (
            Guid id,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
                ?? throw new NotFoundException($"No se encontró el producto '{id}'.", "PRODUCT_NOT_FOUND");

            if (product.IsActive)
            {
                product.IsActive = false;
                product.UpdatedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);
            }

            return Results.NoContent();
        })
        .WithName("DeleteProduct")
        .WithSummary("Desactiva lógicamente un producto (IsActive = false) preservando integridad con Sales e InventoryLedger")
        .Produces(StatusCodes.Status204NoContent)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> UpdateProductAsync(
        Guid id,
        UpdateProductRequest request,
        OmniPosDbContext db,
        CancellationToken ct)
    {
        var product = await db.Products
            .Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new NotFoundException($"No se encontró el producto '{id}'.", "PRODUCT_NOT_FOUND");

        if (!product.IsActive && request.IsActive != true)
        {
            throw new NotFoundException($"El producto '{id}' fue eliminado o está inactivo.", "PRODUCT_NOT_FOUND");
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ValidationDomainException("El nombre del producto es obligatorio.");
        }

        var categoryName = product.Category.Name;
        if (request.CategoryId.HasValue)
        {
            if (request.CategoryId.Value == Guid.Empty)
            {
                throw new ValidationDomainException("La categoría seleccionada no es válida.");
            }

            var category = await db.Categories
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == request.CategoryId.Value && c.IsActive, ct)
                ?? throw new NotFoundException(
                    $"No se encontró la categoría activa '{request.CategoryId.Value}'.",
                    "CATEGORY_NOT_FOUND");

            product.CategoryId = category.Id;
            categoryName = category.Name;
        }

        if (request.CostPrice.HasValue)
        {
            if (request.CostPrice.Value <= 0)
            {
                throw new ValidationDomainException("El costo de compra debe ser mayor a 0.");
            }
            product.CostPrice = decimal.Round(request.CostPrice.Value, 2);
        }

        if (request.SalePrice.HasValue)
        {
            if (request.SalePrice.Value <= 0)
            {
                throw new ValidationDomainException("El precio de venta debe ser mayor a 0.");
            }
            product.SalePrice = decimal.Round(request.SalePrice.Value, 2);
        }

        if (request.Description is not null)
        {
            product.Description = string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim();
        }

        if (request.IsActive.HasValue)
        {
            product.IsActive = request.IsActive.Value;
        }

        product.Name = request.Name.Trim();
        product.UpdatedAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync(ct);

        return Results.Ok(new ProductDto(
            product.Id,
            product.Sku,
            product.Name,
            product.Description,
            product.CategoryId,
            categoryName,
            product.CostPrice,
            product.SalePrice,
            product.IsActive,
            null,
            null,
            product.CreatedAt,
            product.UpdatedAt));
    }
}

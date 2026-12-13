using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Common;
using OmniPOS.Api.Infrastructure.Persistence;

namespace OmniPOS.Api.Features.Sales;

public static class SaleEndpoints
{
    public static IEndpointRouteBuilder MapSaleEndpoints(this IEndpointRouteBuilder group)
    {
        var sales = group.MapGroup("/sales").WithTags("Sales");

        sales.MapGet("/", async (
            [FromQuery] Guid? storeId,
            [FromQuery] SaleStatus? status,
            [FromQuery] string? search,
            [FromQuery] int? limit,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            var take = Math.Clamp(limit ?? 50, 1, 200);

            var query = db.Sales
                .AsNoTracking()
                .Include(s => s.Store)
                .Include(s => s.Items)
                .Include(s => s.Payments)
                .AsQueryable();

            if (storeId.HasValue)
            {
                query = query.Where(s => s.StoreId == storeId.Value);
            }

            if (status.HasValue)
            {
                query = query.Where(s => s.Status == status.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(s =>
                    s.Folio.ToLower().Contains(term) ||
                    s.CashierName.ToLower().Contains(term) ||
                    s.Items.Any(i => i.Sku.ToLower().Contains(term) || i.ProductName.ToLower().Contains(term)));
            }

            var entities = await query
                .OrderByDescending(s => s.CreatedAt)
                .Take(take)
                .ToListAsync(ct);

            var dtos = entities
                .Select(s => SaleService.MapSaleDto(s, s.Store.Name, s.Store.Code))
                .ToList();

            return Results.Ok(dtos);
        })
        .WithName("GetSales")
        .WithSummary("Lista el historial de ventas filtrable por sucursal, estado y búsqueda por folio o SKU")
        .Produces<List<SaleDto>>(StatusCodes.Status200OK);

        sales.MapGet("/{id:guid}", async (Guid id, OmniPosDbContext db, CancellationToken ct) =>
        {
            var sale = await db.Sales
                .AsNoTracking()
                .Include(s => s.Store)
                .Include(s => s.Items)
                .Include(s => s.Payments)
                .FirstOrDefaultAsync(s => s.Id == id, ct)
                ?? throw new NotFoundException($"No se encontró la venta '{id}'.", "SALE_NOT_FOUND");

            return Results.Ok(SaleService.MapSaleDto(sale, sale.Store.Name, sale.Store.Code));
        })
        .WithName("GetSaleById")
        .WithSummary("Obtiene el detalle completo de un ticket de venta")
        .Produces<SaleDto>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        sales.MapPost("/", async (
            CreateSaleRequest request,
            SaleService saleService,
            CancellationToken ct) =>
        {
            var created = await saleService.CreateSaleAsync(request, ct);
            return Results.Created($"/api/sales/{created.Id}", created);
        })
        .WithName("CreateSale")
        .WithSummary("Confirma una venta en transacción explícita con bloqueo optimista xmin y descuento atómico de stock")
        .Produces<SaleDto>(StatusCodes.Status201Created)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        sales.MapPost("/{id:guid}/cancel", async (
            Guid id,
            CancelSaleRequest? request,
            SaleService saleService,
            CancellationToken ct) =>
        {
            var cancelled = await saleService.CancelSaleAsync(id, request, ct);
            return Results.Ok(cancelled);
        })
        .WithName("CancelSale")
        .WithSummary("Anula un ticket de venta, reintegra el inventario a la sucursal de origen y registra el movimiento en InventoryLedger")
        .Produces<SaleDto>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        return group;
    }
}

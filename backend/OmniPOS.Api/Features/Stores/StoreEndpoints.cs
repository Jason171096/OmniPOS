using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Common;
using OmniPOS.Api.Infrastructure.Persistence;

namespace OmniPOS.Api.Features.Stores;

public static class StoreEndpoints
{
    public static IEndpointRouteBuilder MapStoreEndpoints(this IEndpointRouteBuilder group)
    {
        var stores = group.MapGroup("/stores").WithTags("Stores");

        stores.MapGet("/", async (OmniPosDbContext db, CancellationToken ct) =>
        {
            var result = await db.Stores
                .AsNoTracking()
                .Where(s => s.IsActive)
                .OrderBy(s => s.Code)
                .Select(s => new StoreDto(
                    s.Id,
                    s.Code,
                    s.Name,
                    s.FolioPrefix,
                    s.NextFolioNumber,
                    s.Address,
                    s.Phone,
                    s.IsActive,
                    s.CreatedAt))
                .ToListAsync(ct);

            return Results.Ok(result);
        })
        .WithName("GetStores")
        .WithSummary("Lista todas las sucursales activas")
        .Produces<List<StoreDto>>(StatusCodes.Status200OK);

        stores.MapGet("/{id:guid}", async (Guid id, OmniPosDbContext db, CancellationToken ct) =>
        {
            var store = await db.Stores
                .AsNoTracking()
                .Where(s => s.Id == id)
                .Select(s => new StoreDto(
                    s.Id,
                    s.Code,
                    s.Name,
                    s.FolioPrefix,
                    s.NextFolioNumber,
                    s.Address,
                    s.Phone,
                    s.IsActive,
                    s.CreatedAt))
                .FirstOrDefaultAsync(ct);

            if (store is null)
            {
                throw new NotFoundException($"No se encontró la sucursal '{id}'.", "STORE_NOT_FOUND");
            }

            return Results.Ok(store);
        })
        .WithName("GetStoreById")
        .WithSummary("Obtiene el detalle de una sucursal por ID")
        .Produces<StoreDto>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return group;
    }
}

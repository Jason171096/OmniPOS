using Microsoft.AspNetCore.Mvc;

namespace OmniPOS.Api.Features.CashRegister;

public static class CashRegisterEndpoints
{
    public static IEndpointRouteBuilder MapCashRegisterEndpoints(this IEndpointRouteBuilder group)
    {
        var cashRegisters = group.MapGroup("/cash-registers").WithTags("CashRegister");

        cashRegisters.MapGet("/current", async (
            [FromQuery] Guid storeId,
            CashRegisterService service,
            CancellationToken ct) =>
        {
            var result = await service.GetCurrentAsync(storeId, ct);
            return Results.Ok(result);
        })
        .WithName("GetCurrentCashRegister")
        .WithSummary("Obtiene el turno de caja abierto para la sucursal y su efectivo esperado en tiempo real")
        .Produces<CurrentCashRegisterResponse>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        cashRegisters.MapGet("/", async (
            [FromQuery] Guid storeId,
            [FromQuery] int? limit,
            CashRegisterService service,
            CancellationToken ct) =>
        {
            var history = await service.GetHistoryAsync(storeId, limit ?? 25, ct);
            return Results.Ok(history);
        })
        .WithName("GetCashRegisterHistory")
        .WithSummary("Lista el historial de turnos y arqueos de caja por sucursal")
        .Produces<List<CashRegisterSessionDto>>(StatusCodes.Status200OK);

        cashRegisters.MapPost("/open", async (
            OpenCashRegisterRequest request,
            CashRegisterService service,
            CancellationToken ct) =>
        {
            var session = await service.OpenAsync(request, ct);
            return Results.Created($"/api/cash-registers/{session.Id}", session);
        })
        .WithName("OpenCashRegister")
        .WithSummary("Abre un nuevo turno de caja con fondo inicial para una sucursal")
        .Produces<CashRegisterSessionDto>(StatusCodes.Status201Created)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        cashRegisters.MapPost("/{id:guid}/movements", async (
            Guid id,
            CreateCashMovementRequest request,
            CashRegisterService service,
            CancellationToken ct) =>
        {
            var session = await service.AddMovementAsync(id, request, ct);
            return Results.Ok(session);
        })
        .WithName("AddCashMovement")
        .WithSummary("Registra una entrada o salida manual de efectivo en un turno abierto")
        .Produces<CashRegisterSessionDto>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        cashRegisters.MapPost("/{id:guid}/close", async (
            Guid id,
            CloseCashRegisterRequest request,
            CashRegisterService service,
            CancellationToken ct) =>
        {
            var closed = await service.CloseAsync(id, request, ct);
            return Results.Ok(closed);
        })
        .WithName("CloseCashRegister")
        .WithSummary("Cierra el turno de caja calculando efectivo esperado vs contado físico y guardando la diferencia")
        .Produces<CashRegisterSessionDto>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        return group;
    }
}

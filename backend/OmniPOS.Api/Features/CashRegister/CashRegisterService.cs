using Microsoft.EntityFrameworkCore;
using Npgsql;
using OmniPOS.Api.Common;
using OmniPOS.Api.Features.Sales;
using OmniPOS.Api.Infrastructure.Persistence;

namespace OmniPOS.Api.Features.CashRegister;

public sealed class CashRegisterService(OmniPosDbContext db)
{
    public async Task<CurrentCashRegisterResponse> GetCurrentAsync(Guid storeId, CancellationToken ct)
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

        var session = await db.CashRegisterSessions
            .AsNoTracking()
            .Include(s => s.Store)
            .Include(s => s.Movements)
            .FirstOrDefaultAsync(s => s.StoreId == storeId && s.Status == CashRegisterStatus.Open, ct);

        if (session is null)
        {
            return new CurrentCashRegisterResponse(false, null);
        }

        var dto = await BuildLiveDtoAsync(session, ct);
        return new CurrentCashRegisterResponse(true, dto);
    }

    public async Task<List<CashRegisterSessionDto>> GetHistoryAsync(Guid storeId, int limit, CancellationToken ct)
    {
        if (storeId == Guid.Empty)
        {
            throw new ValidationDomainException("El parámetro storeId es obligatorio.");
        }

        var take = Math.Clamp(limit, 1, 100);

        var sessions = await db.CashRegisterSessions
            .AsNoTracking()
            .Include(s => s.Store)
            .Include(s => s.Movements)
            .Where(s => s.StoreId == storeId)
            .OrderByDescending(s => s.OpenedAt)
            .Take(take)
            .ToListAsync(ct);

        var results = new List<CashRegisterSessionDto>(sessions.Count);
        foreach (var session in sessions)
        {
            results.Add(session.Status == CashRegisterStatus.Open
                ? await BuildLiveDtoAsync(session, ct)
                : await BuildClosedDtoAsync(session, ct));
        }

        return results;
    }

    public async Task<CashRegisterSessionDto> OpenAsync(OpenCashRegisterRequest request, CancellationToken ct)
    {
        if (request.StoreId == Guid.Empty)
        {
            throw new ValidationDomainException("La sucursal (StoreId) es obligatoria.");
        }

        if (request.OpeningBalance < 0)
        {
            throw new ValidationDomainException("El fondo inicial de caja no puede ser negativo.");
        }

        var store = await db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == request.StoreId && s.IsActive, ct)
            ?? throw new NotFoundException($"No se encontró la sucursal activa '{request.StoreId}'.", "STORE_NOT_FOUND");

        var hasOpen = await db.CashRegisterSessions
            .AnyAsync(s => s.StoreId == request.StoreId && s.Status == CashRegisterStatus.Open, ct);

        if (hasOpen)
        {
            throw new ConflictDomainException(
                $"La sucursal {store.Name} ya tiene un turno de caja abierto. Cierra el turno actual antes de abrir uno nuevo.",
                "CASH_REGISTER_ALREADY_OPEN",
                new Dictionary<string, object?> { ["storeId"] = store.Id });
        }

        var session = new CashRegisterSession
        {
            Id = Guid.NewGuid(),
            StoreId = store.Id,
            OpenedBy = string.IsNullOrWhiteSpace(request.OpenedBy) ? "Cajero" : request.OpenedBy.Trim(),
            Status = CashRegisterStatus.Open,
            OpeningBalance = decimal.Round(request.OpeningBalance, 2),
            ExpectedCash = decimal.Round(request.OpeningBalance, 2),
            OpenedAt = DateTimeOffset.UtcNow
        };

        db.CashRegisterSessions.Add(session);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ConflictDomainException(
                $"La sucursal {store.Name} ya tiene un turno de caja abierto.",
                "CASH_REGISTER_ALREADY_OPEN",
                new Dictionary<string, object?> { ["storeId"] = store.Id });
        }

        session.Store = store;
        return await BuildLiveDtoAsync(session, ct);
    }

    public async Task<CashRegisterSessionDto> AddMovementAsync(
        Guid sessionId,
        CreateCashMovementRequest request,
        CancellationToken ct)
    {
        if (request.Amount <= 0)
        {
            throw new ValidationDomainException("El monto del movimiento de caja debe ser mayor a cero.");
        }

        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new ValidationDomainException("Debes indicar el motivo de la entrada o salida de efectivo.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var session = await db.CashRegisterSessions
            .Include(s => s.Store)
            .Include(s => s.Movements)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new NotFoundException($"No se encontró la sesión de caja '{sessionId}'.", "CASH_REGISTER_NOT_FOUND");

        if (session.Status != CashRegisterStatus.Open)
        {
            await tx.RollbackAsync(ct);
            throw new ConflictDomainException(
                "No se pueden registrar movimientos en un turno de caja ya cerrado.",
                "CASH_REGISTER_CLOSED");
        }

        var movement = new CashMovement
        {
            Id = Guid.NewGuid(),
            CashRegisterSessionId = session.Id,
            StoreId = session.StoreId,
            Type = request.Type,
            Amount = decimal.Round(request.Amount, 2),
            Reason = request.Reason.Trim(),
            CreatedBy = string.IsNullOrWhiteSpace(request.CreatedBy) ? "Cajero" : request.CreatedBy.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.CashMovements.Add(movement);
        session.Movements.Add(movement);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return await BuildLiveDtoAsync(session, ct);
    }

    public async Task<CashRegisterSessionDto> CloseAsync(
        Guid sessionId,
        CloseCashRegisterRequest request,
        CancellationToken ct)
    {
        if (request.ActualCountedCash < 0)
        {
            throw new ValidationDomainException("El efectivo contado físico no puede ser negativo.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var session = await db.CashRegisterSessions
            .Include(s => s.Store)
            .Include(s => s.Movements)
            .FirstOrDefaultAsync(s => s.Id == sessionId, ct)
            ?? throw new NotFoundException($"No se encontró la sesión de caja '{sessionId}'.", "CASH_REGISTER_NOT_FOUND");

        if (session.Status != CashRegisterStatus.Open)
        {
            await tx.RollbackAsync(ct);
            throw new ConflictDomainException(
                "Este turno de caja ya se encuentra cerrado.",
                "CASH_REGISTER_ALREADY_CLOSED");
        }

        var totals = await ComputeShiftTotalsAsync(session, ct);

        var counted = decimal.Round(request.ActualCountedCash, 2);
        var difference = decimal.Round(counted - totals.ExpectedCash, 2);

        session.CashSalesTotal = totals.CashSales;
        session.CardSalesTotal = totals.CardSales;
        session.TransferSalesTotal = totals.TransferSales;
        session.ManualCashInTotal = totals.ManualIn;
        session.ManualCashOutTotal = totals.ManualOut;
        session.ExpectedCash = totals.ExpectedCash;
        session.ActualCountedCash = counted;
        session.Difference = difference;
        session.Status = CashRegisterStatus.Closed;
        session.ClosedBy = string.IsNullOrWhiteSpace(request.ClosedBy) ? "Cajero" : request.ClosedBy.Trim();
        session.ClosingNotes = string.IsNullOrWhiteSpace(request.ClosingNotes) ? null : request.ClosingNotes.Trim();
        session.ClosedAt = DateTimeOffset.UtcNow;

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            await tx.RollbackAsync(ct);
            throw new ConflictDomainException(
                "El turno de caja fue modificado concurrentemente. Refresca e intenta nuevamente.",
                "CASH_REGISTER_CONCURRENCY_CONFLICT");
        }

        return MapDto(session, totals.CompletedSalesCount);
    }

    private async Task<CashRegisterSessionDto> BuildLiveDtoAsync(CashRegisterSession session, CancellationToken ct)
    {
        var totals = await ComputeShiftTotalsAsync(session, ct);
        return new CashRegisterSessionDto(
            session.Id,
            session.StoreId,
            session.Store.Name,
            session.OpenedBy,
            session.ClosedBy,
            session.Status,
            session.OpeningBalance,
            totals.CashSales,
            totals.CardSales,
            totals.TransferSales,
            totals.ManualIn,
            totals.ManualOut,
            totals.ExpectedCash,
            session.ActualCountedCash,
            session.Difference,
            session.ClosingNotes,
            totals.CompletedSalesCount,
            session.OpenedAt,
            session.ClosedAt,
            MapMovements(session.Movements));
    }

    private async Task<CashRegisterSessionDto> BuildClosedDtoAsync(CashRegisterSession session, CancellationToken ct)
    {
        var salesCount = await db.Sales
            .AsNoTracking()
            .CountAsync(s => s.CashRegisterSessionId == session.Id && s.Status == SaleStatus.Completed, ct);

        return MapDto(session, salesCount);
    }

    private async Task<(decimal CashSales, decimal CardSales, decimal TransferSales, decimal ManualIn, decimal ManualOut, decimal ExpectedCash, int CompletedSalesCount)>
        ComputeShiftTotalsAsync(CashRegisterSession session, CancellationToken ct)
    {
        var paymentSums = await db.SalePayments
            .AsNoTracking()
            .Where(p => p.Sale.CashRegisterSessionId == session.Id && p.Sale.Status == SaleStatus.Completed)
            .GroupBy(p => p.Method)
            .Select(g => new { Method = g.Key, Total = g.Sum(x => x.Amount) })
            .ToListAsync(ct);

        var completedSalesCount = await db.Sales
            .AsNoTracking()
            .CountAsync(s => s.CashRegisterSessionId == session.Id && s.Status == SaleStatus.Completed, ct);

        var cashSales = decimal.Round(paymentSums.FirstOrDefault(x => x.Method == PaymentMethod.Cash)?.Total ?? 0m, 2);
        var cardSales = decimal.Round(paymentSums.FirstOrDefault(x => x.Method == PaymentMethod.Card)?.Total ?? 0m, 2);
        var transferSales = decimal.Round(paymentSums.FirstOrDefault(x => x.Method == PaymentMethod.Transfer)?.Total ?? 0m, 2);

        var manualIn = decimal.Round(session.Movements.Where(m => m.Type == CashMovementType.CashIn).Sum(m => m.Amount), 2);
        var manualOut = decimal.Round(session.Movements.Where(m => m.Type == CashMovementType.CashOut).Sum(m => m.Amount), 2);

        var expectedCash = decimal.Round(session.OpeningBalance + cashSales + manualIn - manualOut, 2);

        return (cashSales, cardSales, transferSales, manualIn, manualOut, expectedCash, completedSalesCount);
    }

    private static CashRegisterSessionDto MapDto(CashRegisterSession session, int completedSalesCount) =>
        new(
            session.Id,
            session.StoreId,
            session.Store.Name,
            session.OpenedBy,
            session.ClosedBy,
            session.Status,
            session.OpeningBalance,
            session.CashSalesTotal,
            session.CardSalesTotal,
            session.TransferSalesTotal,
            session.ManualCashInTotal,
            session.ManualCashOutTotal,
            session.ExpectedCash,
            session.ActualCountedCash,
            session.Difference,
            session.ClosingNotes,
            completedSalesCount,
            session.OpenedAt,
            session.ClosedAt,
            MapMovements(session.Movements));

    private static List<CashMovementDto> MapMovements(IEnumerable<CashMovement> movements) =>
        movements
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new CashMovementDto(
                m.Id,
                m.CashRegisterSessionId,
                m.StoreId,
                m.Type,
                m.Amount,
                m.Reason,
                m.CreatedBy,
                m.CreatedAt))
            .ToList();
}

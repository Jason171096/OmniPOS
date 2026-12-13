using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Common;
using OmniPOS.Api.Features.CashRegister;
using OmniPOS.Api.Features.Inventory;
using OmniPOS.Api.Infrastructure.Persistence;

namespace OmniPOS.Api.Features.Sales;

public sealed record ResolvedPaymentLine(
    PaymentMethod Method,
    decimal AppliedAmount,
    decimal TenderedAmount,
    string? Reference);

public sealed record ResolvedPaymentSummary(
    List<ResolvedPaymentLine> Lines,
    decimal TotalTendered,
    decimal ChangeAmount);

public sealed class SaleService(OmniPosDbContext db)
{
    public async Task<SaleDto> CreateSaleAsync(CreateSaleRequest request, CancellationToken ct)
    {
        if (request.StoreId == Guid.Empty)
        {
            throw new ValidationDomainException("La sucursal (StoreId) es obligatoria.");
        }

        if (request.Items is null || request.Items.Count == 0)
        {
            throw new ValidationDomainException("Debes incluir al menos un producto en la venta.");
        }

        if (request.Items.Any(i => i.ProductId == Guid.Empty || i.Quantity <= 0))
        {
            throw new ValidationDomainException("Todos los productos deben tener una cantidad mayor a cero.");
        }

        var aggregatedItems = request.Items
            .GroupBy(i => i.ProductId)
            .Select(g => new { ProductId = g.Key, Quantity = g.Sum(x => x.Quantity) })
            .ToList();

        var productIds = aggregatedItems.Select(x => x.ProductId).ToList();

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Lock store row inside the explicit transaction to allocate a gap-free sequential folio per store.
        var lockedStores = await db.Stores
            .FromSqlInterpolated($@"SELECT * FROM ""Stores"" WHERE ""Id"" = {request.StoreId} FOR UPDATE")
            .ToListAsync(ct);

        var store = lockedStores.SingleOrDefault();
        if (store is null || !store.IsActive)
        {
            await tx.RollbackAsync(ct);
            throw new NotFoundException($"No se encontró la sucursal activa '{request.StoreId}'.", "STORE_NOT_FOUND");
        }

        var products = await db.Products
            .AsNoTracking()
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        foreach (var item in aggregatedItems)
        {
            if (!products.TryGetValue(item.ProductId, out var prod) || !prod.IsActive)
            {
                await tx.RollbackAsync(ct);
                throw new NotFoundException(
                    $"El producto '{item.ProductId}' no existe o no está activo.",
                    "PRODUCT_NOT_FOUND");
            }
        }

        var inventories = await db.StoreInventories
            .Where(i => i.StoreId == request.StoreId && productIds.Contains(i.ProductId))
            .ToDictionaryAsync(i => i.ProductId, ct);

        foreach (var item in aggregatedItems)
        {
            var product = products[item.ProductId];
            var available = inventories.TryGetValue(item.ProductId, out var inv) ? inv.QuantityOnHand : 0;

            if (available < item.Quantity)
            {
                await tx.RollbackAsync(ct);
                throw new ConflictDomainException(
                    $"Stock insuficiente en {store.Name} para el SKU {product.Sku} ({product.Name}). Disponible: {available}, solicitado: {item.Quantity}.",
                    "INSUFFICIENT_STOCK",
                    new Dictionary<string, object?>
                    {
                        ["sku"] = product.Sku,
                        ["productId"] = product.Id,
                        ["productName"] = product.Name,
                        ["storeId"] = store.Id,
                        ["availableQuantity"] = available,
                        ["requestedQuantity"] = item.Quantity
                    });
            }
        }

        var subtotal = decimal.Round(aggregatedItems.Sum(i => products[i.ProductId].SalePrice * i.Quantity), 2);
        var totalCost = decimal.Round(aggregatedItems.Sum(i => products[i.ProductId].CostPrice * i.Quantity), 2);
        var totalAmount = subtotal;

        ResolvedPaymentSummary paymentSummary;
        try
        {
            paymentSummary = ResolvePayments(request.PaymentMethod, request.Payments, totalAmount);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            throw;
        }

        var folioNumber = store.NextFolioNumber;
        store.NextFolioNumber++;
        var folio = $"{store.FolioPrefix}{folioNumber:D6}";
        var now = DateTimeOffset.UtcNow;

        var openSessionId = await db.CashRegisterSessions
            .AsNoTracking()
            .Where(s => s.StoreId == store.Id && s.Status == CashRegisterStatus.Open)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct);

        var saleId = Guid.NewGuid();
        var cashier = string.IsNullOrWhiteSpace(request.CashierName) ? "Cajero" : request.CashierName.Trim();

        var sale = new Sale
        {
            Id = saleId,
            StoreId = store.Id,
            CashRegisterSessionId = openSessionId,
            Folio = folio,
            Status = SaleStatus.Completed,
            PaymentMethod = request.PaymentMethod,
            Subtotal = subtotal,
            TaxAmount = 0m,
            TotalAmount = totalAmount,
            TotalCost = totalCost,
            AmountPaid = paymentSummary.TotalTendered,
            ChangeAmount = paymentSummary.ChangeAmount,
            CashierName = cashier,
            Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
            CreatedAt = now
        };

        foreach (var item in aggregatedItems)
        {
            var product = products[item.ProductId];
            var inv = inventories[item.ProductId];
            var balanceBefore = inv.QuantityOnHand;
            inv.QuantityOnHand -= item.Quantity;
            inv.UpdatedAt = now;

            var lineTotal = decimal.Round(product.SalePrice * item.Quantity, 2);
            var lineProfit = decimal.Round((product.SalePrice - product.CostPrice) * item.Quantity, 2);

            sale.Items.Add(new SaleItem
            {
                Id = Guid.NewGuid(),
                SaleId = saleId,
                StoreId = store.Id,
                ProductId = product.Id,
                Sku = product.Sku,
                ProductName = product.Name,
                Quantity = item.Quantity,
                UnitPrice = product.SalePrice,
                UnitCost = product.CostPrice,
                LineTotal = lineTotal,
                LineProfit = lineProfit
            });

            db.InventoryLedger.Add(new InventoryLedger
            {
                Id = Guid.NewGuid(),
                StoreId = store.Id,
                ProductId = product.Id,
                MovementType = InventoryMovementType.SaleDeduction,
                QuantityDelta = -item.Quantity,
                BalanceBefore = balanceBefore,
                BalanceAfter = inv.QuantityOnHand,
                ReferenceType = "Sale",
                ReferenceId = saleId,
                ReferenceFolio = folio,
                Notes = $"Venta registrada ({folio})",
                CreatedBy = cashier,
                CreatedAt = now
            });
        }

        foreach (var line in paymentSummary.Lines)
        {
            sale.Payments.Add(new SalePayment
            {
                Id = Guid.NewGuid(),
                SaleId = saleId,
                StoreId = store.Id,
                Method = line.Method,
                Amount = line.AppliedAmount,
                TenderedAmount = line.TenderedAmount,
                Reference = line.Reference,
                CreatedAt = now
            });
        }

        db.Sales.Add(sale);

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            await tx.RollbackAsync(ct);

            var conflictedInventory = ex.Entries
                .Select(e => e.Entity)
                .OfType<StoreInventory>()
                .FirstOrDefault();

            var conflictedSku = conflictedInventory is not null && products.TryGetValue(conflictedInventory.ProductId, out var p)
                ? p.Sku
                : products.Values.FirstOrDefault()?.Sku ?? "UNKNOWN";

            throw new ConflictDomainException(
                $"Conflicto de concurrencia al descontar inventario para el SKU {conflictedSku} en {store.Name}. Verifica existencias e intenta nuevamente.",
                "STOCK_CONCURRENCY_CONFLICT",
                new Dictionary<string, object?>
                {
                    ["sku"] = conflictedSku,
                    ["storeId"] = store.Id
                });
        }

        return MapSaleDto(sale, store.Name, store.Code);
    }

    public async Task<SaleDto> CancelSaleAsync(Guid saleId, CancelSaleRequest? request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var sale = await db.Sales
            .Include(s => s.Store)
            .Include(s => s.Items)
            .Include(s => s.Payments)
            .FirstOrDefaultAsync(s => s.Id == saleId, ct)
            ?? throw new NotFoundException($"No se encontró el ticket '{saleId}'.", "SALE_NOT_FOUND");

        if (sale.Status == SaleStatus.Cancelled)
        {
            await tx.RollbackAsync(ct);
            throw new ConflictDomainException(
                $"El ticket {sale.Folio} ya fue cancelado anteriormente.",
                "SALE_ALREADY_CANCELLED",
                new Dictionary<string, object?> { ["folio"] = sale.Folio });
        }

        var now = DateTimeOffset.UtcNow;
        var reason = string.IsNullOrWhiteSpace(request?.Reason)
            ? "Cancelación solicitada en POS"
            : request.Reason.Trim();
        var actor = string.IsNullOrWhiteSpace(request?.CancelledBy)
            ? "Supervisor"
            : request.CancelledBy.Trim();

        sale.Status = SaleStatus.Cancelled;
        sale.CancelledAt = now;
        sale.CancellationReason = reason;

        var productIds = sale.Items.Select(i => i.ProductId).Distinct().ToList();
        var inventories = await db.StoreInventories
            .Where(i => i.StoreId == sale.StoreId && productIds.Contains(i.ProductId))
            .ToDictionaryAsync(i => i.ProductId, ct);

        foreach (var item in sale.Items)
        {
            int balanceBefore;
            if (!inventories.TryGetValue(item.ProductId, out var inv))
            {
                balanceBefore = 0;
                inv = new StoreInventory
                {
                    Id = Guid.NewGuid(),
                    StoreId = sale.StoreId,
                    ProductId = item.ProductId,
                    QuantityOnHand = item.Quantity,
                    ReorderPoint = 5,
                    UpdatedAt = now
                };
                db.StoreInventories.Add(inv);
                inventories[item.ProductId] = inv;
            }
            else
            {
                balanceBefore = inv.QuantityOnHand;
                inv.QuantityOnHand += item.Quantity;
                inv.UpdatedAt = now;
            }

            db.InventoryLedger.Add(new InventoryLedger
            {
                Id = Guid.NewGuid(),
                StoreId = sale.StoreId,
                ProductId = item.ProductId,
                MovementType = InventoryMovementType.SaleCancellationRestock,
                QuantityDelta = item.Quantity,
                BalanceBefore = balanceBefore,
                BalanceAfter = inv.QuantityOnHand,
                ReferenceType = "SaleCancellation",
                ReferenceId = sale.Id,
                ReferenceFolio = sale.Folio,
                Notes = $"Reintegro por cancelación de ticket {sale.Folio}: {reason}",
                CreatedBy = actor,
                CreatedAt = now
            });
        }

        // If this sale was paid in cash (fully or partially) and belongs to a closed/unlinked session,
        // record a CashOut refund movement on the currently open session (if any) so the drawer stays reconciled.
        var cashApplied = sale.Payments
            .Where(p => p.Method == PaymentMethod.Cash)
            .Sum(p => p.Amount);

        if (cashApplied > 0)
        {
            var openSession = await db.CashRegisterSessions
                .FirstOrDefaultAsync(c => c.StoreId == sale.StoreId && c.Status == CashRegisterStatus.Open, ct);

            if (openSession is not null && sale.CashRegisterSessionId != openSession.Id)
            {
                db.CashMovements.Add(new CashMovement
                {
                    Id = Guid.NewGuid(),
                    CashRegisterSessionId = openSession.Id,
                    StoreId = sale.StoreId,
                    Type = CashMovementType.CashOut,
                    Amount = cashApplied,
                    Reason = $"Devolución en efectivo por cancelación de ticket {sale.Folio}",
                    CreatedBy = actor,
                    CreatedAt = now
                });
            }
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
                $"Conflicto de concurrencia al reintegrar inventario del ticket {sale.Folio}. Intenta nuevamente.",
                "INVENTORY_CONCURRENCY_CONFLICT",
                new Dictionary<string, object?> { ["folio"] = sale.Folio });
        }

        return MapSaleDto(sale, sale.Store.Name, sale.Store.Code);
    }

    public static ResolvedPaymentSummary ResolvePayments(
        PaymentMethod saleMethod,
        IReadOnlyList<CreateSalePaymentRequest>? requestedPayments,
        decimal totalAmount)
    {
        if (totalAmount <= 0)
        {
            throw new ValidationDomainException("El total de la venta debe ser mayor a cero.");
        }

        if (requestedPayments is null || requestedPayments.Count == 0)
        {
            throw new ValidationDomainException("Debes especificar al menos un pago.");
        }

        if (saleMethod != PaymentMethod.Mixed && requestedPayments.Count != 1)
        {
            throw new ValidationDomainException($"Para el método '{saleMethod}' debe enviarse exactamente una línea de pago.");
        }

        if (saleMethod == PaymentMethod.Mixed && requestedPayments.Count < 2)
        {
            throw new ValidationDomainException("El pago mixto requiere al menos dos formas de pago.");
        }

        var normalized = new List<(PaymentMethod Method, decimal Tendered, string? Reference)>();
        foreach (var p in requestedPayments)
        {
            if (p.Method == PaymentMethod.Mixed)
            {
                throw new ValidationDomainException("Cada línea de pago individual debe ser Cash, Card o Transfer.");
            }

            if (saleMethod != PaymentMethod.Mixed && p.Method != saleMethod)
            {
                throw new ValidationDomainException($"La línea de pago '{p.Method}' no coincide con el método principal '{saleMethod}'.");
            }

            var tendered = decimal.Round(p.TenderedAmount.HasValue && p.TenderedAmount.Value > 0 ? p.TenderedAmount.Value : p.Amount, 2);
            if (tendered <= 0)
            {
                throw new ValidationDomainException($"El monto para el pago con {p.Method} debe ser mayor a cero.");
            }

            normalized.Add((p.Method, tendered, string.IsNullOrWhiteSpace(p.Reference) ? null : p.Reference.Trim()));
        }

        var nonCashTotal = decimal.Round(normalized.Where(x => x.Method != PaymentMethod.Cash).Sum(x => x.Tendered), 2);
        var cashTendered = decimal.Round(normalized.Where(x => x.Method == PaymentMethod.Cash).Sum(x => x.Tendered), 2);
        var totalTendered = decimal.Round(nonCashTotal + cashTendered, 2);

        if (nonCashTotal > totalAmount)
        {
            throw new ValidationDomainException(
                $"Los pagos electrónicos (Tarjeta/Transferencia: {nonCashTotal:C2}) no pueden exceder el total de la venta ({totalAmount:C2}).");
        }

        if (totalTendered < totalAmount)
        {
            throw new ValidationDomainException(
                $"El monto pagado ({totalTendered:C2}) es menor al total de la venta ({totalAmount:C2}).");
        }

        var changeAmount = decimal.Round(totalTendered - totalAmount, 2);
        if (changeAmount > 0 && cashTendered < changeAmount)
        {
            throw new ValidationDomainException("Solo se puede devolver cambio proveniente del monto entregado en efectivo.");
        }

        var resolvedLines = new List<ResolvedPaymentLine>();
        var remainingChangeToDeductFromCash = changeAmount;

        foreach (var line in normalized)
        {
            if (line.Method == PaymentMethod.Cash)
            {
                var changeFromThisLine = Math.Min(line.Tendered, remainingChangeToDeductFromCash);
                var applied = decimal.Round(line.Tendered - changeFromThisLine, 2);
                remainingChangeToDeductFromCash = decimal.Round(remainingChangeToDeductFromCash - changeFromThisLine, 2);

                resolvedLines.Add(new ResolvedPaymentLine(
                    PaymentMethod.Cash,
                    applied,
                    line.Tendered,
                    line.Reference));
            }
            else
            {
                resolvedLines.Add(new ResolvedPaymentLine(
                    line.Method,
                    line.Tendered,
                    line.Tendered,
                    line.Reference));
            }
        }

        return new ResolvedPaymentSummary(resolvedLines, totalTendered, changeAmount);
    }

    public static SaleDto MapSaleDto(Sale sale, string storeName, string storeCode) =>
        new(
            sale.Id,
            sale.StoreId,
            storeName,
            storeCode,
            sale.Folio,
            sale.Status,
            sale.PaymentMethod,
            sale.Subtotal,
            sale.TaxAmount,
            sale.TotalAmount,
            sale.TotalCost,
            decimal.Round(sale.TotalAmount - sale.TotalCost, 2),
            sale.AmountPaid,
            sale.ChangeAmount,
            sale.CashierName,
            sale.Notes,
            sale.CancellationReason,
            sale.CashRegisterSessionId,
            sale.CreatedAt,
            sale.CancelledAt,
            sale.Items.Select(i => new SaleItemDto(
                i.Id,
                i.ProductId,
                i.Sku,
                i.ProductName,
                i.Quantity,
                i.UnitPrice,
                i.UnitCost,
                i.LineTotal,
                i.LineProfit)).ToList(),
            sale.Payments.Select(p => new SalePaymentDto(
                p.Id,
                p.Method,
                p.Amount,
                p.TenderedAmount,
                p.Reference)).ToList());
}

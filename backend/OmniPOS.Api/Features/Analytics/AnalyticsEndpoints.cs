using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Common;
using OmniPOS.Api.Features.Sales;
using OmniPOS.Api.Infrastructure.Persistence;

namespace OmniPOS.Api.Features.Analytics;

public static class AnalyticsEndpoints
{
    public static IEndpointRouteBuilder MapAnalyticsEndpoints(this IEndpointRouteBuilder group)
    {
        var analytics = group.MapGroup("/analytics").WithTags("Analytics");

        analytics.MapGet("/summary", async (
            [FromQuery] Guid? storeId,
            [FromQuery] DateTimeOffset? from,
            [FromQuery] DateTimeOffset? to,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            var scopeLabel = "Consolidado Multisucursal";

            if (storeId.HasValue)
            {
                var store = await db.Stores
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == storeId.Value, ct)
                    ?? throw new NotFoundException($"No se encontró la sucursal '{storeId}'.", "STORE_NOT_FOUND");
                scopeLabel = store.Name;
            }

            var fromUtc = from?.ToUniversalTime();
            var toUtc = to?.ToUniversalTime();

            var baseSalesQuery = db.Sales.AsNoTracking().AsQueryable();
            if (storeId.HasValue)
            {
                baseSalesQuery = baseSalesQuery.Where(s => s.StoreId == storeId.Value);
            }

            if (fromUtc.HasValue)
            {
                baseSalesQuery = baseSalesQuery.Where(s => s.CreatedAt >= fromUtc.Value);
            }

            if (toUtc.HasValue)
            {
                baseSalesQuery = baseSalesQuery.Where(s => s.CreatedAt <= toUtc.Value);
            }

            var completedQuery = baseSalesQuery.Where(s => s.Status == SaleStatus.Completed);
            var cancelledQuery = baseSalesQuery.Where(s => s.Status == SaleStatus.Cancelled);

            var completedAgg = await completedQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    GrossSales = g.Sum(s => s.TotalAmount),
                    TotalCost = g.Sum(s => s.TotalCost),
                    Count = g.Count()
                })
                .FirstOrDefaultAsync(ct);

            var cancelledAgg = await cancelledQuery
                .GroupBy(_ => 1)
                .Select(g => new
                {
                    CancelledAmount = g.Sum(s => s.TotalAmount),
                    Count = g.Count()
                })
                .FirstOrDefaultAsync(ct);

            var grossSales = decimal.Round(completedAgg?.GrossSales ?? 0m, 2);
            var totalCost = decimal.Round(completedAgg?.TotalCost ?? 0m, 2);
            var netProfit = decimal.Round(grossSales - totalCost, 2);
            var completedCount = completedAgg?.Count ?? 0;
            var cancelledCount = cancelledAgg?.Count ?? 0;
            var cancelledAmount = decimal.Round(cancelledAgg?.CancelledAmount ?? 0m, 2);
            var averageTicket = completedCount > 0 ? decimal.Round(grossSales / completedCount, 2) : 0m;
            var profitMargin = grossSales > 0 ? decimal.Round((netProfit / grossSales) * 100m, 2) : 0m;

            // Tender breakdown (Cash, Card, Transfer) from SalePayments of completed sales (handles Mixed accurately)
            var paymentsQuery = db.SalePayments
                .AsNoTracking()
                .Where(p => p.Sale.Status == SaleStatus.Completed);

            if (storeId.HasValue)
            {
                paymentsQuery = paymentsQuery.Where(p => p.StoreId == storeId.Value);
            }
            if (fromUtc.HasValue)
            {
                paymentsQuery = paymentsQuery.Where(p => p.Sale.CreatedAt >= fromUtc.Value);
            }
            if (toUtc.HasValue)
            {
                paymentsQuery = paymentsQuery.Where(p => p.Sale.CreatedAt <= toUtc.Value);
            }

            var rawPaymentGroups = await paymentsQuery
                .GroupBy(p => p.Method)
                .Select(g => new
                {
                    Method = g.Key,
                    TotalAmount = g.Sum(x => x.Amount),
                    Count = g.Count()
                })
                .ToListAsync(ct);

            var paymentBreakdown = new[] { PaymentMethod.Cash, PaymentMethod.Card, PaymentMethod.Transfer }
                .Select(method =>
                {
                    var match = rawPaymentGroups.FirstOrDefault(x => x.Method == method);
                    var amount = decimal.Round(match?.TotalAmount ?? 0m, 2);
                    var pct = grossSales > 0 ? decimal.Round((amount / grossSales) * 100m, 2) : 0m;
                    return new PaymentBreakdownDto(method, amount, match?.Count ?? 0, pct);
                })
                .ToList();

            var rawTicketModes = await completedQuery
                .GroupBy(s => s.PaymentMethod)
                .Select(g => new
                {
                    Method = g.Key,
                    TicketCount = g.Count(),
                    TotalAmount = g.Sum(x => x.TotalAmount)
                })
                .ToListAsync(ct);

            var ticketModeBreakdown = new[] { PaymentMethod.Cash, PaymentMethod.Card, PaymentMethod.Transfer, PaymentMethod.Mixed }
                .Select(method =>
                {
                    var match = rawTicketModes.FirstOrDefault(x => x.Method == method);
                    return new TicketModeBreakdownDto(
                        method,
                        match?.TicketCount ?? 0,
                        decimal.Round(match?.TotalAmount ?? 0m, 2));
                })
                .ToList();

            // Top products from completed sales
            var itemsQuery = db.SaleItems
                .AsNoTracking()
                .Where(i => i.Sale.Status == SaleStatus.Completed);

            if (storeId.HasValue)
            {
                itemsQuery = itemsQuery.Where(i => i.StoreId == storeId.Value);
            }
            if (fromUtc.HasValue)
            {
                itemsQuery = itemsQuery.Where(i => i.Sale.CreatedAt >= fromUtc.Value);
            }
            if (toUtc.HasValue)
            {
                itemsQuery = itemsQuery.Where(i => i.Sale.CreatedAt <= toUtc.Value);
            }

            var rawTopProducts = await itemsQuery
                .GroupBy(i => new { i.ProductId, i.Sku, i.ProductName, CategoryName = i.Product.Category.Name })
                .Select(g => new
                {
                    g.Key.ProductId,
                    g.Key.Sku,
                    g.Key.ProductName,
                    Category = g.Key.CategoryName,
                    UnitsSold = g.Sum(x => x.Quantity),
                    GrossRevenue = g.Sum(x => x.LineTotal),
                    TotalCost = g.Sum(x => x.UnitCost * x.Quantity),
                    NetProfit = g.Sum(x => x.LineProfit)
                })
                .OrderByDescending(x => x.GrossRevenue)
                .ThenByDescending(x => x.UnitsSold)
                .Take(10)
                .ToListAsync(ct);

            var topProducts = rawTopProducts
                .Select(p =>
                {
                    var rev = decimal.Round(p.GrossRevenue, 2);
                    var cost = decimal.Round(p.TotalCost, 2);
                    var profit = decimal.Round(p.NetProfit, 2);
                    var margin = rev > 0 ? decimal.Round((profit / rev) * 100m, 2) : 0m;
                    return new TopProductDto(
                        p.ProductId,
                        p.Sku,
                        p.ProductName,
                        p.Category,
                        p.UnitsSold,
                        rev,
                        cost,
                        profit,
                        margin);
                })
                .ToList();

            // Store comparison across active stores (respecting date filters)
            var allStoresQuery = db.Sales.AsNoTracking().AsQueryable();
            if (fromUtc.HasValue)
            {
                allStoresQuery = allStoresQuery.Where(s => s.CreatedAt >= fromUtc.Value);
            }
            if (toUtc.HasValue)
            {
                allStoresQuery = allStoresQuery.Where(s => s.CreatedAt <= toUtc.Value);
            }

            var storeSalesAgg = await allStoresQuery
                .GroupBy(s => new { s.StoreId, s.Status })
                .Select(g => new
                {
                    g.Key.StoreId,
                    g.Key.Status,
                    TotalAmount = g.Sum(x => x.TotalAmount),
                    TotalCost = g.Sum(x => x.TotalCost),
                    Count = g.Count()
                })
                .ToListAsync(ct);

            var activeStores = await db.Stores
                .AsNoTracking()
                .Where(s => s.IsActive)
                .OrderBy(s => s.Code)
                .ToListAsync(ct);

            var storeComparison = activeStores
                .Where(st => !storeId.HasValue || st.Id == storeId.Value)
                .Select(st =>
                {
                    var comp = storeSalesAgg.FirstOrDefault(x => x.StoreId == st.Id && x.Status == SaleStatus.Completed);
                    var canc = storeSalesAgg.FirstOrDefault(x => x.StoreId == st.Id && x.Status == SaleStatus.Cancelled);

                    var stGross = decimal.Round(comp?.TotalAmount ?? 0m, 2);
                    var stCost = decimal.Round(comp?.TotalCost ?? 0m, 2);
                    var stProfit = decimal.Round(stGross - stCost, 2);
                    var stCount = comp?.Count ?? 0;
                    var stAvg = stCount > 0 ? decimal.Round(stGross / stCount, 2) : 0m;
                    var stMargin = stGross > 0 ? decimal.Round((stProfit / stGross) * 100m, 2) : 0m;

                    return new StoreAnalyticsSummaryDto(
                        st.Id,
                        st.Code,
                        st.Name,
                        stGross,
                        stCost,
                        stProfit,
                        stMargin,
                        stCount,
                        canc?.Count ?? 0,
                        stAvg);
                })
                .ToList();

            return Results.Ok(new AnalyticsSummaryDto(
                storeId,
                scopeLabel,
                grossSales,
                totalCost,
                netProfit,
                profitMargin,
                completedCount,
                cancelledCount,
                cancelledAmount,
                averageTicket,
                paymentBreakdown,
                ticketModeBreakdown,
                topProducts,
                storeComparison));
        })
        .WithName("GetAnalyticsSummary")
        .WithSummary("Obtiene resumen financiero, utilidad neta, ticket promedio, desglose por método de pago y top productos por sucursal o consolidado")
        .Produces<AnalyticsSummaryDto>(StatusCodes.Status200OK)
        .Produces<ProblemDetails>(StatusCodes.Status404NotFound);

        return group;
    }
}

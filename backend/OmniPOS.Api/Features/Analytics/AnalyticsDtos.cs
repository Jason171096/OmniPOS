using OmniPOS.Api.Features.Sales;

namespace OmniPOS.Api.Features.Analytics;

public sealed record PaymentBreakdownDto(
    PaymentMethod Method,
    decimal TotalAmount,
    int PaymentCount,
    decimal PercentageOfGrossSales);

public sealed record TicketModeBreakdownDto(
    PaymentMethod PaymentMethod,
    int TicketCount,
    decimal TotalAmount);

public sealed record TopProductDto(
    Guid ProductId,
    string Sku,
    string ProductName,
    string Category,
    int UnitsSold,
    decimal GrossRevenue,
    decimal TotalCost,
    decimal NetProfit,
    decimal MarginPercent);

public sealed record StoreAnalyticsSummaryDto(
    Guid StoreId,
    string StoreCode,
    string StoreName,
    decimal GrossSales,
    decimal TotalCost,
    decimal NetProfit,
    decimal ProfitMarginPercent,
    int CompletedTicketsCount,
    int CancelledTicketsCount,
    decimal AverageTicket);

public sealed record AnalyticsSummaryDto(
    Guid? StoreId,
    string ScopeLabel,
    decimal GrossSales,
    decimal TotalCost,
    decimal NetProfit,
    decimal ProfitMarginPercent,
    int CompletedTicketsCount,
    int CancelledTicketsCount,
    decimal CancelledAmount,
    decimal AverageTicket,
    List<PaymentBreakdownDto> PaymentBreakdown,
    List<TicketModeBreakdownDto> TicketModeBreakdown,
    List<TopProductDto> TopProducts,
    List<StoreAnalyticsSummaryDto> StoreComparison);

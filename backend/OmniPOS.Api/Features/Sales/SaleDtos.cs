namespace OmniPOS.Api.Features.Sales;

public sealed record CreateSaleItemRequest(
    Guid ProductId,
    int Quantity);

public sealed record CreateSalePaymentRequest(
    PaymentMethod Method,
    decimal Amount,
    decimal? TenderedAmount = null,
    string? Reference = null);

public sealed record CreateSaleRequest(
    Guid StoreId,
    PaymentMethod PaymentMethod,
    List<CreateSaleItemRequest> Items,
    List<CreateSalePaymentRequest> Payments,
    string? CashierName = null,
    string? Notes = null);

public sealed record CancelSaleRequest(
    string? Reason = null,
    string? CancelledBy = null);

public sealed record SaleItemDto(
    Guid Id,
    Guid ProductId,
    string Sku,
    string ProductName,
    int Quantity,
    decimal UnitPrice,
    decimal UnitCost,
    decimal LineTotal,
    decimal LineProfit);

public sealed record SalePaymentDto(
    Guid Id,
    PaymentMethod Method,
    decimal Amount,
    decimal TenderedAmount,
    string? Reference);

public sealed record SaleDto(
    Guid Id,
    Guid StoreId,
    string StoreName,
    string StoreCode,
    string Folio,
    SaleStatus Status,
    PaymentMethod PaymentMethod,
    decimal Subtotal,
    decimal TaxAmount,
    decimal TotalAmount,
    decimal TotalCost,
    decimal NetProfit,
    decimal AmountPaid,
    decimal ChangeAmount,
    string CashierName,
    string? Notes,
    string? CancellationReason,
    Guid? CashRegisterSessionId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CancelledAt,
    List<SaleItemDto> Items,
    List<SalePaymentDto> Payments);

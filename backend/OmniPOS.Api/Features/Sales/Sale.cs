using OmniPOS.Api.Features.CashRegister;
using OmniPOS.Api.Features.Products;
using OmniPOS.Api.Features.Stores;

namespace OmniPOS.Api.Features.Sales;

public enum SaleStatus
{
    Completed = 0,
    Cancelled = 1
}

public enum PaymentMethod
{
    Cash = 0,
    Card = 1,
    Transfer = 2,
    Mixed = 3
}

public sealed class Sale
{
    public Guid Id { get; set; }
    public Guid StoreId { get; set; }
    public Guid? CashRegisterSessionId { get; set; }
    public string Folio { get; set; } = string.Empty;
    public SaleStatus Status { get; set; } = SaleStatus.Completed;
    public PaymentMethod PaymentMethod { get; set; }
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal TotalCost { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal ChangeAmount { get; set; }
    public string CashierName { get; set; } = "Cajero";
    public string? Notes { get; set; }
    public string? CancellationReason { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CancelledAt { get; set; }

    public Store Store { get; set; } = null!;
    public CashRegisterSession? CashRegisterSession { get; set; }
    public List<SaleItem> Items { get; set; } = [];
    public List<SalePayment> Payments { get; set; } = [];
}

public sealed class SaleItem
{
    public Guid Id { get; set; }
    public Guid SaleId { get; set; }
    public Guid StoreId { get; set; }
    public Guid ProductId { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }
    public decimal LineProfit { get; set; }

    public Sale Sale { get; set; } = null!;
    public Product Product { get; set; } = null!;
}

public sealed class SalePayment
{
    public Guid Id { get; set; }
    public Guid SaleId { get; set; }
    public Guid StoreId { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public decimal TenderedAmount { get; set; }
    public string? Reference { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Sale Sale { get; set; } = null!;
}

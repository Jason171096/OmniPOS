using OmniPOS.Api.Features.Stores;

namespace OmniPOS.Api.Features.CashRegister;

public enum CashRegisterStatus
{
    Open = 0,
    Closed = 1
}

public enum CashMovementType
{
    CashIn = 0,
    CashOut = 1
}

public sealed class CashRegisterSession
{
    public Guid Id { get; set; }
    public Guid StoreId { get; set; }
    public string OpenedBy { get; set; } = "Cajero";
    public string? ClosedBy { get; set; }
    public CashRegisterStatus Status { get; set; } = CashRegisterStatus.Open;
    public decimal OpeningBalance { get; set; }
    public decimal CashSalesTotal { get; set; }
    public decimal CardSalesTotal { get; set; }
    public decimal TransferSalesTotal { get; set; }
    public decimal ManualCashInTotal { get; set; }
    public decimal ManualCashOutTotal { get; set; }
    public decimal ExpectedCash { get; set; }
    public decimal? ActualCountedCash { get; set; }
    public decimal? Difference { get; set; }
    public string? ClosingNotes { get; set; }
    public DateTimeOffset OpenedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ClosedAt { get; set; }

    /// <summary>
    /// Mapeado a PostgreSQL xmin para control de concurrencia optimista.
    /// </summary>
    public uint Version { get; set; }

    public Store Store { get; set; } = null!;
    public List<CashMovement> Movements { get; set; } = [];
}

public sealed class CashMovement
{
    public Guid Id { get; set; }
    public Guid CashRegisterSessionId { get; set; }
    public Guid StoreId { get; set; }
    public CashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = "Cajero";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public CashRegisterSession CashRegisterSession { get; set; } = null!;
}

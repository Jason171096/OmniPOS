namespace OmniPOS.Api.Features.CashRegister;

public sealed record OpenCashRegisterRequest(
    Guid StoreId,
    decimal OpeningBalance,
    string? OpenedBy = null);

public sealed record CreateCashMovementRequest(
    CashMovementType Type,
    decimal Amount,
    string Reason,
    string? CreatedBy = null);

public sealed record CloseCashRegisterRequest(
    decimal ActualCountedCash,
    string? ClosedBy = null,
    string? ClosingNotes = null);

public sealed record CashMovementDto(
    Guid Id,
    Guid CashRegisterSessionId,
    Guid StoreId,
    CashMovementType Type,
    decimal Amount,
    string Reason,
    string CreatedBy,
    DateTimeOffset CreatedAt);

public sealed record CashRegisterSessionDto(
    Guid Id,
    Guid StoreId,
    string StoreName,
    string OpenedBy,
    string? ClosedBy,
    CashRegisterStatus Status,
    decimal OpeningBalance,
    decimal CashSalesTotal,
    decimal CardSalesTotal,
    decimal TransferSalesTotal,
    decimal ManualCashInTotal,
    decimal ManualCashOutTotal,
    decimal ExpectedCash,
    decimal? ActualCountedCash,
    decimal? Difference,
    string? ClosingNotes,
    int CompletedSalesCount,
    DateTimeOffset OpenedAt,
    DateTimeOffset? ClosedAt,
    List<CashMovementDto> Movements);

public sealed record CurrentCashRegisterResponse(
    bool HasOpenSession,
    CashRegisterSessionDto? Session);

namespace OmniPOS.Api.Features.Stores;

public sealed record StoreDto(
    Guid Id,
    string Code,
    string Name,
    string FolioPrefix,
    int NextFolioNumber,
    string Address,
    string Phone,
    bool IsActive,
    DateTimeOffset CreatedAt);

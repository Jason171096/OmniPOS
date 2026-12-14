namespace OmniPOS.Api.Features.Categories;

public sealed record CategoryDto(
    Guid Id,
    string Name,
    bool IsActive,
    DateTimeOffset CreatedAt);

public sealed record CreateCategoryRequest(string Name);

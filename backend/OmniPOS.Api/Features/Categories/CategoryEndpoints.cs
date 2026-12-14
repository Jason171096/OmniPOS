using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using OmniPOS.Api.Common;
using OmniPOS.Api.Infrastructure.Persistence;

namespace OmniPOS.Api.Features.Categories;

public static class CategoryEndpoints
{
    public static IEndpointRouteBuilder MapCategoryEndpoints(this IEndpointRouteBuilder group)
    {
        var categories = group.MapGroup("/categories").WithTags("Categories");

        categories.MapGet("/", async (
            OmniPosDbContext db,
            [FromQuery] bool includeInactive = false,
            CancellationToken ct = default) =>
        {
            var query = db.Categories.AsNoTracking();
            if (!includeInactive)
            {
                query = query.Where(c => c.IsActive);
            }

            var items = await query
                .OrderBy(c => c.Name)
                .Select(c => new CategoryDto(c.Id, c.Name, c.IsActive, c.CreatedAt))
                .ToListAsync(ct);

            return Results.Ok(items);
        })
        .WithName("GetCategories")
        .WithSummary("Lista las categorías de productos ordenadas alfabéticamente")
        .Produces<List<CategoryDto>>(StatusCodes.Status200OK);

        categories.MapPost("/", async (
            CreateCategoryRequest request,
            OmniPosDbContext db,
            CancellationToken ct) =>
        {
            var trimmedName = request.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(trimmedName))
            {
                throw new ValidationDomainException("El nombre de la categoría es obligatorio.");
            }

            if (trimmedName.Length > 80)
            {
                throw new ValidationDomainException("El nombre de la categoría no puede exceder 80 caracteres.");
            }

            var normalized = trimmedName.ToLower();
            var exists = await db.Categories
                .AsNoTracking()
                .AnyAsync(c => c.Name.ToLower() == normalized, ct);

            if (exists)
            {
                throw new ConflictDomainException(
                    $"Ya existe una categoría registrada con el nombre '{trimmedName}'.",
                    "CATEGORY_ALREADY_EXISTS",
                    new Dictionary<string, object?> { ["name"] = trimmedName });
            }

            var category = new Category
            {
                Id = Guid.NewGuid(),
                Name = trimmedName,
                IsActive = true,
                CreatedAt = DateTimeOffset.UtcNow
            };

            db.Categories.Add(category);

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                throw new ConflictDomainException(
                    $"Ya existe una categoría registrada con el nombre '{trimmedName}'.",
                    "CATEGORY_ALREADY_EXISTS",
                    new Dictionary<string, object?> { ["name"] = trimmedName });
            }

            var dto = new CategoryDto(category.Id, category.Name, category.IsActive, category.CreatedAt);
            return Results.Created($"/api/categories/{category.Id}", dto);
        })
        .WithName("CreateCategory")
        .WithSummary("Registra una nueva categoría en el catálogo validando unicidad de nombre")
        .Produces<CategoryDto>(StatusCodes.Status201Created)
        .Produces<ProblemDetails>(StatusCodes.Status400BadRequest)
        .Produces<ProblemDetails>(StatusCodes.Status409Conflict);

        return group;
    }
}

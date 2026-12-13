using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace OmniPOS.Api.Common;

public abstract class DomainException(string message, int statusCode, string errorCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string ErrorCode { get; } = errorCode;
}

public sealed class NotFoundException(string message, string errorCode = "NOT_FOUND")
    : DomainException(message, StatusCodes.Status404NotFound, errorCode);

public sealed class ValidationDomainException(string message, string errorCode = "VALIDATION_ERROR")
    : DomainException(message, StatusCodes.Status400BadRequest, errorCode);

public sealed class ConflictDomainException : DomainException
{
    public IReadOnlyDictionary<string, object?> Extensions { get; }

    public ConflictDomainException(
        string message,
        string errorCode = "CONFLICT",
        IReadOnlyDictionary<string, object?>? extensions = null)
        : base(message, StatusCodes.Status409Conflict, errorCode)
    {
        Extensions = extensions ?? new Dictionary<string, object?>();
    }
}

public static class ApiErrorHandling
{
    public static IResult ToProblemResult(DomainException ex, HttpContext? httpContext = null)
    {
        var problem = new ProblemDetails
        {
            Status = ex.StatusCode,
            Title = ex.StatusCode switch
            {
                StatusCodes.Status400BadRequest => "Solicitud inválida",
                StatusCodes.Status404NotFound => "Recurso no encontrado",
                StatusCodes.Status409Conflict => "Conflicto de negocio",
                _ => "Error de procesamiento"
            },
            Detail = ex.Message,
            Instance = httpContext?.Request.Path
        };

        problem.Extensions["errorCode"] = ex.ErrorCode;

        if (ex is ConflictDomainException conflict)
        {
            foreach (var kvp in conflict.Extensions)
            {
                problem.Extensions[kvp.Key] = kvp.Value;
            }
        }

        return Results.Problem(problem);
    }

    public static void UseOmniPosExceptionHandler(this WebApplication app)
    {
        app.UseExceptionHandler(exceptionApp =>
        {
            exceptionApp.Run(async context =>
            {
                var exceptionFeature = context.Features.Get<IExceptionHandlerFeature>();
                var error = exceptionFeature?.Error;

                if (error is DomainException domainEx)
                {
                    await ToProblemResult(domainEx, context).ExecuteAsync(context);
                    return;
                }

                if (error is BadHttpRequestException badRequest)
                {
                    var badProblem = new ProblemDetails
                    {
                        Status = StatusCodes.Status400BadRequest,
                        Title = "Cuerpo de solicitud inválido",
                        Detail = badRequest.Message,
                        Instance = context.Request.Path
                    };
                    badProblem.Extensions["errorCode"] = "INVALID_PAYLOAD";
                    await Results.Problem(badProblem).ExecuteAsync(context);
                    return;
                }

                var problem = new ProblemDetails
                {
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Error interno del servidor",
                    Detail = app.Environment.IsDevelopment()
                        ? error?.Message
                        : "Ocurrió un error inesperado al procesar la solicitud.",
                    Instance = context.Request.Path
                };
                problem.Extensions["errorCode"] = "INTERNAL_ERROR";

                await Results.Problem(problem).ExecuteAsync(context);
            });
        });
    }
}

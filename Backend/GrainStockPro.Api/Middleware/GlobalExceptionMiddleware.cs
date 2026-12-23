using System.Net;
using System.Text.Json;
using GrainStockPro.Api.Common;
using Npgsql;

namespace GrainStockPro.Api.Middleware;

/// <summary>
/// Catches domain, database, and unhandled exceptions and returns a standardized JSON envelope.
/// </summary>
public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppException ex)
        {
            _logger.LogWarning(ex, "Handled domain error ({StatusCode}) on {Method} {Path}",
                (int)ex.StatusCode, context.Request.Method, context.Request.Path);
            await WriteJsonAsync(context, ex.StatusCode, ex.Message, null);
        }
        catch (PostgresException pgEx) when (pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            _logger.LogWarning(pgEx, "Unique constraint violation on {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await WriteJsonAsync(context, HttpStatusCode.Conflict,
                "A record with the same unique identifier already exists.",
                _environment.IsDevelopment() ? [pgEx.Detail ?? pgEx.MessageText] : null);
        }
        catch (PostgresException pgEx) when (pgEx.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            _logger.LogWarning(pgEx, "Foreign key violation on {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await WriteJsonAsync(context, HttpStatusCode.BadRequest,
                "Referenced record does not exist or belongs to another organization.",
                _environment.IsDevelopment() ? [pgEx.Detail ?? pgEx.MessageText] : null);
        }
        catch (NpgsqlException dbEx)
        {
            _logger.LogError(dbEx, "Database connectivity error on {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await WriteJsonAsync(context, HttpStatusCode.ServiceUnavailable,
                "Database is currently unavailable. Verify PostgreSQL is running and configured.",
                _environment.IsDevelopment() ? [dbEx.Message] : null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception while processing {Method} {Path}",
                context.Request.Method, context.Request.Path);
            await WriteJsonAsync(context, HttpStatusCode.InternalServerError,
                "An unexpected error occurred.",
                _environment.IsDevelopment() ? [ex.Message] : null);
        }
    }

    private static async Task WriteJsonAsync(
        HttpContext context,
        HttpStatusCode statusCode,
        string message,
        IReadOnlyList<string>? errors)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)statusCode;

        var response = ApiResponse<object?>.Fail(message, errors);
        var json = JsonSerializer.Serialize(response, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

        await context.Response.WriteAsync(json);
    }
}

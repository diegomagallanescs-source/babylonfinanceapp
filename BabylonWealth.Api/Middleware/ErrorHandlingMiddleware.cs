using System.Net;
using System.Text.Json;
using BabylonWealth.Core.Exceptions;

namespace BabylonWealth.Api.Middleware;

public class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (NotFoundException ex)
        {
            logger.LogWarning(ex, "Resource not found: {Message}", ex.Message);
            context.Response.StatusCode = (int)HttpStatusCode.NotFound;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
        }
        catch (ValidationException ex)
        {
            logger.LogWarning(ex, "Validation error: {Message}", ex.Message);
            context.Response.StatusCode = (int)HttpStatusCode.BadRequest;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
        }
        catch (PlaidApiException ex)
        {
            // Plaid rejected the call (bad token, bank needs re-login, rate limit…). Surface its
            // user-safe message and error code so the client can react; it is not our server failing.
            logger.LogWarning(ex, "Plaid API error {ErrorType}/{ErrorCode} (request {RequestId})",
                ex.ErrorType, ex.ErrorCode, ex.RequestId);
            context.Response.StatusCode = (int)HttpStatusCode.BadGateway;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message, code = ex.ErrorCode }));
        }
        catch (AiServiceException ex)
        {
            // The AI provider failed (no credits, rate limit, outage, refusal). Not our server failing; the message is user-safe.
            logger.LogWarning(ex, "AI service error: {Message}", ex.Message);
            context.Response.StatusCode = (int)HttpStatusCode.BadGateway;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new { error = ex.Message }));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception");
            context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(new
            {
                error = "An internal server error occurred."
            }));
        }
    }
}

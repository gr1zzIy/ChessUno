using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RookFlux.Core;

namespace RookFlux.Api;

public sealed class ApiErrors(ILogger<ApiErrors> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception error, CancellationToken ct)
    {
        var (status, detail) = error switch
        {
            RequestError e => (e.Status, e.Message),
            RuleViolation e => (422, e.Message),
            BadHttpRequestException e => (e.StatusCode, "Перевірте запит."),
            DbUpdateConcurrencyException or DbUpdateException
                { InnerException: PostgresException { SqlState: "23505" } } =>
                (409, "Стан змінився. Оновіть кімнату."),
            _ => (500, "Внутрішня помилка сервера.")
        };
        if (status >= 500) log.LogError(error, "Request failed {TraceId}", context.TraceIdentifier);
        await Results.Problem(detail: detail, statusCode: status).ExecuteAsync(context);
        return true;
    }
}

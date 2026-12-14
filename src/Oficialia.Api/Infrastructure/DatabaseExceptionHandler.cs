using Microsoft.AspNetCore.Diagnostics;
using Npgsql;

namespace Oficialia.Api.Infrastructure;

// Turns PostgreSQL constraint errors into clear HTTP answers instead of a generic
// "500 Internal Server Error". Registered in Program.cs with AddExceptionHandler.
public sealed class DatabaseExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not PostgresException pg)
        {
            return false; // not ours: let the default handler answer 500
        }

        // PostgreSQL error codes: 23505 = unique violation, 23503 = foreign key violation.
        var (status, title) = pg.SqlState switch
        {
            PostgresErrorCodes.UniqueViolation => (StatusCodes.Status409Conflict, "Ya existe un registro con ese nombre."),
            PostgresErrorCodes.ForeignKeyViolation => (StatusCodes.Status409Conflict, "El registro está relacionado con otros datos."),
            _ => (0, ""),
        };

        if (status == 0)
        {
            return false;
        }

        context.Response.StatusCode = status;
        await Results.Problem(title: title, statusCode: status).ExecuteAsync(context);
        return true;
    }
}

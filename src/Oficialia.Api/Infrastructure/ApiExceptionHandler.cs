using Microsoft.AspNetCore.Diagnostics;
using Npgsql;
using Oficialia.Api.Features.Files;

namespace Oficialia.Api.Infrastructure;

// Thrown by repositories when the request is invalid in a way only the database
// can tell (e.g. the chosen sender was deleted). Becomes a 400 with field errors.
public sealed class RequestValidationException(string field, string message) : Exception(message)
{
    public string Field { get; } = field;
}

// Turns known exceptions into clear HTTP answers instead of a generic
// "500 Internal Server Error". Registered in Program.cs with AddExceptionHandler.
public sealed class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var result = exception switch
        {
            RequestValidationException v =>
                Results.ValidationProblem(new Dictionary<string, string[]> { [v.Field] = [v.Message] }),

            // PostgreSQL error codes: 23505 = unique violation, 23503 = foreign key violation
            // (an id that does not exist, e.g. a catalog value sent by an outdated client).
            PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } =>
                Results.Problem(title: "Ya existe un registro con ese nombre.", statusCode: StatusCodes.Status409Conflict),
            PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } =>
                Results.Problem(title: "Uno de los valores seleccionados no existe.", statusCode: StatusCodes.Status400BadRequest),

            FileServerUnavailableException =>
                Results.Problem(title: "No hay conexión con el servidor de archivos PDF. Intenta más tarde o avisa al administrador.",
                    statusCode: StatusCodes.Status503ServiceUnavailable),

            _ => null, // not ours: the default handler answers 500
        };

        if (result is null)
        {
            return false;
        }

        await result.ExecuteAsync(context);
        return true;
    }
}

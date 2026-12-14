using System.Text.Json;
using Dapper;

namespace Oficialia.Api.Infrastructure;

// Writes rows into audit_log ("bitácora": who changed what and when).
// It uses the request's DbSession, so the audit row is saved in the same transaction
// as the change it describes. The Auditing*Repository decorators call it.
public sealed class AuditWriter(DbSession session, ICurrentUser currentUser)
{
    // Values allowed by the CHECK constraint on audit_log.action.
    public const string Insert = "insert";
    public const string Update = "update";
    public const string Delete = "delete";
    public const string Login = "login";
    public const string LoginFailed = "login_failed";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // before/after: any object (usually a DTO); stored as JSON. userId overrides the
    // logged-in user, for the login endpoint where nobody is logged in yet.
    public async Task WriteAsync(
        string action, string entity, long? entityId, object? before, object? after,
        CancellationToken ct, int? userId = null)
    {
        var connection = await session.BeginAsync(ct);
        await connection.ExecuteAsync(
            new CommandDefinition(
                """
                INSERT INTO audit_log (app_user_id, action, entity, entity_id, before, after)
                VALUES (@userId, @action, @entity, @entityId, @before::jsonb, @after::jsonb)
                """,
                new
                {
                    userId = userId ?? currentUser.Id,
                    action,
                    entity,
                    entityId,
                    before = before is null ? null : JsonSerializer.Serialize(before, Json),
                    after = after is null ? null : JsonSerializer.Serialize(after, Json),
                },
                session.Transaction,
                cancellationToken: ct));
    }
}

using Oficialia.Api.Infrastructure;
using Oficialia.Shared.Users;

namespace Oficialia.Api.Features.Users;

// Decorator pattern: implements the same interface as UserRepository and wraps it.
// Reads go straight through; writes are passed on AND recorded in audit_log.
// UserRepository itself knows nothing about auditing.
// The password hash is never written to the audit log (ToDto() drops it).
public sealed class AuditingUserRepository(IUserRepository inner, AuditWriter audit) : IUserRepository
{
    private const string Entity = "app_user";

    public Task<UserRecord?> FindByUsernameAsync(string username, CancellationToken ct) => inner.FindByUsernameAsync(username, ct);

    public Task<UserRecord?> GetAsync(int id, CancellationToken ct) => inner.GetAsync(id, ct);

    public Task<IReadOnlyList<UserRecord>> ListAsync(CancellationToken ct) => inner.ListAsync(ct);

    public async Task<UserRecord> CreateAsync(string username, string fullName, string role, string passwordHash, CancellationToken ct)
    {
        var created = await inner.CreateAsync(username, fullName, role, passwordHash, ct);
        await audit.WriteAsync(AuditWriter.Insert, Entity, created.Id, null, created.ToDto(), ct);
        return created;
    }

    public async Task<UserRecord?> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct)
    {
        var before = await inner.GetAsync(id, ct);
        var after = await inner.UpdateAsync(id, request, ct);
        if (before is not null && after is not null)
        {
            await audit.WriteAsync(AuditWriter.Update, Entity, id, before.ToDto(), after.ToDto(), ct);
        }

        return after;
    }

    public async Task SetPasswordAsync(int id, string passwordHash, bool mustChange, CancellationToken ct)
    {
        await inner.SetPasswordAsync(id, passwordHash, mustChange, ct);
        // Only the fact is logged, never the password or its hash.
        await audit.WriteAsync(AuditWriter.Update, Entity, id, null, new { passwordChanged = true, mustChangePassword = mustChange }, ct);
    }

    // last_login_at is not audited here: the login endpoint writes its own "login" entry.
    public Task RecordLoginAsync(int id, CancellationToken ct) => inner.RecordLoginAsync(id, ct);
}

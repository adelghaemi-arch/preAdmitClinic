/*
 File: backend/src/Nabz.Infrastructure/V2/AccessService.cs
 Description: Authoritative session and record authorization policy
 Parent Dependencies: Nabz.Infrastructure, Nabz.Application
 */
using System.Security.Cryptography;
using System.Text;
using Nabz.Application.V2;
using Nabz.Domain.V2;

namespace Nabz.Infrastructure.V2;

public sealed class AccessService(IAccessRepository repository, TimeProvider clock) : IAccessService
{
    private const RecordScope OwnScopes = RecordScope.Profile | RecordScope.Appointment | RecordScope.Form | RecordScope.Journey | RecordScope.FollowUp;

    public Task<Actor?> ResolveSessionAsync(string token, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 512) return Task.FromResult<Actor?>(null);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        return repository.FindActorByTokenHashAsync(hash, clock.GetUtcNow(), ct);
    }

    public async Task<bool> CanAccessRecordAsync(Actor actor, long recordId, RecordScope scope, CancellationToken ct)
    {
        if (scope == RecordScope.None) return false;
        var personId = await repository.GetRecordPersonIdAsync(recordId, ct);
        if (personId is null) return false;
        // نقش فنی یا دانستن شناسه پرونده به خودی خود مجوز درمانی ایجاد نمی‌کند.
        if (actor.Roles.Contains(Role.Owner) && personId == actor.PersonId && (OwnScopes & scope) == scope)
            return true;
        var grants = await repository.GetGrantedScopesAsync(actor.AccountId, recordId, clock.GetUtcNow(), ct);
        return (grants & scope) == scope;
    }

    public async Task RequireRecordAsync(Actor actor, long recordId, RecordScope scope, CancellationToken ct)
    {
        if (!await CanAccessRecordAsync(actor, recordId, scope, ct)) throw new AccessDeniedException();
    }
}

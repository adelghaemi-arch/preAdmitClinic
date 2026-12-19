/*
 File: backend/src/Nabz.Application/V2/BootstrapContracts.cs
 Description: Explicit one-time installation identity and fallback physician setup
 Parent Dependencies: Nabz.Domain
*/
using Nabz.Domain.V2;

namespace Nabz.Application.V2;

public sealed record VerifiedBootstrapPerson(string NationalId, string FirstName, string LastName, string Mobile, string VerificationReference);
public sealed record BootstrapCommand(string HospitalName, VerifiedBootstrapPerson ProductAdministrator, VerifiedBootstrapPerson HospitalAdministrator, VerifiedBootstrapPerson FallbackPhysician);
public sealed record BootstrapInvitation(Role Role, Guid AccountId, string ActivationCode, DateTimeOffset ExpiresAt);
public sealed record BootstrapResult(IReadOnlyList<BootstrapInvitation> Invitations);

public interface IBootstrapRepository
{
    Task<bool> IsInitialIdentityStateEmptyAsync(CancellationToken ct);
    void AddPerson(Person person);
    void AddAccount(Account account);
    void AddRecord(HealthRecord record);
    void AddRole(RoleAssignment role);
    void AddCredential(AccountCredential credential);
    void AddHospitalProfile(HospitalProfile profile);
}
public interface IBootstrapService
{
    Task<BootstrapResult> InitializeAsync(BootstrapCommand command, CancellationToken ct);
}

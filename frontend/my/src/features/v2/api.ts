/*
 File: frontend/my/src/features/v2/api.ts
 Description: Typed V2 API adapter; no legacy workspace snapshot or persistent credentials
 Parent Dependencies: Fetch API
*/
export type Role = "ProductAdmin" | "HospitalAdmin" | "Clinician" | "Reception" | "UnitOperator" | "Supervisor" | "Owner" | "Companion";
export type RecordScope = "Profile" | "Appointment" | "Form" | "Journey" | "Result" | "Report" | "FollowUp" | "File";
export type SelectableRecord = { recordId: string; isSelf: boolean; canViewProfile: boolean; firstName: string | null; lastName: string | null };
export type SelectableRecordPage = { items: SelectableRecord[]; page: number; hasNext: boolean };
export type LoginMode = "Password" | "Activation";
export type LoginChallenge = { challengeId: string; expiresAt: string };
export type IssuedSession = { token: string; expiresAt: string };
export type Invitation = { accountId: string; expiresAt: string; activationCode: string | null; isReplay: boolean };
export type ProvisionedAccount = { accountId: string; personId: string; initialRole: Role };
export type CompanionConsent = { recordId: string; companionAccountId: string; scopes: string; validUntil: string | null; active: boolean };
type CommandResult<T> = { value: T; isReplay: boolean };
export type RecordSummary = { recordId: string; personId: string; firstName: string; lastName: string };
export type ImportRow = { nationalId: string; mobile: string; firstName: string; lastName: string; birthDate?: string; gender?: string; personnelCode?: string };
export type ImportResult = { row: number; status: "Imported" | "Rejected" | "Duplicate" | "Conflict"; code?: string; recordId?: string; episodeId?: string };

const root = "/api/v1";
export class V2ApiError extends Error {
  constructor(public readonly status: number) { super("V2 request failed"); }
}
async function request<T>(token: string, path: string, signal: AbortSignal, body?: unknown): Promise<T> {
  const response = await fetch(root + path, {
    method: body === undefined ? "GET" : "POST",
    headers: { ...(token ? { Authorization: "Bearer " + token } : {}), ...(body === undefined ? {} : { "Content-Type": "application/json" }) },
    body: body === undefined ? undefined : JSON.stringify(body),
    cache: "no-store",
    credentials: "omit",
    signal,
  });
  if (!response.ok) throw new V2ApiError(response.status);
  if (response.status === 204) return undefined as T;
  return response.json() as Promise<T>;
}
export const v2Api = {
  startLogin: (nationalId: string, secret: string, mode: LoginMode, signal: AbortSignal) =>
    request<LoginChallenge>("", "/session/start", signal, { nationalId, secret, mode }),
  finishLogin: (challengeId: string, code: string, newPassword: string | null, signal: AbortSignal) =>
    request<IssuedSession>("", "/session/finish", signal, { challengeId, code, newPassword }),
  inviteAccount: (token: string, accountId: string, verificationReference: string, signal: AbortSignal) =>
    request<Invitation>(token, "/accounts/invitation", signal, { commandId: crypto.randomUUID(), accountId, verificationReference }),
  logout: (token: string, signal: AbortSignal) => request<void>(token, "/session/logout", signal, {}),
  provisionAccount: (token: string, personId: string, initialRole: Role, signal: AbortSignal) =>
    request<CommandResult<ProvisionedAccount>>(token, "/accounts", signal, { commandId: crypto.randomUUID(), personId, initialRole }),
  grantCompanion: (token: string, recordId: string, companionAccountId: string, scopes: RecordScope[], validUntil: string | null, signal: AbortSignal) =>
    request<CommandResult<CompanionConsent>>(token, "/companion-consents", signal, { commandId: crypto.randomUUID(), recordId, companionAccountId, scopes: scopes.join(", "), validUntil }),
  revokeCompanion: (token: string, recordId: string, companionAccountId: string, signal: AbortSignal) =>
    request<CommandResult<CompanionConsent>>(token, "/companion-consents/revoke", signal, { commandId: crypto.randomUUID(), recordId, companionAccountId }),
  subjects: (token: string, page: number, signal: AbortSignal) =>
    request<SelectableRecordPage>(token, "/session/subjects?page=" + encodeURIComponent(page) + "&pageSize=25", signal),
  selectSubject: (token: string, recordId: string, signal: AbortSignal) =>
    request<SelectableRecord>(token, "/session/subjects/" + encodeURIComponent(recordId), signal),
  session: (token: string, signal: AbortSignal) => request<{roles: Role[]}>(token, "/session", signal),
  record: (token: string, id: string, signal: AbortSignal) => request<RecordSummary>(token, "/records/" + encodeURIComponent(id), signal),
  importMembers: (token: string, contractId: string, rows: ImportRow[], signal: AbortSignal) =>
    request<ImportResult[]>(token, "/contracts/" + encodeURIComponent(contractId) + "/members/import", signal, rows),
};

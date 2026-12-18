/*
 File: frontend/my/src/features/v2/api.ts
 Description: Typed V2 API adapter; no legacy workspace snapshot or persistent credentials
 Parent Dependencies: Fetch API
*/
export type Role = "ProductAdmin" | "HospitalAdmin" | "Clinician" | "Reception" | "UnitOperator" | "Supervisor" | "Owner" | "Companion";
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
    headers: { Authorization: "Bearer " + token, ...(body === undefined ? {} : { "Content-Type": "application/json" }) },
    body: body === undefined ? undefined : JSON.stringify(body),
    cache: "no-store",
    credentials: "omit",
    signal,
  });
  if (!response.ok) throw new V2ApiError(response.status);
  return response.json() as Promise<T>;
}
export const v2Api = {
  session: (token: string, signal: AbortSignal) => request<{roles: Role[]}>(token, "/session", signal),
  record: (token: string, id: string, signal: AbortSignal) => request<RecordSummary>(token, "/records/" + encodeURIComponent(id), signal),
  importMembers: (token: string, contractId: string, rows: ImportRow[], signal: AbortSignal) =>
    request<ImportResult[]>(token, "/contracts/" + encodeURIComponent(contractId) + "/members/import", signal, rows),
};

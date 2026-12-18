/*
 File: frontend/my/src/lib/reception-queue-filters.ts
 Description: فیلتر صف پذیرش — کلینیک/قرارداد؛ ماندگاری sessionStorage (per-tab)
 Parent Dependencies: types/clinic
 */

import type { ClinicSnapshot, CorporateContract, PatientFullDto } from "@/types/clinic";

export const RECEPTION_QUEUE_FILTERS_KEY = "nabz.reception.queueFilters.v1";

export type ReceptionIdFilter = "all" | string[];

export interface ReceptionQueueFilters {
  clinicIds: ReceptionIdFilter;
  contractIds: ReceptionIdFilter;
}

export const DEFAULT_RECEPTION_QUEUE_FILTERS: ReceptionQueueFilters = {
  clinicIds: "all",
  contractIds: "all",
};

export function loadReceptionQueueFilters(): ReceptionQueueFilters {
  try {
    const raw = sessionStorage.getItem(RECEPTION_QUEUE_FILTERS_KEY);
    if (!raw) return { ...DEFAULT_RECEPTION_QUEUE_FILTERS };
    const parsed = JSON.parse(raw) as Partial<ReceptionQueueFilters>;
    return {
      clinicIds: normalizeIdFilter(parsed.clinicIds),
      contractIds: normalizeIdFilter(parsed.contractIds),
    };
  } catch {
    return { ...DEFAULT_RECEPTION_QUEUE_FILTERS };
  }
}

export function saveReceptionQueueFilters(filters: ReceptionQueueFilters): void {
  try {
    sessionStorage.setItem(RECEPTION_QUEUE_FILTERS_KEY, JSON.stringify(filters));
  } catch {
    /* private mode */
  }
}

export function clearReceptionQueueFilters(): void {
  try {
    sessionStorage.removeItem(RECEPTION_QUEUE_FILTERS_KEY);
  } catch {
    /* ignore */
  }
}

function normalizeIdFilter(value: unknown): ReceptionIdFilter {
  if (value === "all" || value == null) return "all";
  if (!Array.isArray(value)) return "all";
  const ids = value.map((x) => String(x).trim()).filter(Boolean);
  return ids.length === 0 ? "all" : ids;
}

export function toggleIdInFilter(current: ReceptionIdFilter, id: string, allIds: string[]): ReceptionIdFilter {
  if (current === "all") {
    const next = allIds.filter((x) => x !== id);
    return next.length === 0 ? "all" : next;
  }
  if (current.includes(id)) {
    const next = current.filter((x) => x !== id);
    return next.length === 0 ? "all" : next;
  }
  const next = [...current, id];
  if (allIds.length > 0 && allIds.every((x) => next.includes(x))) return "all";
  return next;
}

export function isIdSelected(filter: ReceptionIdFilter, id: string): boolean {
  return filter === "all" || filter.includes(id);
}

/** قراردادهای قابل‌نمایش نسبت به فیلتر کلینیک (از روی بیمار لینک‌شده). */
export function contractsForClinicFilter(
  contracts: CorporateContract[],
  patients: PatientFullDto[],
  clinicFilter: ReceptionIdFilter
): CorporateContract[] {
  if (clinicFilter === "all") return contracts;
  const allowedClinics = new Set(clinicFilter);
  const patientsByKey = new Map<string, PatientFullDto>();
  for (const p of patients) {
    if (p.serverId) patientsByKey.set(p.serverId, p);
    patientsByKey.set(String(p.id), p);
    if (p.nationalId) patientsByKey.set(`nid:${p.nationalId}`, p);
  }
  return contracts.filter((c) =>
    c.members.some((m) => {
      const p =
        (m.linkedPatientServerId && patientsByKey.get(m.linkedPatientServerId)) ||
        (m.linkedPatientId != null && patientsByKey.get(String(m.linkedPatientId))) ||
        patientsByKey.get(`nid:${m.nationalId}`);
      const clinicId = (p?.clinicId || "").trim();
      return clinicId ? allowedClinics.has(clinicId) : false;
    })
  );
}

export function patientMatchesReceptionFilters(
  patient: PatientFullDto,
  filters: ReceptionQueueFilters,
  snapshot: Pick<ClinicSnapshot, "contracts" | "platform">
): boolean {
  const clinics = snapshot.platform.clinics ?? [];
  if (filters.clinicIds !== "all") {
    const clinicId = (patient.clinicId || "").trim();
    if (!clinicId || !filters.clinicIds.includes(clinicId)) return false;
  }

  if (filters.contractIds !== "all") {
    const allowed = new Set(filters.contractIds);
    const membership = snapshot.contracts.some((c) => {
      const cid = String(c.serverId || c.id);
      if (!allowed.has(cid) && !allowed.has(String(c.id))) return false;
      return c.members.some(
        (m) =>
          m.nationalId === patient.nationalId ||
          m.linkedPatientId === patient.id ||
          (m.linkedPatientServerId &&
            patient.serverId &&
            m.linkedPatientServerId === patient.serverId)
      );
    });
    if (!membership) return false;
  }

  return true;
}

export function filterPatientsForReception(
  patients: PatientFullDto[],
  filters: ReceptionQueueFilters,
  snapshot: Pick<ClinicSnapshot, "contracts" | "platform">
): PatientFullDto[] {
  if (filters.clinicIds === "all" && filters.contractIds === "all") return patients;
  return patients.filter((p) => patientMatchesReceptionFilters(p, filters, snapshot));
}

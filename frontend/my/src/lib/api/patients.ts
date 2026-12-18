/*
 File: frontend/my/src/lib/api/patients.ts
 Description: API بیمار — جستجو/chart پزشک، آدرس منزل، پروفایل، تاریخچه HisReception پرونده
 Parent Dependencies: api/http.ts, api/contracts (Dto)
 */

import { apiFetch, ApiError } from "@/lib/api/http";
import type { ApiHisReceptionDto } from "@/lib/api/contracts";

/** DTO بیمار از Search/Get (camelCase API) */
export interface ApiPatientDto {
  id: string;
  firstName: string;
  lastName: string;
  fullName: string;
  nationalId: string;
  phone: string;
  birthDate?: string | null;
  age?: number | null;
  gender?: string | null;
  maritalStatus?: string | null;
  intakeCompleted: boolean;
  assignedPathwayTitle?: string | null;
  ownerUserId?: string | null;
  fatherName?: string | null;
  scheduledVisitDate?: string | null;
}

export interface ApiDocumentGroupSummaryDto {
  id: string;
  patientId: string;
  documentType: string;
  typeLabelFa: string;
  fileCount: number;
}

export interface ClinicalChartFilledAnswerApi {
  itemCode: string;
  labelFa: string;
  valueCode?: string | null;
  valueRaw?: string | null;
  notes?: string | null;
  isRedFlag?: boolean;
  hasNotes?: boolean;
  isSpecial?: boolean;
}

export interface ClinicalChartSectionApi {
  sectionCode: string;
  sectionTitle: string;
  answers: ClinicalChartFilledAnswerApi[];
}

export interface ClinicalChartSummaryApi {
  responseId: string;
  formId: string;
  formTitle: string;
  formCode: string;
  authorUserId: string;
  status: string;
  submittedAt?: string | null;
  filledCount: number;
  /** کل آیتم‌های قابل‌پاسخ (منهای skip) — برای نمایش ناقص */
  itemCount?: number;
  filledSections?: ClinicalChartSectionApi[];
}

export interface PatientChartApi {
  patient: ApiPatientDto;
  formStatus?: string | null;
  formId?: string | null;
  formCode?: string | null;
  documents: ApiDocumentGroupSummaryDto[];
  portraitStorageKey?: string | null;
  recentGps?: unknown[];
  openClinicalVisitId?: string | null;
  clinicalSummaries?: ClinicalChartSummaryApi[] | null;
}

/** UC-SPC-01/02 — فهرست/جستجوی بیماران کلینیک برای پزشک */
export async function searchPatients(clinicId: string, q?: string | null, take = 50) {
  const params = new URLSearchParams({ clinicId, take: String(take) });
  const term = (q ?? "").trim();
  if (term) params.set("q", term);
  return apiFetch<ApiPatientDto[]>(`/api/patients/search?${params.toString()}`);
}

/** UC-SPC-04 — chart پزشکی (shell سبک؛ خلاصه بالینی جدا) */
export async function fetchPatientChart(patientId: string): Promise<PatientChartApi> {
  return apiFetch<PatientChartApi>(`/api/patients/${encodeURIComponent(patientId)}/chart`);
}

/** خلاصه فرم‌های visit باز — lazy بعد از shell */
export async function fetchClinicalChartSummaries(
  patientId: string
): Promise<ClinicalChartSummaryApi[]> {
  return apiFetch<ClinicalChartSummaryApi[]>(
    `/api/patients/${encodeURIComponent(patientId)}/clinical-summaries`
  );
}

/** UC-SPC-22 / UC-ADM-37 — تاریخچه مراجعات HIS فقط‌خواندنی روی پرونده */
export async function fetchPatientHisReceptions(
  patientId: string,
  opts?: { from?: string; to?: string; includeCancelled?: boolean }
): Promise<ApiHisReceptionDto[]> {
  const qs = new URLSearchParams();
  if (opts?.from) qs.set("from", opts.from);
  if (opts?.to) qs.set("to", opts.to);
  if (opts?.includeCancelled) qs.set("includeCancelled", "true");
  const q = qs.toString();
  return apiFetch(
    `/api/patients/${encodeURIComponent(patientId)}/his-receptions${q ? `?${q}` : ""}`
  );
}

/** استعلام کدملی — UC-SPC-03 */
export async function lookupPatientByNationalId(clinicId: string, nationalId: string) {
  const params = new URLSearchParams({ clinicId, nationalId: nationalId.trim() });
  return apiFetch<{
    ok: boolean;
    found: boolean;
    inContract: boolean;
    blocked: boolean;
    error?: string | null;
    patient?: ApiPatientDto | null;
  }>(`/api/patients/by-national-id?${params.toString()}`);
}

export async function fetchPatientChartOrNull(patientId: string): Promise<PatientChartApi | null> {
  try {
    return await fetchPatientChart(patientId);
  } catch (e) {
    if (e instanceof ApiError && e.status === 404) return null;
    throw e;
  }
}

export interface UpdatePatientHomePayload {
  homeLat: number;
  homeLon: number;
  homeAddress: string;
  homePlaque?: string | null;
  homeUnit?: string | null;
  homePostalCode?: string | null;
}

export interface UpdatePatientProfilePayload {
  firstName?: string | null;
  lastName?: string | null;
  fatherName?: string | null;
  birthDate?: string | null;
  clearBirthDate?: boolean;
  maritalStatus?: string | null;
  gender?: string | null;
  homeLat?: number | null;
  homeLon?: number | null;
  homeAddress?: string | null;
  homePlaque?: string | null;
  homeUnit?: string | null;
  homePostalCode?: string | null;
  applyHome?: boolean;
}

export interface PatientProfileRevisionDto {
  id: string;
  at: string;
  field: string;
  oldValue?: string | null;
  newValue?: string | null;
  changedByUserId: string;
  source: string;
}

export interface OwnerIntakeSnapshotApi {
  patient: {
    id: string;
    firstName: string;
    lastName: string;
    fullName: string;
    nationalId: string;
    phone: string;
    birthDate?: string | null;
    age?: number | null;
    gender?: string | null;
    maritalStatus?: string | null;
    intakeCompleted: boolean;
    assignedPathwayTitle?: string | null;
    ownerUserId?: string | null;
    homeLat?: number | null;
    homeLon?: number | null;
    homeAddress?: string | null;
    homePlaque?: string | null;
    homeUnit?: string | null;
    homePostalCode?: string | null;
    journeyIntroSeen?: boolean;
    fatherName?: string | null;
    scheduledVisitDate?: string | null;
    /** UC-OWN-17 — QR برای اتصال همراه */
    qrToken?: string | null;
  };
  formStatus?: string | null;
  formId?: string | null;
  formCode?: string | null;
  documentGroupCount: number;
  hasPortrait: boolean;
  /** کلید فایل پرتره برای تامنیل اطلاعات پایه */
  portraitStorageKey?: string | null;
  gpsPointCount: number;
  intakeGate: string;
  intakeGateMessage?: string | null;
  /** introduced | not_introduced | mobile_mismatch */
  hospitalIntroStatus?: string | null;
  hospitalName?: string | null;
  introducedMobileMasked?: string | null;
  profileComplete?: boolean;
  /** ایستگاه‌های مسیر تخصیص‌یافته + وضعیت تأیید خوداظهاری (UC-OWN-14) */
  pathwayItinerary?: PathwayItineraryStationApi[] | null;
  /** درصد پیشرفت پیش‌نویس پرسشنامه (۰–۱۰۰) */
  formProgressPct?: number;
}

export interface PathwayItineraryStationApi {
  stationDefId: string;
  roomCode: string;
  titleFa: string;
  stepOrder: number;
  isOptional: boolean;
  confirmed: boolean;
  confirmedAt?: string | null;
}

export async function updatePatientHome(serverPatientId: string, body: UpdatePatientHomePayload) {
  return apiFetch(`/api/patients/${encodeURIComponent(serverPatientId)}/home`, {
    method: "PUT",
    body: {
      homeLat: body.homeLat,
      homeLon: body.homeLon,
      homeAddress: body.homeAddress,
      homePlaque: body.homePlaque ?? null,
      homeUnit: body.homeUnit ?? null,
      homePostalCode: body.homePostalCode ?? null,
    },
  });
}

export async function fetchOwnerIntakeSnapshot() {
  return apiFetch<OwnerIntakeSnapshotApi>("/api/patients/mine/intake-snapshot");
}

/** UC-OWN-14 — تأیید حضور در ایستگاه مسیر پس از hold سمت کلاینت */
export async function confirmPathwayStation(stationDefId: string) {
  return apiFetch<PathwayItineraryStationApi>(
    `/api/patients/mine/pathway-stations/${encodeURIComponent(stationDefId)}/confirm`,
    { method: "POST" },
  );
}

/** مایلستون دیدن مقدمهٔ مسیر — persist سرور. */
export async function dismissJourneyIntro() {
  return apiFetch<{
    id: string;
    journeyIntroSeen: boolean;
    intakeCompleted: boolean;
  }>("/api/patients/mine/journey-intro-seen", { method: "POST" });
}

export async function updateMyPatientProfile(body: UpdatePatientProfilePayload) {
  return apiFetch("/api/patients/mine/profile", { method: "PUT", body });
}

export async function updatePatientProfile(serverPatientId: string, body: UpdatePatientProfilePayload) {
  return apiFetch(`/api/patients/${encodeURIComponent(serverPatientId)}/profile`, {
    method: "PUT",
    body,
  });
}

export async function fetchPatientProfileRevisions(serverPatientId: string, take = 100) {
  return apiFetch<PatientProfileRevisionDto[]>(
    `/api/patients/${encodeURIComponent(serverPatientId)}/profile-revisions?take=${take}`
  );
}

export async function uploadFileBlob(
  blob: Blob,
  fileName: string,
  serverPatientId?: string | null,
  sessionId?: string | null
) {
  const form = new FormData();
  form.append("file", blob, fileName);
  // patientId → شارد مسیر yyyy/NNN روی سرور
  if (serverPatientId) form.append("patientId", serverPatientId);
  // sessionId فقط برای فریم پوشش‌دار ضدتقلب (NBZ1)
  if (sessionId) form.append("sessionId", sessionId);
  return apiFetch<{
    ok: boolean;
    storageKey: string;
    fileName: string;
    contentType: string;
    sizeBytes: number;
  }>("/api/files", { method: "POST", body: form });
}

export async function postPatientPortrait(serverPatientId: string, storageKey: string) {
  return apiFetch("/api/evidence/photos", {
    method: "POST",
    body: { patientId: serverPatientId, storageKey },
  });
}

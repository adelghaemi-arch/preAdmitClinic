/*
 File: frontend/my/src/components/SpecialistProfile.tsx
 Description: فهرست بیماران + پرونده + تکمیل فرم بالینی با مینیمایز پایدار (UC-SPC-21)
 Parent Dependencies: FormResponseSummary, ClinicalFormFillPanel, clinical-chart-form-session
 */
import { ResultAttachment } from "./ResultAttachment";

import { AppInput } from "@/components/AppInput";
import React, { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  AlertTriangle,
  FlaskConical,
  FolderOpen,
  Maximize2,
  Minimize2,
  Pill,
  Search,
  ShieldAlert,
  Stethoscope,
  X,
} from "lucide-react";
import type { ClinicSnapshot, PatientFullDto, PatientIntakeDocumentGroup } from "@/types/clinic";
import { formatFaTime, toFaDigits } from "@/lib/persian";
import {
  extractFamilyHistoryFromResponse,
  extractSurgeriesFromResponse,
  resolveFormFromResponse,
  submittedResponse,
} from "@/lib/form-engine";
import { FormResponseSummary } from "./FormResponseSummary";
import { IntakeFileThumbGrid } from "./IntakeFileThumbGrid";
import type { SpecialistDirectoryRow } from "@/lib/specialist-patient-map";
import { intakeDocumentLabelFa, isIntakeDocumentType } from "@/lib/intake-documents";
import { SpecialistReportRunner } from "@/features/report-builder/SpecialistReportRunner";
import {
  ClinicalFormFillPanel,
  type ClinicalFormFillPanelHandle,
} from "./ClinicalFormFillPanel";
import {
  closeChartForm,
  createIdleChartFormSession,
  expandChartForm,
  minimizeChartForm,
  shouldShowChartFormDock,
  switchChartFormPatient,
  type ChartFormSessionState,
} from "@/lib/clinical-chart-form-session";

type SpecialistSection = "waiting" | "brief";

/** وضعیت پاسخ بالینی برای نمایش فارسی در کارت خلاصه */
function clinicalResponseStatusFa(raw?: string | null): string {
  const s = (raw ?? "").toLowerCase();
  if (s === "draft") return "پیش‌نویس";
  if (s === "submitted") return "ارسال‌شده";
  return raw?.trim() || "—";
}

interface SpecialistProfileProps {
  snapshot: ClinicSnapshot;
  onSwitchToPatientMobile: (patientId: number) => void;
  onAction: (payload: Record<string, unknown>) => Promise<unknown>;
  busy: boolean;
  embedded?: boolean;
  initialSection?: SpecialistSection;
  onSectionChange?: (section: SpecialistSection) => void;
  initialPatientId?: number;
  /** Logged-in app user id — used to default the doctor desk from staff.appUserId. */
  sessionUserId?: number;
  /** هم‌ترازی بیمار پرونده با orchestrator (clinical-forms و URL) */
  onSelectPatient?: (patientId: number) => void;
  /** نام پزشک لاگین برای autofill «پزشک گزارش‌کننده» */
  actorFullName?: string;
}

function groupDocumentsByType(docs: PatientIntakeDocumentGroup[] | undefined) {
  const map = new Map<string, PatientIntakeDocumentGroup[]>();
  for (const g of docs ?? []) {
    const key = g.typeLabelFa || (isIntakeDocumentType(g.documentType) ? intakeDocumentLabelFa(g.documentType) : g.documentType);
    const list = map.get(key) ?? [];
    list.push(g);
    map.set(key, list);
  }
  return [...map.entries()];
}

export function SpecialistProfile({
  snapshot,
  onSwitchToPatientMobile: _onSwitchToPatientMobile,
  onAction,
  busy,
  initialSection = "brief",
  onSectionChange,
  embedded = false,
  initialPatientId,
  sessionUserId,
  onSelectPatient,
  actorFullName = "",
}: SpecialistProfileProps) {
  // _onSwitchToPatientMobile تا پذیرش/مسیر V2 در props می‌ماند؛ در demock v1 مصرف ندارد
  void _onSwitchToPatientMobile;
  const specialistStaff = useMemo(
    () => snapshot.staff.filter((s) => s.role === "specialist" && s.isActive && s.roomCode),
    [snapshot.staff]
  );

  // When opened from the dashboard for a specific patient, focus the room that
  // patient is actually routed to; otherwise prefer the logged-in doctor's desk.
  const focusPatient = initialPatientId
    ? snapshot.patients.find((p) => p.id === initialPatientId)
    : undefined;
  const focusRoomCode =
    focusPatient?.stations.find(
      (s) => s.category === "specialist" && s.status !== "completed"
    )?.roomCode ??
    focusPatient?.stations.find((s) => s.category === "specialist")?.roomCode;

  const linkedDoc =
    sessionUserId != null
      ? specialistStaff.find((s) => s.appUserId === sessionUserId)
      : undefined;

  const defaultDoc =
    (focusRoomCode
      ? specialistStaff.find((s) => s.roomCode === focusRoomCode)
      : undefined) ??
    linkedDoc ??
    specialistStaff.find((s) => s.roomCode === "PULMO") ??
    specialistStaff[0];

  const [activeStaffId, setActiveStaffId] = useState<number>(
    defaultDoc?.id ?? 1
  );
  const [section, setLocalSection] = useState<SpecialistSection>(
    initialSection === "brief" ? "brief" : "waiting"
  );
  const setSection = (next: SpecialistSection) => {
    setLocalSection(next);
    onSectionChange?.(next);
  };

  const activeDoctor =
    specialistStaff.find((s) => s.id === activeStaffId) ?? specialistStaff[0];
  const doctorRoomCode = activeDoctor?.roomCode ?? "PULMO";

  // Patients whose pathway today includes this specialist's room
  const myPatients = useMemo(() => {
    return snapshot.patients
      .map((p) => {
        const myStation = p.stations.find((s) => s.roomCode === doctorRoomCode);
        return myStation ? { patient: p, myStation } : null;
      })
      .filter(
        (
          item
        ): item is {
          patient: PatientFullDto;
          myStation: PatientFullDto["stations"][number];
        } => Boolean(item)
      )
      .sort((a, b) => {
        // Manual room queue rank first, then arrival time; completed visits at the end.
        const weight = (s: PatientFullDto["stations"][number]) => s.status === "in_progress" ? 0 : s.status === "waiting" || s.status === "checked_in" ? 1 : s.status === "completed" ? 3 : 2;
        if (weight(a.myStation) !== weight(b.myStation)) return weight(a.myStation) - weight(b.myStation);
        const ra = a.myStation.queueRank || Number.MAX_SAFE_INTEGER, rb = b.myStation.queueRank || Number.MAX_SAFE_INTEGER;
        if (ra !== rb) return ra - rb;
        return (a.myStation.enteredQueueAt ? new Date(a.myStation.enteredQueueAt).getTime() : 0) - (b.myStation.enteredQueueAt ? new Date(b.myStation.enteredQueueAt).getTime() : 0);
      });
  }, [snapshot.patients, doctorRoomCode]);

  const [selectedPatientId, setSelectedPatientId] = useState<number>(
    myPatients.some((x) => x.patient.id === initialPatientId)
      ? (initialPatientId as number)
      : (myPatients.find(
          (x) =>
            x.myStation.status === "checked_in" ||
            x.myStation.status === "waiting" ||
            x.myStation.status === "in_progress"
        )?.patient.id ??
        myPatients[0]?.patient.id ??
        initialPatientId ??
        0)
  );

  const [directory, setDirectory] = useState<SpecialistDirectoryRow[]>([]);
  const [directoryQuery, setDirectoryQuery] = useState("");
  const [directoryBusy, setDirectoryBusy] = useState(false);
  const [directoryError, setDirectoryError] = useState("");
  const [chartBusy, setChartBusy] = useState(false);
  // UC-SPC-21 — پنل فرم روی پرونده + داک مینیمایز
  const [chartFormSession, setChartFormSession] = useState<ChartFormSessionState>(() =>
    createIdleChartFormSession(initialPatientId ?? 0)
  );
  const [chartFormDirty, setChartFormDirty] = useState(false);
  const [chartFormFlushError, setChartFormFlushError] = useState("");
  const fillPanelRef = useRef<ClinicalFormFillPanelHandle>(null);

  const clinicId =
    snapshot.platform.clinics.find((c) => c.isCurrentTenant)?.id ??
    snapshot.platform.clinics[0]?.id ??
    "";

  const loadDirectory = useCallback(
    async (q: string) => {
      setDirectoryBusy(true);
      setDirectoryError("");
      try {
        const data = (await onAction({
          action: "SEARCH_SPECIALIST_PATIENTS",
          clinicId,
          query: q,
          take: 50,
          silent: true,
        })) as { ok?: boolean; candidates?: SpecialistDirectoryRow[] };
        setDirectory(Array.isArray(data?.candidates) ? data.candidates : []);
      } catch (e) {
        setDirectory([]);
        setDirectoryError(e instanceof Error ? e.message : "بارگذاری فهرست بیماران انجام نشد.");
      } finally {
        setDirectoryBusy(false);
      }
    },
    [clinicId, onAction]
  );

  useEffect(() => {
    if (section !== "waiting") return;
    void loadDirectory(directoryQuery);
    // فقط ورود به تب فهرست — جستجوی بعدی با دکمه
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [section]);

  // فیلتر صف اتاق تا پذیرش V2 خاموش است — همیشه فهرست کامل API
  const visibleDirectory = directory;

  const hydratedPatient =
    snapshot.patients.find((p) => p.id === selectedPatientId) ??
    snapshot.patients.find((p) => p.serverId && directory.some((d) => d.serverId === p.serverId && d.localId === selectedPatientId));

  const queueEntry = myPatients.find((x) => x.patient.id === selectedPatientId);

  // پرونده hydrate‌شده از API اولویت دارد؛ صف اتاق فقط برای فراخوان/اتمام
  const activePatient: PatientFullDto | undefined =
    hydratedPatient ?? queueEntry?.patient ?? myPatients[0]?.patient;

  // اگر chart بدون formDef merge شده، از پاسخ + کاتالوگ snapshot دوباره استخراج کن
  const familyHistoryItems = useMemo(() => {
    if (!activePatient) return [];
    if (activePatient.familyHistory?.length) return activePatient.familyHistory;
    const response = submittedResponse(activePatient);
    const form = resolveFormFromResponse(snapshot.forms ?? [], response);
    if (!form || !response) return [];
    return extractFamilyHistoryFromResponse(form, response);
  }, [activePatient, snapshot.forms]);

  const surgeryItems = useMemo(() => {
    if (!activePatient) return [];
    if (activePatient.surgeries?.length) return activePatient.surgeries;
    const response = submittedResponse(activePatient);
    const form = resolveFormFromResponse(snapshot.forms ?? [], response);
    if (!form || !response) return [];
    return extractSurgeriesFromResponse(form, response);
  }, [activePatient, snapshot.forms]);

  const activeEntry = activePatient
    ? {
        patient: activePatient,
        myStation:
          queueEntry?.myStation ??
          activePatient.stations.find((s) => s.roomCode === doctorRoomCode) ??
          activePatient.stations[0] ?? {
            id: 0,
            patientId: activePatient.id,
            roomCode: doctorRoomCode,
            roomName: activeDoctor?.specialtyOrDept ?? "مطب",
            category: "specialist",
            stepOrder: 1,
            status: "pending" as const,
            enteredQueueAt: null,
            checkedInAt: null,
            startedAt: null,
            completedAt: null,
            spentMinutes: 0,
            addedByDoctor: null,
            queueRank: 0,
            queueAhead: 0,
            estimatedWaitMinutes: 0,
          },
      }
    : undefined;

  const selectPatientLocal = useCallback(
    async (nextId: number): Promise<boolean> => {
      if (nextId === selectedPatientId) {
        onSelectPatient?.(nextId);
        return true;
      }
      let flushOk = true;
      if (chartFormSession.mode !== "idle" && chartFormDirty) {
        flushOk = (await fillPanelRef.current?.flushDraft()) ?? false;
        if (!flushOk) {
          setChartFormFlushError("پیش‌نویس ذخیره نشد؛ تعویض بیمار انجام نشد.");
          return false;
        }
      }
      const switched = switchChartFormPatient(chartFormSession, nextId, {
        dirty: chartFormDirty,
        flushOk,
      });
      if (!switched.ok) {
        setChartFormFlushError("پیش‌نویس ذخیره نشد؛ تعویض بیمار انجام نشد.");
        return false;
      }
      setChartFormSession(switched.state);
      setChartFormDirty(false);
      setChartFormFlushError("");
      setSelectedPatientId(nextId);
      onSelectPatient?.(nextId);
      return true;
    },
    [selectedPatientId, chartFormSession, chartFormDirty, onSelectPatient]
  );

  const openChart = async (row: SpecialistDirectoryRow) => {
    setChartBusy(true);
    try {
      const data = (await onAction({
        action: "OPEN_SPECIALIST_CHART",
        serverPatientId: row.serverId,
      })) as { ok?: boolean; patientId?: number };
      const nextId = Number(data?.patientId ?? row.localId);
      const ok = await selectPatientLocal(nextId);
      if (!ok) return;
      setSection("brief");
    } catch {
      // toast از orchestrator
    } finally {
      setChartBusy(false);
    }
  };

  const handleDoctorSwitch = (staffId: number) => {
    setActiveStaffId(staffId);
    const nextDoc = specialistStaff.find((s) => s.id === staffId);
    if (nextDoc?.roomCode) {
      const candidates = snapshot.patients.filter((p) =>
        p.stations.some((s) => s.roomCode === nextDoc.roomCode)
      );
      const priority =
        candidates.find((p) =>
          p.stations.some(
            (s) =>
              s.roomCode === nextDoc.roomCode &&
              (s.status === "checked_in" ||
                s.status === "waiting" ||
                s.status === "in_progress")
          )
        ) ?? candidates[0];
      if (priority) {
        void selectPatientLocal(priority.id);
      }
    }
  };

  const openChartFormPanel = (formId?: string | null, formTitle?: string) => {
    if (!activePatient) return;
    setChartFormFlushError("");
    setChartFormSession(
      expandChartForm(
        chartFormSession,
        formId?.trim() || chartFormSession.formId || "",
        formTitle?.trim() || chartFormSession.formTitle || "فرم بالینی",
        activePatient.id
      )
    );
    if (section !== "brief") setSection("brief");
    // فضای کاری فرم همان‌جا فوکوس شود (به‌خصوص روی تبلت)
    requestAnimationFrame(() => {
      document.getElementById("clinical-chart-fill-stage")?.scrollIntoView({
        behavior: "smooth",
        block: "start",
      });
    });
  };

  const handleMinimizeChartForm = async () => {
    const flushOk = (await fillPanelRef.current?.flushDraft()) ?? true;
    if (!flushOk) {
      setChartFormFlushError("پیش‌نویس ذخیره نشد؛ مینیمایز انجام نشد تا داده از دست نرود.");
      return;
    }
    setChartFormFlushError("");
    setChartFormDirty(false);
    setChartFormSession((prev) => minimizeChartForm(prev, true));
  };

  const handleCloseChartForm = async () => {
    // در minimized پیش‌نویس قبلاً flush شده؛ پنل unmount است
    if (chartFormSession.mode === "expanded" && chartFormDirty) {
      const flushOk = (await fillPanelRef.current?.flushDraft()) ?? false;
      if (!flushOk) {
        setChartFormFlushError("پیش‌نویس ذخیره نشد؛ پنل بسته نشد.");
        return;
      }
    }
    setChartFormDirty(false);
    setChartFormFlushError("");
    setChartFormSession(closeChartForm(activePatient?.id ?? 0));
  };

  const handleResumeChartForm = () => {
    if (!chartFormSession.formId || !activePatient) return;
    setChartFormSession(
      expandChartForm(
        chartFormSession,
        chartFormSession.formId,
        chartFormSession.formTitle,
        activePatient.id
      )
    );
    setSection("brief");
  };

  return (
    <div
      className={`module-content space-y-5 ${shouldShowChartFormDock(chartFormSession) ? "pb-24" : ""}`}
    >
      {/* Main Specialist Content Area */}
      <section className="min-w-0 space-y-5">
        <div className="module-toolbar">
          <div className={embedded ? "hidden" : "section-tabs"}>
            {([['waiting', 'فهرست بیماران'], ['brief', 'خلاصه پرونده']] as const).map(([id, title]) => <button type="button" key={id} onClick={() => setSection(id)} className={section === id ? 'active' : ''}>{title}</button>)}
          </div>
          <div className="flex flex-wrap items-center gap-2">
            {specialistStaff.length > 0 && (
              <select aria-label="پزشک معالج" value={activeDoctor?.id} onChange={(e) => handleDoctorSwitch(Number(e.target.value))} className="app-select max-w-60">{specialistStaff.map((d) => <option key={d.id} value={d.id}>{d.fullName} · {d.specialtyOrDept}</option>)}</select>
            )}
            {activePatient && (
              <span className="rounded-lg bg-slate-100 px-2.5 py-1.5 text-[11px] font-bold text-slate-700">
                پرونده: {activePatient.fullName}
              </span>
            )}
          </div>
        </div>

        {/* ================= 1. PATIENT DIRECTORY (UC-SPC-01/02) ================= */}
        {section === "waiting" && (
          <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-2xs">
            <h1 className="text-lg font-extrabold text-slate-900">فهرست بیماران</h1>
            <p className="mt-0.5 text-xs text-slate-500">
              همهٔ بیماران ثبت‌شدهٔ کلینیک — فیلتر با نام، کد ملی یا موبایل؛ باز کردن پروندهٔ کامل با اولویت موارد مثبت و توضیحات
            </p>

            <form
              className="mt-4 flex flex-wrap items-center gap-2"
              onSubmit={(e) => {
                e.preventDefault();
                void loadDirectory(directoryQuery);
              }}
            >
              <AppInput
                aria-label="جستجوی بیمار"
                value={directoryQuery}
                onChange={(e) => setDirectoryQuery(e.target.value)}
                placeholder="نام، کد ملی یا موبایل"
                className="app-input min-w-56 flex-1"
              />
              <button
                type="submit"
                disabled={busy || directoryBusy}
                className="inline-flex items-center gap-1.5 rounded-xl bg-sky-600 px-3.5 py-2 text-xs font-bold text-white hover:bg-sky-700 disabled:opacity-50"
              >
                <Search className="h-3.5 w-3.5" />
                {directoryBusy ? "در حال جستجو…" : "جستجو"}
              </button>
              <button
                type="button"
                disabled={busy || directoryBusy}
                onClick={() => {
                  setDirectoryQuery("");
                  void loadDirectory("");
                }}
                className="rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs font-bold text-slate-700 hover:bg-slate-50"
              >
                همه
              </button>
              {/* فیلتر صف اتاق (stations) تا پذیرش V2 خارج از دامنه است */}
            </form>

            {directoryError && (
              <p role="alert" className="mt-3 rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-700">
                {directoryError}
              </p>
            )}

            <div className="mt-4 overflow-x-auto">
              <table className="w-full min-w-[640px] border-collapse text-right text-xs">
                <thead>
                  <tr className="border-b border-slate-200 text-[11px] text-slate-500">
                    <th className="px-2 py-2 font-semibold">نام</th>
                    <th className="px-2 py-2 font-semibold">کد ملی</th>
                    <th className="px-2 py-2 font-semibold">موبایل</th>
                    <th className="px-2 py-2 font-semibold">پیش‌پذیرش</th>
                    <th className="px-2 py-2 font-semibold">بسته</th>
                    <th className="px-2 py-2 font-semibold" />
                  </tr>
                </thead>
                <tbody>
                  {visibleDirectory.length === 0 && !directoryBusy ? (
                    <tr>
                      <td colSpan={6} className="px-2 py-8 text-center text-slate-500">
                        بیماری در فهرست نیست؛ عبارت جستجو را تغییر دهید یا «همه» را بزنید.
                      </td>
                    </tr>
                  ) : (
                    visibleDirectory.map((row) => (
                      <tr key={row.serverId} className="border-b border-slate-100 hover:bg-slate-50/80">
                        <td className="px-2 py-2.5 font-bold text-slate-900">
                          {row.fullName}
                          {row.age > 0 && (
                            <span className="mr-1 font-normal text-slate-500">({toFaDigits(row.age)} ساله)</span>
                          )}
                        </td>
                        <td className="px-2 py-2.5 font-mono text-slate-700" dir="ltr">
                          {toFaDigits(row.nationalId || "—")}
                        </td>
                        <td className="px-2 py-2.5 font-mono text-slate-700" dir="ltr">
                          {toFaDigits(row.phone || "—")}
                        </td>
                        <td className="px-2 py-2.5">
                          <span
                            className={`rounded-md px-2 py-0.5 text-[10px] font-bold ${
                              row.intakeCompleted
                                ? "bg-emerald-100 text-emerald-800"
                                : "bg-amber-100 text-amber-800"
                            }`}
                          >
                            {row.intakeCompleted ? "تکمیل‌شده" : "ناتمام"}
                          </span>
                        </td>
                        <td className="px-2 py-2.5 text-slate-600">{row.pathwayTitle || "—"}</td>
                        <td className="px-2 py-2.5">
                          <button
                            type="button"
                            disabled={busy || chartBusy}
                            onClick={() => void openChart(row)}
                            className="rounded-xl bg-sky-600 px-3 py-1.5 text-[11px] font-bold text-white hover:bg-sky-700 disabled:opacity-50"
                          >
                            باز کردن پرونده
                          </button>
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            </div>
            {(directoryBusy || chartBusy) && (
              <p className="mt-3 text-[11px] text-slate-500">
                {chartBusy ? "در حال بارگذاری پرونده…" : "در حال بارگذاری فهرست…"}
              </p>
            )}
          </div>
        )}

        {/* ================= 2. SMART PATIENT BRIEF ================= */}
        {section === "brief" && !activeEntry && (
          <div className="rounded-2xl border border-slate-200 bg-white p-8 text-center text-sm text-slate-600 shadow-2xs">
            هنوز پرونده‌ای انتخاب نشده است. از «فهرست بیماران» یک نفر را باز کنید.
            <div className="mt-4">
              <button
                type="button"
                onClick={() => setSection("waiting")}
                className="rounded-xl bg-sky-600 px-4 py-2 text-xs font-bold text-white hover:bg-sky-700"
              >
                رفتن به فهرست بیماران
              </button>
            </div>
          </div>
        )}
        {section === "brief" && activeEntry && (
          <div className="space-y-4">
            {/* Patient Header Strip */}
            <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs">
              <div>
                <div className="flex flex-wrap items-center gap-2">
                  <h1 className="text-lg font-extrabold text-slate-900">
                    {chartFormSession.mode === "expanded"
                      ? activeEntry.patient.fullName
                      : `خلاصه پرونده: ${activeEntry.patient.fullName}`}
                  </h1>
                  <span className="rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-bold text-slate-700">
                    {toFaDigits(activeEntry.patient.age)} ساله •{" "}
                    {activeEntry.patient.gender}
                  </span>
                </div>
                <p className="mt-0.5 text-xs text-slate-500">
                  پکیج: {activeEntry.patient.pathwayTitle || "—"} • کد ملی:{" "}
                  {toFaDigits(activeEntry.patient.nationalId)} • موبایل:{" "}
                  {toFaDigits(activeEntry.patient.phone)}
                </p>
              </div>

              <div className="flex flex-wrap items-center gap-2">
                {chartFormSession.mode !== "expanded" && (
                  <button
                    type="button"
                    onClick={() => setSection("waiting")}
                    className="min-h-11 rounded-xl border border-slate-200 bg-white px-3 py-2 text-xs font-bold text-slate-700 hover:bg-slate-50"
                  >
                    بازگشت به فهرست
                  </button>
                )}
                {/* UC-SPC-21 — تکمیل فرم بالینی همان‌جا روی پرونده */}
                {chartFormSession.mode === "expanded" ? (
                  <>
                    <button
                      type="button"
                      className="secondary-button min-h-11 inline-flex items-center gap-1.5 text-xs"
                      onClick={() => void handleMinimizeChartForm()}
                    >
                      <Minimize2 className="h-3.5 w-3.5" />
                      پرونده را ببین
                    </button>
                    <button
                      type="button"
                      className="secondary-button min-h-11 inline-flex items-center gap-1 text-xs"
                      onClick={() => void handleCloseChartForm()}
                    >
                      <X className="h-3.5 w-3.5" />
                      بستن فرم
                    </button>
                  </>
                ) : (
                  <button
                    type="button"
                    disabled={!activeEntry.patient.serverId}
                    onClick={() => openChartFormPanel()}
                    className="min-h-11 rounded-xl bg-teal-700 px-4 py-2 text-xs font-bold text-white hover:bg-teal-800 disabled:opacity-50"
                  >
                    تکمیل فرم بالینی
                  </button>
                )}
              </div>
            </div>

            {chartFormFlushError && (
              <div className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs font-bold text-rose-800">
                {chartFormFlushError}
              </div>
            )}

            {/* فضای کاری تمام‌عرض روی پرونده — خلاصه تا مینیمایز پنهان می‌ماند */}
            {chartFormSession.mode === "expanded" && activeEntry.patient.serverId && (
              <div
                id="clinical-chart-fill-stage"
                className="min-w-0 overflow-hidden rounded-2xl border border-[#c5ddd0] bg-white p-3 shadow-sm md:p-5"
              >
                <ClinicalFormFillPanel
                  key={`chart-fill-${activeEntry.patient.id}-expanded`}
                  ref={fillPanelRef}
                  clinicId={clinicId}
                  patient={activeEntry.patient}
                  layout="chart"
                  actorFullName={
                    actorFullName ||
                    activeDoctor?.fullName ||
                    ""
                  }
                  clinicName={
                    snapshot.platform.clinics.find((c) => c.isCurrentTenant)?.name ??
                    snapshot.platform.clinics[0]?.name ??
                    ""
                  }
                  initialFormId={chartFormSession.formId || null}
                  onDirtyChange={setChartFormDirty}
                  onActiveMetaChange={(meta) => {
                    if (!meta.formId) return;
                    setChartFormSession((prev) =>
                      expandChartForm(prev, meta.formId!, meta.title, activeEntry.patient.id)
                    );
                  }}
                  onRequestMinimize={() => void handleMinimizeChartForm()}
                  onSubmitted={() => {
                    setChartFormDirty(false);
                    setChartFormSession(closeChartForm(activeEntry.patient.id));
                    // تازه‌سازی خلاصهٔ chart پس از ارسال
                    if (activeEntry.patient.serverId) {
                      void onAction({
                        action: "OPEN_SPECIALIST_CHART",
                        serverPatientId: activeEntry.patient.serverId,
                        silent: true,
                      });
                    }
                  }}
                />
              </div>
            )}

            {/* وقتی فرم باز است، intake/گزارش پنهان — با مینیمایز برمی‌گردند */}
            {chartFormSession.mode !== "expanded" && (
              <>
            {activeEntry.patient.serverId ? (
              <SpecialistReportRunner
                clinicId={
                  snapshot.platform.clinics.find((c) => c.isCurrentTenant)?.id ??
                  snapshot.platform.clinics[0]?.id ??
                  ""
                }
                patientServerId={activeEntry.patient.serverId}
                visitId={activeEntry.patient.openClinicalVisitId ?? undefined}
              />
            ) : null}

            {/* PROMINENT RED ALLERGY ALERT BANNER */}
            {activeEntry.patient.allergies.length > 0 ? (
              <div className="rounded-2xl border-2 border-red-500 bg-red-50 p-4 shadow-xs">
                <div className="flex items-center gap-2 text-sm font-extrabold text-red-800">
                  <ShieldAlert className="h-5 w-5 text-red-600" />
                  هشدار قرمز حساسیت حیاتی سلامتجو (نمایش همزمان به کلیه پزشکان امروز)
                </div>
                <div className="mt-2.5 grid gap-2 md:grid-cols-2">
                  {activeEntry.patient.allergies.map((al) => (
                    <div
                      key={al.id}
                      className="rounded-xl border border-red-200 bg-white p-3 text-xs"
                    >
                      <div className="flex items-center justify-between">
                        <span className="font-extrabold text-red-700">
                          {al.substance}
                        </span>
                        <span className="rounded-full bg-red-600 px-2 py-0.5 text-[10px] font-bold text-white">
                          {al.category} • شدت {al.severity}
                        </span>
                      </div>
                      <div className="mt-1 text-slate-700">
                        واکنش بالینی ثبت‌شده: {al.reaction}
                      </div>
                    </div>
                  ))}
                </div>
              </div>
            ) : (
              <div className="rounded-xl border border-emerald-200 bg-emerald-50/70 px-4 py-2.5 text-xs font-bold text-emerald-800">
                ✓ سلامتجو حساسیت دارویی یا غذایی شناخته‌شده‌ای ثبت نکرده است (NKA).
              </div>
            )}

            {/* اولویت بالینی: flags پیش‌فرض؛ سپس پرسشنامه کامل و مدارک */}
            <div className="rounded-2xl border border-teal-200 bg-teal-50/50 p-4">
              <div className="mb-3">
                <h2 className="text-sm font-extrabold text-teal-900">
                  اولویت بالینی — موارد مثبت، توضیحات و هشدارها
                </h2>
              </div>
              <FormResponseSummary
                patient={activeEntry.patient}
                forms={snapshot.forms ?? []}
                enableViewToggle
              />
            </div>

            <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs">
              <h2 className="mb-3 flex items-center gap-2 text-sm font-extrabold text-slate-900">
                <FolderOpen className="h-4 w-4 text-slate-600" />
                مدارک پیش‌پذیرش
              </h2>
              {!(activeEntry.patient.intakeDocuments?.length) ? (
                <p className="text-xs text-slate-500">هنوز مدرکی در پرونده ثبت نشده است.</p>
              ) : (
                <div className="space-y-5">
                  {groupDocumentsByType(activeEntry.patient.intakeDocuments).map(([label, groups]) => {
                    const files = groups.flatMap((g) => g.files ?? []);
                    if (!files.length) return null;
                    return (
                      <div key={label}>
                        <div className="mb-2 text-[11px] font-bold text-slate-700">{label}</div>
                        <IntakeFileThumbGrid
                          files={files}
                          title={label}
                          fallbackDocumentDate={groups[0]?.documentDate}
                          disabled
                        />
                      </div>
                    );
                  })}
                </div>
              )}
            </div>
            {/* 2-Column Unified Brief: Left = Fellow Specialists + Paraclinic | Right = Patient Intake */}
            <div className="grid gap-4 lg:grid-cols-12">
              {/* Fellow Specialists' Notes from Earlier Today + Paraclinic */}
              <div className="space-y-4 lg:col-span-7">
                {/* Earlier Specialist Consultations Today */}
                <div className="rounded-2xl border border-sky-200 bg-white p-4 shadow-2xs">
                  <h2 className="flex items-center gap-2 text-sm font-extrabold text-slate-900">
                    <Stethoscope className="h-4 w-4 text-sky-600" />
                    خلاصه فرم‌های بالینی جلسهٔ باز / یادداشت همکاران
                  </h2>
                  {(activeEntry.patient.clinicalChartSummaries?.length ?? 0) > 0 ? (
                    <div className="mt-3 space-y-2">
                      {activeEntry.patient.clinicalChartSummaries!.map((s) => (
                        <button
                          type="button"
                          key={s.responseId}
                          onClick={() => openChartFormPanel(s.formId, s.formTitle)}
                          className="block w-full rounded-xl border border-sky-100 bg-sky-50/60 p-3 text-right text-xs hover:border-teal-300 hover:bg-teal-50/50"
                        >
                          <div className="flex items-center justify-between gap-2">
                            <span className="font-extrabold text-sky-950">{s.formTitle}</span>
                            <span className="rounded-md bg-white px-2 py-0.5 text-[11px] font-bold text-slate-600">
                              {clinicalResponseStatusFa(s.status)} · {toFaDigits(s.filledCount)} فیلد
                            </span>
                          </div>
                          <p className="mt-1 text-[11px] text-slate-500">
                            کد {s.formCode}
                            {s.submittedAt
                              ? ` · ارسال ${formatFaTime(s.submittedAt)}`
                              : " · پیش‌نویس"}
                            {" · کلیک برای ادامه در پرونده"}
                          </p>
                        </button>
                      ))}
                      <p className="text-[11px] text-slate-500">
                        می‌توانید از همین پرونده ادامه دهید یا از «فرم‌های بالینی و ویزیت» برای peers و اتمام ویزیت استفاده کنید.
                      </p>
                    </div>
                  ) : activeEntry.patient.clinicalNotes.length === 0 ? (
                    <p className="mt-2 text-xs text-slate-500">
                      یادداشت آزاد دیگر در API ذخیره نمی‌شود. با «تکمیل فرم بالینی» روی همین پرونده
                      مستندسازی کنید؛ پاسخ همکاران کامل در hub ویزیت است.
                    </p>
                  ) : (
                    <div className="mt-3 space-y-3">
                      {activeEntry.patient.clinicalNotes.map((note) => (
                        <div
                          key={note.id}
                          className="rounded-xl border border-sky-100 bg-sky-50/60 p-3.5 text-xs"
                        >
                          <div className="flex items-center justify-between">
                            <div>
                              <span className="font-extrabold text-sky-950">
                                {note.doctorName}
                              </span>{" "}
                              <span className="font-semibold text-sky-700">
                                ({note.specialty})
                              </span>
                            </div>
                            <span className="rounded-md bg-white px-2 py-0.5 text-[11px] font-bold text-slate-600">
                              ساعت {formatFaTime(note.createdAt)}
                            </span>
                          </div>
                          <p className="mt-2 leading-relaxed text-slate-700">                            <span className="font-bold">معاینه:</span>{" "}
                            {note.examFindings}
                          </p>
                          <p className="mt-1.5 rounded-lg bg-white p-2.5 font-semibold text-slate-900">
                            <span className="font-extrabold text-sky-700">
                              تشخیص ثبت‌شده:
                            </span>{" "}
                            {note.diagnosis}
                          </p>
                          {note.referralNote && (
                            <p className="mt-2 rounded-lg border border-amber-200 bg-amber-50 p-2 text-amber-950">
                              <span className="font-bold">پیام همکار:</span>{" "}
                              {note.referralNote}
                            </p>
                          )}
                          {note.prescriptions.length > 0 && (
                            <div className="mt-2 flex flex-wrap gap-1.5">
                              {note.prescriptions.map((rx, idx) => (
                                <span
                                  key={idx}
                                  className="rounded-md border border-emerald-200 bg-emerald-50 px-2 py-0.5 text-[11px] font-semibold text-emerald-900"
                                >
                                  دارو: {rx.drug} ({rx.dosage})
                                </span>
                              ))}
                            </div>
                          )}
                        </div>
                      ))}
                    </div>
                  )}
                </div>

                {/* Today's Lab & ECG Results */}
                <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs">
                  <h2 className="flex items-center gap-2 text-sm font-extrabold text-slate-900">
                    <FlaskConical className="h-4 w-4 text-teal-600" />
                    نتایج آزمایشگاه، نوار قلب و تصویربرداری امروز
                  </h2>
                  {activeEntry.patient.paraclinicResults.length === 0 ? (
                    <p className="mt-2 text-xs text-slate-500">
                      هنوز نتیجه پاراکلینیک در پرونده امروز بارگذاری نشده است.
                    </p>
                  ) : (
                    <div className="mt-3 space-y-3">
                      {activeEntry.patient.paraclinicResults.map((res) => (
                        <div
                          key={res.id}
                          className="rounded-xl border border-slate-200 bg-slate-50/60 p-3.5 text-xs"
                        >
                          <div className="flex items-center justify-between">
                            <span className="font-extrabold text-slate-900">
                              {res.title}
                            </span>
                            <span
                              className={`rounded-full px-2.5 py-0.5 text-[10px] font-bold ${
                                res.summaryStatus === "نرمال"
                                  ? "bg-emerald-100 text-emerald-800"
                                  : "bg-amber-100 text-amber-800"
                              }`}
                            >
                              {res.summaryStatus}
                            </span>
                          </div>
                          <p className="mt-1.5 text-slate-700">
                            {res.interpretation}
                          </p>
                          {res.metrics.length > 0 && (
                            <div className="mt-2 grid gap-1.5 sm:grid-cols-2">
                              {res.metrics.map((m, i) => (
                                <div
                                  key={i}
                                  className={`flex items-center justify-between rounded-lg border px-2.5 py-1.5 ${
                                    m.abnormal
                                      ? "border-red-200 bg-red-50 text-red-900"
                                      : "border-slate-200 bg-white text-slate-800"
                                  }`}
                                >
                                  <span>{m.parameter}</span>
                                  <span dir="ltr" className="font-bold">
                                    {m.value} {m.unit}
                                  </span>
                                </div>
                              ))}
                            </div>
                          )}
                          {res.attachmentUrl && (
                            <div className="mt-2.5 overflow-hidden rounded-lg border border-slate-200 bg-white">
                              {/* eslint-disable-next-line @next/next/no-img-element */}
                              <ResultAttachment url={res.attachmentUrl} title={res.title} fileName={res.fileName} />
                            </div>
                          )}
                        </div>
                      ))}
                    </div>
                  )}
                </div>
              </div>

              {/* Patient Self-Reported Intake Column */}
              <div className="space-y-4 lg:col-span-5">
                <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs">
                  <h2 className="flex items-center gap-2 text-sm font-extrabold text-slate-900">
                    <Pill className="h-4 w-4 text-sky-600" />
                    داروهای مصرفی فعلی سلامتجو (ثبت‌شده در سالن انتظار)
                  </h2>
                  {activeEntry.patient.medications.length === 0 ? (
                    <p className="mt-2 text-xs text-slate-500">
                      داروی مستمری توسط سلامتجو ثبت نشده است.
                    </p>
                  ) : (
                    <div className="mt-3 space-y-2.5">
                      {activeEntry.patient.medications.map((m) => (
                        <div
                          key={m.id}
                          className="rounded-xl border border-slate-200 bg-slate-50 p-3 text-xs"
                        >
                          <div className="font-extrabold text-slate-900">
                            {m.name}
                          </div>
                          <div className="mt-0.5 text-slate-600">
                            دوز: {m.dosage} • زمان مصرف: {m.timing}
                          </div>
                          {m.boxImage && (
                            <div className="mt-2 overflow-hidden rounded-lg border border-slate-200 bg-white">
                              {/* eslint-disable-next-line @next/next/no-img-element */}
                              <img
                                src={m.boxImage}
                                alt={m.name}
                                className="h-24 w-full object-contain"
                              />
                            </div>
                          )}
                        </div>
                      ))}
                    </div>
                  )}
                </div>

                <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs">
                  <h2 className="text-sm font-extrabold text-slate-900">
                    سوابق جراحی و بستری قبلی
                  </h2>
                  {surgeryItems.length === 0 ? (
                    <p className="mt-2 text-xs text-slate-500">
                      سابقه جراحی/بستری یا اقدام مرتبط در پرسشنامه ثبت نشده است.
                    </p>
                  ) : (
                    <ul className="mt-2.5 space-y-2 text-xs">
                      {surgeryItems.map((s) => (
                        <li
                          key={s.id}
                          className="rounded-xl bg-slate-50 p-2.5 text-slate-800"
                        >
                          <span className="font-bold">{s.type}</span>
                          {s.approxDate && s.approxDate !== "—" ? ` (${s.approxDate})` : ""}
                          {s.notes ? ` — ${s.notes}` : ""}
                        </li>
                      ))}
                    </ul>
                  )}
                </div>

                <div className="rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs">
                  <h2 className="text-sm font-extrabold text-slate-900">
                    سوابق بیماری ارثی و خانوادگی
                  </h2>
                  {familyHistoryItems.length === 0 ? (
                    <p className="mt-2 text-xs text-slate-500">
                      موردی ثبت نشده است.
                    </p>
                  ) : (
                    <div className="mt-2.5 flex flex-wrap gap-1.5">
                      {familyHistoryItems.map((f) => (
                        <span
                          key={f.id}
                          className="rounded-lg bg-slate-100 px-2.5 py-1 text-xs font-semibold text-slate-800"
                        >
                          {f.condition}
                          {f.relation ? ` (${f.relation})` : ""}
                        </span>
                      ))}
                    </div>
                  )}
                </div>
              </div>
            </div>
              </>
            )}
          </div>
        )}

      </section>

      {/* UC-SPC-21 — داک ثابت پایین تا مینیمایز گم نشود (حتی روی تب فهرست) */}
      {shouldShowChartFormDock(chartFormSession) && (
        <div
          className="fixed inset-x-0 bottom-0 z-40 border-t border-teal-300 bg-teal-900/95 px-4 py-3 text-white shadow-lg backdrop-blur-md"
          role="status"
          aria-live="polite"
        >
          <div className="mx-auto flex max-w-5xl flex-wrap items-center justify-between gap-3">
            <div className="min-w-0">
              <p className="truncate text-sm font-extrabold">
                پیش‌نویس فرم بالینی · {chartFormSession.formTitle || "فرم"}
              </p>
              <p className="text-[11px] text-teal-100">
                ذخیره شد — برای دیدن پرونده جمع شده؛ با «ادامه» دوباره باز کنید.
              </p>
            </div>
            <div className="flex flex-wrap gap-2">
              <button
                type="button"
                className="inline-flex items-center gap-1 rounded-xl bg-white px-3 py-2 text-xs font-bold text-teal-900 hover:bg-teal-50"
                onClick={handleResumeChartForm}
              >
                <Maximize2 className="h-3.5 w-3.5" />
                ادامه تکمیل
              </button>
              <button
                type="button"
                className="inline-flex items-center gap-1 rounded-xl border border-teal-200/60 px-3 py-2 text-xs font-bold text-teal-50 hover:bg-teal-800"
                onClick={() => void handleCloseChartForm()}
              >
                <X className="h-3.5 w-3.5" />
                بستن
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

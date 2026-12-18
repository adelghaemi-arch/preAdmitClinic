/*
 File: frontend/my/src/components/SpecialistProfile.tsx
 Description: فهرست بیماران + پرونده نگاه‌سریع EMR + مراجعات HIS (UC-SPC-22) + فرم بالینی
 Parent Dependencies: FormResponseSummary, ClinicalFormFillPanel, HisReceptionTimeline, specialist-chart-brief
 */
import { ResultAttachment } from "./ResultAttachment";

import { AppInput } from "@/components/AppInput";
import React, { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  ChevronDown,
  FlaskConical,
  FolderOpen,
  Loader2,
  Maximize2,
  Minimize2,
  PhoneCall,
  Pill,
  Search,
  ShieldAlert,
  Stethoscope,
  X,
} from "lucide-react";
import type {
  ClinicalChartSummaryDto,
  ClinicSnapshot,
  PatientFullDto,
  PatientIntakeDocumentGroup,
  VisitStationDto,
} from "@/types/clinic";
import { formatFaPastDayLabel, formatFaTime, toFaDigits } from "@/lib/persian";
import { fetchDayVisitQueue } from "@/lib/api/day-visits";
import { mapDayVisitToStation } from "@/lib/day-visit-map";
import { V2_DAY_BRIDGE_ENABLED } from "@/lib/workspace";
import {
  buildSpecialistRiskBrief,
  riskBriefShouldCollapse,
  scrollChartAnchor,
  type RiskBriefJump,
} from "@/lib/specialist-risk-brief";
import {
  extractFamilyHistoryFromResponse,
  extractSurgeriesFromResponse,
  resolveFormFromResponse,
  submittedResponse,
} from "@/lib/form-engine";
import {
  FormResponseSummary,
  FormSummarySectionList,
  FormSummaryViewToggle,
  type FormResponseSummaryHandle,
} from "./FormResponseSummary";
import { IntakeFileThumbGrid } from "./IntakeFileThumbGrid";
import { HisReceptionTimeline } from "./HisReceptionTimeline";
import {
  mapDirectoryRowToStub,
  type SpecialistDirectoryRow,
} from "@/lib/specialist-patient-map";
import { intakeDocumentLabelFa, isIntakeDocumentType } from "@/lib/intake-documents";
import {
  CHART_BRIEF_TABS,
  chartBriefTabCounts,
  clinicalChartProgressBadge,
  clinicalChartSectionsToBundles,
  clinicalChartSpecialCount,
  filterClinicalChartSectionsForGlance,
  type ChartBriefTabId,
  type ClinicalChartGlanceMode,
} from "@/lib/specialist-chart-brief";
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
import { fetchClinicalChartSummaries, fetchPatientHisReceptions } from "@/lib/api/patients";
import type { ApiHisReceptionDto } from "@/lib/api/contracts";
import {
  attachVisitHisReception,
  fetchPatientHisReceptionResults,
  type ApiHisReceptionResultDto,
} from "@/lib/api/his-catalog";
import { fetchPatientPacsStudies, type ApiPacsStudyDto } from "@/lib/api/pacs";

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

  const clinicId =
    snapshot.platform.clinics.find((c) => c.isCurrentTenant)?.id ??
    snapshot.platform.clinics[0]?.id ??
    "";

  // UC-SPC-24 — صف تک‌اتاق از API روزمراجعه
  const [dayQueueStations, setDayQueueStations] = useState<
    { patient: PatientFullDto; myStation: VisitStationDto }[]
  >([]);
  const [dayQueueBusy, setDayQueueBusy] = useState(false);

  useEffect(() => {
    if (!V2_DAY_BRIDGE_ENABLED || !clinicId || !doctorRoomCode) {
      setDayQueueStations([]);
      return;
    }
    let cancelled = false;
    setDayQueueBusy(true);
    void fetchDayVisitQueue(clinicId, doctorRoomCode)
      .then((rows) => {
        if (cancelled) return;
        const mapped = rows
          .map((r) => {
            const patient =
              snapshot.patients.find((p) => p.serverId === r.patientId) ??
              ({
                id: 0,
                serverId: r.patientId,
                fullName: r.patientFullName || "بیمار",
                firstName: "",
                lastName: "",
                nationalId: "",
                phone: "",
                age: 0,
                gender: "",
                stations: [],
              } as unknown as PatientFullDto);
            const localId = patient.id || 0;
            return { patient, myStation: mapDayVisitToStation(r, localId) };
          })
          .filter((x) => Boolean(x.myStation.serverId));
        setDayQueueStations(mapped);
      })
      .catch(() => {
        if (!cancelled) setDayQueueStations([]);
      })
      .finally(() => {
        if (!cancelled) setDayQueueBusy(false);
      });
    return () => {
      cancelled = true;
    };
  }, [clinicId, doctorRoomCode, snapshot.patients]);

  // Patients whose pathway today includes this specialist's room
  const myPatients = useMemo(() => {
    if (V2_DAY_BRIDGE_ENABLED && dayQueueStations.length > 0) {
      return [...dayQueueStations].sort((a, b) => {
        const weight = (s: VisitStationDto) =>
          s.status === "in_progress"
            ? 0
            : s.status === "waiting" || s.status === "checked_in"
              ? 1
              : s.status === "completed"
                ? 3
                : 2;
        if (weight(a.myStation) !== weight(b.myStation)) return weight(a.myStation) - weight(b.myStation);
        return (a.myStation.queueRank || 0) - (b.myStation.queueRank || 0);
      });
    }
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
  }, [snapshot.patients, doctorRoomCode, dayQueueStations]);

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
  /** هویت فوری از فهرست — تا snapshot والد/hydrate دیر نرسد brief خالی نماند */
  const [briefOverride, setBriefOverride] = useState<PatientFullDto | null>(null);
  /** false تا shell chart برسد — مثل placeholder عکس تا blob لود شود */
  const [chartShellReady, setChartShellReady] = useState(false);
  // UC-SPC-21 — پنل فرم روی پرونده + داک مینیمایز
  const [chartFormSession, setChartFormSession] = useState<ChartFormSessionState>(() =>
    createIdleChartFormSession(initialPatientId ?? 0)
  );
  const [chartFormDirty, setChartFormDirty] = useState(false);
  const [chartFormFlushError, setChartFormFlushError] = useState("");
  // تب ثانویهٔ نگاه سریع — پیش‌فرض فرم‌های جلسه
  const [briefTab, setBriefTab] = useState<ChartBriefTabId>("forms");
  // UC-SPC-15 — باز شدن خلاصهٔ پاسخ پر (مثل پیش‌پذیرش)
  const [expandedChartSummaryId, setExpandedChartSummaryId] = useState<string | null>(null);
  // UC-SPC-25 — خلاصه ریسک جمع‌شونده وقتی بیش از ۵ مورد
  const [riskBriefExpanded, setRiskBriefExpanded] = useState(false);
  const preadmitSummaryRef = useRef<FormResponseSummaryHandle>(null);
  const [clinicalFocus, setClinicalFocus] = useState<{
    responseId: string;
    sectionCode: string;
    itemCode: string;
    nonce: number;
  } | null>(null);

  // پرش ریسک یک‌بارمصرف؛ با خروج از پرونده دوباره اسکرول/هایلایت نشود
  useEffect(() => {
    if (section === "waiting") setClinicalFocus(null);
  }, [section]);

  const clearClinicalFocus = useCallback(() => setClinicalFocus(null), []);
  // UC-SPC-22 — مراجعات HIS فقط‌خواندنی؛ از API جدا از chart DTO
  const [hisReceptions, setHisReceptions] = useState<ApiHisReceptionDto[] | null>(null);
  const [hisReceptionsLoading, setHisReceptionsLoading] = useState(false);
  const [hisReceptionsError, setHisReceptionsError] = useState<string | null>(null);
  const [hisResults, setHisResults] = useState<ApiHisReceptionResultDto[] | null>(null);
  const [attachedReceptionId, setAttachedReceptionId] = useState<string | null>(null);
  const [hisAttachBusy, setHisAttachBusy] = useState(false);
  const [pacsStudies, setPacsStudies] = useState<ApiPacsStudyDto[] | null>(null);
  const fillPanelRef = useRef<ClinicalFormFillPanelHandle>(null);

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
    snapshot.patients.find(
      (p) =>
        Boolean(p.serverId) &&
        (p.serverId === briefOverride?.serverId ||
          directory.some((d) => d.serverId === p.serverId && d.localId === selectedPatientId))
    );

  const queueEntry = myPatients.find((x) => x.patient.id === selectedPatientId);

  // hydrate از snapshot؛ وگرنه stub محلی همان باز کردن؛ بدون fallback تصادفی به صف
  const activePatient: PatientFullDto | undefined =
    hydratedPatient ?? briefOverride ?? queueEntry?.patient;

  // اگر chart بدون formDef merge شده، از پاسخ + کاتالوگ snapshot دوباره استخراج کن
  const familyHistoryItems = useMemo(() => {
    if (!activePatient) return [];
    if (activePatient.familyHistory?.length) return activePatient.familyHistory;
    const response = submittedResponse(activePatient);
    const form = resolveFormFromResponse(snapshot.forms ?? [], response);
    if (!form || !response) return [];
    return extractFamilyHistoryFromResponse(form, response);
  }, [activePatient, snapshot.forms]);

  const handleRiskJump = useCallback((jump: RiskBriefJump | undefined) => {
    if (!jump) return;
    if (jump.type === "dom") {
      scrollChartAnchor(jump.id);
      return;
    }
    if (jump.type === "tab") {
      setBriefTab(jump.tab);
      window.setTimeout(() => scrollChartAnchor(jump.id ?? "chart-brief-tabs"), 60);
      return;
    }
    if (jump.type === "preadmit") {
      preadmitSummaryRef.current?.focusItem(jump.sectionId, jump.itemCode);
      return;
    }
    if (jump.type === "clinical") {
      setBriefTab("forms");
      setExpandedChartSummaryId(jump.responseId);
      setClinicalFocus({
        responseId: jump.responseId,
        sectionCode: jump.sectionCode,
        itemCode: jump.itemCode,
        nonce: Date.now(),
      });
      window.setTimeout(() => scrollChartAnchor("chart-brief-tabs"), 60);
    }
  }, []);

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
      setExpandedChartSummaryId(null);
      setRiskBriefExpanded(false);
      setClinicalFocus(null);
      setHisReceptions(null);
      setHisResults(null);
      setPacsStudies(null);
      setHisReceptionsError(null);
      setSelectedPatientId(nextId);
      onSelectPatient?.(nextId);
      return true;
    },
    [selectedPatientId, chartFormSession, chartFormDirty, onSelectPatient]
  );

  // stub محلی را فقط بعد از shell واقعی بردار (نه با نوشتن stub در snapshot)
  useEffect(() => {
    if (!briefOverride?.serverId || !chartShellReady) return;
    const hit = snapshot.patients.find((p) => p.serverId === briefOverride.serverId);
    if (hit) setBriefOverride(null);
  }, [snapshot.patients, briefOverride?.serverId, chartShellReady]);

  const openChart = async (row: SpecialistDirectoryRow) => {
    setChartBusy(true);
    setChartShellReady(false);
    // هویت فوری محلی — قبل از هر await؛ بدنه با لودینگ مثل عکس تنبل
    const localStub = mapDirectoryRowToStub(row);
    setBriefOverride(localStub);
    setSection("brief");
    setSelectedPatientId(row.localId);
    onSelectPatient?.(row.localId);
    try {
      void onAction({
        action: "OPEN_SPECIALIST_CHART",
        phase: "stub",
        directoryRow: row,
        silent: true,
      });
      const shell = (await onAction({
        action: "OPEN_SPECIALIST_CHART",
        serverPatientId: row.serverId,
        phase: "shell",
      })) as { ok?: boolean; patientId?: number; formId?: string; serverId?: string };
      const nextId = Number(shell?.patientId ?? row.localId);
      if (nextId && nextId !== row.localId) {
        setSelectedPatientId(nextId);
        onSelectPatient?.(nextId);
      }
      setChartShellReady(true);

      const formId = String(shell?.formId ?? "").trim();
      const serverId = String(shell?.serverId ?? row.serverId);
      void Promise.all([
        formId
          ? onAction({
              action: "OPEN_SPECIALIST_CHART",
              serverPatientId: serverId,
              phase: "detail",
              formId,
              flagsOnly: true,
              silent: true,
            }).then(() =>
              onAction({
                action: "OPEN_SPECIALIST_CHART",
                serverPatientId: serverId,
                phase: "detail",
                formId,
                flagsOnly: false,
                silent: true,
              })
            )
          : Promise.resolve(null),
        fetchClinicalChartSummaries(serverId)
          .then((summaries) =>
            onAction({
              action: "OPEN_SPECIALIST_CHART",
              serverPatientId: serverId,
              phase: "clinical",
              clinicalSummaries: summaries,
              silent: true,
            })
          )
          .catch(() => null),
      ]);
    } catch {
      // هویت می‌ماند؛ لودینگ قطع می‌شود — toast از orchestrator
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
    // روی تبلت زیر هدر چسبان نرود؛ نگاه سریع را در دید بیاور
    requestAnimationFrame(() => {
      document.getElementById("specialist-chart-glance")?.scrollIntoView({
        behavior: "smooth",
        block: "start",
      });
    });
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

  const briefCounts = activeEntry ? chartBriefTabCounts(activeEntry.patient) : null;

  // HIS/PACS فقط وقتی تب بیمارستان باز است — نه روی هر ورود به brief
  useEffect(() => {
    const serverId = activeEntry?.patient.serverId?.trim();
    if (!serverId || section !== "brief" || briefTab !== "his") {
      return;
    }
    if (hisReceptions != null) return;
    let cancelled = false;
    setHisReceptionsLoading(true);
    setHisReceptionsError(null);
    void Promise.all([
      fetchPatientHisReceptions(serverId),
      fetchPatientHisReceptionResults(serverId).catch(() => [] as ApiHisReceptionResultDto[]),
      fetchPatientPacsStudies(serverId).catch(() => [] as ApiPacsStudyDto[]),
    ])
      .then(([items, results, pacs]) => {
        if (!cancelled) {
          setHisReceptions(items);
          setHisResults(results);
          setPacsStudies(pacs);
        }
      })
      .catch((err: unknown) => {
        if (!cancelled) {
          setHisReceptions(null);
          setHisReceptionsError(err instanceof Error ? err.message : "بارگذاری مراجعات ناموفق بود.");
        }
      })
      .finally(() => {
        if (!cancelled) setHisReceptionsLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [activeEntry?.patient.serverId, section, briefTab, hisReceptions]);

  // مدارک فقط با تب docs — متادیتا بدون باینری (placeholder بدون storageKey = هنوز لود نشده)
  useEffect(() => {
    const serverId = activeEntry?.patient.serverId?.trim();
    if (!serverId || section !== "brief" || briefTab !== "docs") return;
    const hasRealFiles = (activeEntry.patient.intakeDocuments ?? []).some((g) =>
      (g.files ?? []).some((f) => Boolean(f.storageKey?.trim()))
    );
    if (hasRealFiles) return;
    let cancelled = false;
    void onAction({
      action: "OPEN_SPECIALIST_CHART",
      serverPatientId: serverId,
      phase: "docs",
      silent: true,
    }).catch(() => {
      if (!cancelled) {
        /* toast فقط اگر silent نباشد */
      }
    });
    return () => {
      cancelled = true;
    };
  }, [
    activeEntry?.patient.serverId,
    activeEntry?.patient.intakeDocuments,
    section,
    briefTab,
    onAction,
  ]);

  return (
    <div
      className={`module-content space-y-4 ${
        shouldShowChartFormDock(chartFormSession) ? "pb-32 lg:pb-20" : ""
      }`}
    >
      {/* Main Specialist Content Area */}
      <section className="min-w-0 space-y-4">
        {(() => {
          // embedded: تب‌ها در ناو سایدبار/دکمهٔ «فهرست»؛ اگر دکمهٔ راست هم نباشد نوار خالی نشان نده
          const showTabs = !embedded;
          const showDoctor = specialistStaff.length > 0;
          const showPatientChip = Boolean(activePatient && section !== "brief");
          if (!showTabs && !showDoctor && !showPatientChip) return null;
          return (
            <div className="module-toolbar">
              {showTabs && (
                <div className="section-tabs">
                  {(
                    [
                      ["waiting", "فهرست بیماران"],
                      ["brief", "خلاصه پرونده"],
                    ] as const
                  ).map(([id, title]) => (
                    <button
                      type="button"
                      key={id}
                      onClick={() => setSection(id)}
                      className={section === id ? "active" : ""}
                    >
                      {title}
                    </button>
                  ))}
                </div>
              )}
              <div className="flex flex-wrap items-center gap-2">
                {showDoctor && (
                  <select
                    aria-label="پزشک معالج"
                    value={activeDoctor?.id}
                    onChange={(e) => handleDoctorSwitch(Number(e.target.value))}
                    className="app-select max-w-60"
                  >
                    {specialistStaff.map((d) => (
                      <option key={d.id} value={d.id}>
                        {d.fullName} · {d.specialtyOrDept}
                      </option>
                    ))}
                  </select>
                )}
                {showPatientChip && (
                  <span className="rounded-lg bg-slate-100 px-2.5 py-1.5 text-[11px] font-bold text-slate-700">
                    پرونده: {activePatient!.fullName}
                  </span>
                )}
              </div>
            </div>
          );
        })()}

        {/* ================= 1. PATIENT DIRECTORY (UC-SPC-01/02) ================= */}
        {section === "waiting" && (
          <div className="rounded-2xl border border-slate-200 bg-white p-5 shadow-2xs">
            <h1 className="text-lg font-extrabold text-slate-900">فهرست بیماران</h1>
            <p className="mt-0.5 text-xs text-slate-500">
              همهٔ بیماران ثبت‌شدهٔ کلینیک — فیلتر با نام، کد ملی یا موبایل؛ باز کردن پروندهٔ کامل با اولویت موارد مثبت و توضیحات
            </p>

            {V2_DAY_BRIDGE_ENABLED && (
              <div className="mt-4 rounded-xl border border-sky-200 bg-sky-50/70 p-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <p className="text-xs font-extrabold text-sky-900">
                      صف تک‌اتاق امروز ({doctorRoomCode})
                    </p>
                    <p className="text-[11px] text-sky-800">
                      {dayQueueBusy
                        ? "در حال بارگذاری…"
                        : `${toFaDigits(dayQueueStations.length)} نفر در صف روزمراجعه`}
                    </p>
                  </div>
                </div>
                {dayQueueStations.length > 0 && (
                  <ul className="mt-2 space-y-1.5">
                    {dayQueueStations.slice(0, 8).map(({ patient: qp, myStation }) => (
                      <li
                        key={myStation.serverId ?? myStation.id}
                        className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-sky-100 bg-white px-2.5 py-1.5 text-[11px]"
                      >
                        <span className="font-bold text-slate-800">
                          {qp.fullName || "بیمار"}{" "}
                          <span className="font-normal text-slate-500">({myStation.status})</span>
                        </span>
                        {(myStation.status === "waiting" || myStation.status === "checked_in") &&
                          myStation.serverId && (
                            <button
                              type="button"
                              disabled={busy}
                              onClick={() =>
                                void onAction({
                                  action: "CALL_PATIENT_IN",
                                  stationServerId: myStation.serverId,
                                  patientId: qp.id,
                                })
                              }
                              className="inline-flex items-center gap-1 rounded-lg bg-teal-700 px-2.5 py-1 text-[10px] font-bold text-white hover:bg-teal-800 disabled:opacity-50"
                            >
                              <PhoneCall className="h-3 w-3" />
                              فراخوان
                            </button>
                          )}
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            )}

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
          <div className="rounded-xl border border-slate-200 bg-white px-4 py-6 text-center text-sm text-slate-600 shadow-2xs">
            {chartBusy ? (
              <p>در حال بارگذاری پرونده…</p>
            ) : (
              <>
                هنوز پرونده‌ای انتخاب نشده است. از «فهرست بیماران» یک نفر را باز کنید.
                <div className="mt-3">
                  <button
                    type="button"
                    onClick={() => setSection("waiting")}
                    className="rounded-xl bg-sky-600 px-3.5 py-1.5 text-xs font-bold text-white hover:bg-sky-700"
                  >
                    رفتن به فهرست بیماران
                  </button>
                </div>
              </>
            )}
          </div>
        )}
        {section === "brief" && activeEntry && (
          <div className="space-y-3">
            {/* هدر هویت فوری — حتی هنگام لود shell */}
            <div
              id="specialist-chart-glance"
              className="flex scroll-mt-[5.5rem] flex-wrap items-center justify-between gap-2 rounded-xl border border-slate-200 bg-white px-3 py-2.5 shadow-2xs"
            >
              <div className="min-w-0">
                <div className="flex flex-wrap items-center gap-2">
                  <h1 className="text-base font-extrabold text-slate-900">
                    {activeEntry.patient.fullName}
                  </h1>
                  <span className="rounded-full bg-slate-100 px-2 py-0.5 text-[11px] font-bold text-slate-700">
                    {toFaDigits(activeEntry.patient.age)} ساله • {activeEntry.patient.gender}
                  </span>
                  {(chartBusy || !chartShellReady) && (
                    <span className="inline-flex items-center gap-1 rounded-full bg-sky-50 px-2 py-0.5 text-[10px] font-bold text-sky-800">
                      <Loader2 className="h-3 w-3 animate-spin" aria-hidden />
                      در حال بارگذاری
                    </span>
                  )}
                </div>
                <p className="mt-0.5 text-[11px] text-slate-500">
                  {activeEntry.patient.pathwayTitle || "—"} · کد ملی{" "}
                  {toFaDigits(activeEntry.patient.nationalId)} ·{" "}
                  {toFaDigits(activeEntry.patient.phone)}
                </p>
              </div>
              <div className="flex flex-wrap items-center gap-2">
                <button
                  type="button"
                  onClick={() => setSection("waiting")}
                  className="secondary-button text-xs"
                >
                  فهرست
                </button>
              </div>
            </div>

            {/* مثل لود تنبل عکس: اسکلت تا shell آماده شود */}
            {!chartShellReady ? (
              <div
                role="status"
                aria-live="polite"
                aria-busy="true"
                className="flex flex-col items-center justify-center gap-3 rounded-xl border border-dashed border-sky-200 bg-gradient-to-b from-sky-50/80 to-white px-4 py-14 text-center shadow-2xs"
              >
                <span className="flex h-12 w-12 items-center justify-center rounded-2xl bg-sky-100 text-sky-700 shadow-sm">
                  <Loader2 className="h-6 w-6 animate-spin" aria-hidden />
                </span>
                <div className="space-y-1">
                  <p className="text-sm font-bold text-slate-800">
                    در حال بارگذاری پرونده…
                  </p>
                  <p className="text-[11px] text-slate-500">
                    خلاصه ریسک، پیش‌پذیرش و فرم‌های بالینی در حال آماده‌سازی است.
                  </p>
                </div>
                <div className="mt-2 flex w-full max-w-sm flex-col gap-2" aria-hidden>
                  <div className="h-3 animate-pulse rounded-md bg-slate-100" />
                  <div className="h-3 w-4/5 animate-pulse rounded-md bg-slate-100" />
                  <div className="h-20 animate-pulse rounded-lg bg-slate-50" />
                </div>
              </div>
            ) : (
              <>
            {/* UC-SPC-25 — خلاصه ریسک کل پرونده + فرم‌ها؛ جمع‌شونده اگر >۵ */}
            {(() => {
              const risk = buildSpecialistRiskBrief(
                activeEntry.patient,
                snapshot.forms ?? []
              );
              const collapsible = riskBriefShouldCollapse(risk.length);
              const showChips = !collapsible || riskBriefExpanded;
              return (
                <div className="overflow-hidden rounded-lg border border-amber-200 bg-amber-50/80 text-[11px]">
                  {collapsible ? (
                    <button
                      type="button"
                      onClick={() => setRiskBriefExpanded((v) => !v)}
                      className="flex w-full items-center justify-between gap-2 px-2.5 py-2 text-right hover:bg-amber-100/60"
                    >
                      <span className="inline-flex min-w-0 flex-col items-start gap-0.5">
                        <span className="inline-flex items-center gap-1.5 font-extrabold text-amber-950">
                          <ShieldAlert className="h-3.5 w-3.5 shrink-0 text-amber-700" />
                          خلاصه ریسک پرونده
                        </span>
                        <span className="text-[10px] font-medium text-amber-800">
                          تجمیع پرونده و فرم‌ها — نه تشخیص
                        </span>
                      </span>
                      <span className="inline-flex shrink-0 items-center gap-1">
                        <span className="rounded-md bg-white px-1.5 py-0.5 text-[10px] font-bold text-slate-600">
                          {toFaDigits(risk.length)} مورد
                        </span>
                        <ChevronDown
                          className={`h-3.5 w-3.5 text-slate-400 transition ${
                            riskBriefExpanded ? "rotate-180" : ""
                          }`}
                        />
                      </span>
                    </button>
                  ) : (
                    <div className="px-2.5 pt-2">
                      <p className="inline-flex items-center gap-1.5 text-[11px] font-extrabold text-amber-950">
                        <ShieldAlert className="h-3.5 w-3.5 shrink-0 text-amber-700" />
                        خلاصه ریسک پرونده
                      </p>
                      <p className="text-[10px] text-amber-800">تجمیع پرونده و فرم‌ها — نه تشخیص</p>
                    </div>
                  )}
                  {showChips ? (
                    <ul
                      className={`flex flex-wrap gap-1.5 px-2.5 pb-2.5 ${
                        collapsible ? "border-t border-amber-100 pt-2" : "mt-1.5"
                      }`}
                    >
                      {risk.map((r) => (
                        <li key={r.id}>
                          <button
                            type="button"
                            onClick={() => handleRiskJump(r.jump)}
                            disabled={!r.jump}
                            className={`rounded-md px-2 py-0.5 text-[10px] font-bold transition ${
                              r.jump
                                ? "cursor-pointer hover:brightness-95 active:scale-[0.98]"
                                : "cursor-default"
                            } ${
                              r.severity === "high"
                                ? "bg-rose-100 text-rose-800"
                                : r.severity === "medium"
                                  ? "bg-amber-100 text-amber-900"
                                  : "bg-slate-100 text-slate-700"
                            }`}
                          >
                            {r.labelFa}
                          </button>
                        </li>
                      ))}
                    </ul>
                  ) : null}
                </div>
              );
            })()}
            {/* اکشن‌های پرونده — بعد از آماده شدن shell */}
            <div className="flex flex-wrap items-center justify-end gap-2">
              {chartFormSession.mode === "expanded" ? (
                <>
                  <button
                    type="button"
                    className="secondary-button inline-flex items-center gap-1.5 text-xs"
                    onClick={() => void handleMinimizeChartForm()}
                  >
                    <Minimize2 className="h-3.5 w-3.5" />
                    پرونده را ببین
                  </button>
                  <button
                    type="button"
                    className="secondary-button inline-flex items-center gap-1 text-xs"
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
                  className="rounded-xl bg-teal-700 px-3.5 py-1.5 text-xs font-bold text-white hover:bg-teal-800 disabled:opacity-50"
                >
                  تکمیل فرم بالینی
                </button>
              )}
            </div>

            {chartFormFlushError && (
              <div className="rounded-xl border border-rose-200 bg-rose-50 px-3 py-2 text-xs font-bold text-rose-800">
                {chartFormFlushError}
              </div>
            )}

            {chartFormSession.mode === "expanded" && activeEntry.patient.serverId && (
              <div
                id="clinical-chart-fill-stage"
                className="min-w-0 overflow-hidden rounded-xl border border-[#c5ddd0] bg-white p-3 shadow-sm md:p-4"
              >
                <ClinicalFormFillPanel
                  key={`chart-fill-${activeEntry.patient.id}-expanded`}
                  ref={fillPanelRef}
                  clinicId={clinicId}
                  patient={activeEntry.patient}
                  layout="chart"
                  actorFullName={actorFullName || activeDoctor?.fullName || ""}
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
                    if (activeEntry.patient.serverId) {
                      const sid = activeEntry.patient.serverId;
                      void onAction({
                        action: "OPEN_SPECIALIST_CHART",
                        serverPatientId: sid,
                        phase: "shell",
                        silent: true,
                      }).then(() =>
                        fetchClinicalChartSummaries(sid).then((summaries) =>
                          onAction({
                            action: "OPEN_SPECIALIST_CHART",
                            serverPatientId: sid,
                            phase: "clinical",
                            clinicalSummaries: summaries,
                            silent: true,
                          })
                        )
                      );
                    }
                  }}
                />
              </div>
            )}

            {/* نگاه سریع EMR — تا مینیمایز فرم پنهان */}
            {chartFormSession.mode !== "expanded" && (
              <>
                {/* حساسیت فشرده یا چیپ NKA */}
                {activeEntry.patient.allergies.length > 0 ? (
                  <div
                    id="chart-allergies"
                    className="rounded-xl border-2 border-red-400 bg-red-50 px-3 py-2"
                  >
                    <div className="flex items-center gap-1.5 text-[11px] font-extrabold text-red-800">
                      <ShieldAlert className="h-4 w-4 text-red-600" />
                      حساسیت ثبت‌شده
                    </div>
                    <div className="mt-1.5 grid gap-1.5 sm:grid-cols-2">
                      {activeEntry.patient.allergies.map((al) => (
                        <div
                          key={al.id}
                          className="rounded-lg border border-red-200 bg-white px-2.5 py-1.5 text-[11px]"
                        >
                          <span className="font-bold text-red-700">{al.substance}</span>{" "}
                          <span className="text-slate-500">
                            ({al.category} — شدت {al.severity})
                          </span>
                          {al.reaction ? (
                            <div className="mt-0.5 text-slate-700">واکنش: {al.reaction}</div>
                          ) : null}
                        </div>
                      ))}
                    </div>
                  </div>
                ) : (
                  <span
                    id="chart-allergies"
                    className="inline-flex rounded-lg border border-emerald-200 bg-emerald-50 px-2.5 py-1 text-[11px] font-bold text-emerald-800"
                  >
                    NKA — حساسیت شناخته‌شده ثبت نشده
                  </span>
                )}

                {/* دارو / جراحی / خانوادگی — یک ردیف سه‌ستونه */}
                <div className="grid gap-2 md:grid-cols-3">
                  <div
                    id="chart-medications"
                    className="rounded-xl border border-slate-200 bg-white p-3 shadow-2xs"
                  >
                    <h2 className="flex items-center gap-1.5 text-[11px] font-extrabold text-slate-800">
                      <Pill className="h-3.5 w-3.5 text-sky-600" />
                      داروهای مصرفی
                    </h2>
                    {activeEntry.patient.medications.length === 0 ? (
                      <p className="mt-1.5 text-[11px] text-slate-500">موردی ثبت نشده</p>
                    ) : (
                      <ul className="mt-1.5 space-y-1 text-[11px] text-slate-700">
                        {activeEntry.patient.medications.map((m) => (
                          <li key={m.id}>
                            <span className="font-semibold">{m.name}</span>
                            {m.dosage || m.timing
                              ? ` — ${[m.dosage, m.timing].filter(Boolean).join(" · ")}`
                              : ""}
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>
                  <div
                    id="chart-surgeries"
                    className="rounded-xl border border-slate-200 bg-white p-3 shadow-2xs"
                  >
                    <h2 className="text-[11px] font-extrabold text-slate-800">
                      سوابق جراحی و بستری
                    </h2>
                    {surgeryItems.length === 0 ? (
                      <p className="mt-1.5 text-[11px] text-slate-500">موردی ثبت نشده</p>
                    ) : (
                      <ul className="mt-1.5 space-y-1 text-[11px] text-slate-700">
                        {surgeryItems.map((s) => (
                          <li key={s.id}>
                            <span className="font-semibold">{s.type}</span>
                            {s.approxDate && s.approxDate !== "—" ? ` (${s.approxDate})` : ""}
                            {s.notes ? ` — ${s.notes}` : ""}
                          </li>
                        ))}
                      </ul>
                    )}
                  </div>
                  <div
                    id="chart-family"
                    className="rounded-xl border border-slate-200 bg-white p-3 shadow-2xs"
                  >
                    <h2 className="text-[11px] font-extrabold text-slate-800">
                      سوابق خانوادگی
                    </h2>
                    {familyHistoryItems.length === 0 ? (
                      <p className="mt-1.5 text-[11px] text-slate-500">موردی ثبت نشده</p>
                    ) : (
                      <div className="mt-1.5 flex flex-wrap gap-1">
                        {familyHistoryItems.map((f) => (
                          <span
                            key={f.id}
                            className="rounded-md bg-slate-100 px-2 py-0.5 text-[11px] font-semibold text-slate-800"
                          >
                            {f.condition}
                            {f.relation ? ` (${f.relation})` : ""}
                          </span>
                        ))}
                      </div>
                    )}
                  </div>
                </div>

                {/* پیش‌پذیرش — ردیف جمع‌شونده با آمار؛ جزئیات با باز کردن */}
                <FormResponseSummary
                  ref={preadmitSummaryRef}
                  patient={activeEntry.patient}
                  forms={snapshot.forms ?? []}
                  enableViewToggle
                  chrome="embedded"
                />

                {/* تب‌های ثانویه */}
                <div
                  id="chart-brief-tabs"
                  className="rounded-xl border border-slate-200 bg-white shadow-2xs"
                >
                  <div className="flex flex-wrap gap-1 border-b border-slate-100 p-1.5">
                    {CHART_BRIEF_TABS.map((tab) => {
                      const count =
                        tab.id === "report"
                          ? null
                          : tab.id === "his"
                            ? hisReceptions?.length ?? null
                            : briefCounts
                              ? briefCounts[tab.id]
                              : 0;
                      const active = briefTab === tab.id;
                      return (
                        <button
                          key={tab.id}
                          type="button"
                          onClick={() => setBriefTab(tab.id)}
                          className={`inline-flex items-center gap-1 rounded-lg px-2.5 py-1.5 text-[11px] font-bold transition ${
                            active
                              ? "bg-teal-700 text-white"
                              : "text-slate-600 hover:bg-slate-50"
                          }`}
                        >
                          {tab.label}
                          {count != null && count > 0 ? (
                            <span
                              className={`rounded-md px-1.5 py-0.5 text-[10px] ${
                                active ? "bg-white/20 text-white" : "bg-slate-100 text-slate-600"
                              }`}
                            >
                              {toFaDigits(count)}
                            </span>
                          ) : null}
                        </button>
                      );
                    })}
                  </div>

                  <div className="p-3">
                    {briefTab === "forms" && (
                      <div>
                        {(activeEntry.patient.clinicalChartSummaries?.length ?? 0) > 0 ? (
                          <div className="space-y-1.5">
                            {activeEntry.patient.clinicalChartSummaries!.map((s) => (
                              <ClinicalChartSummaryCard
                                key={s.responseId}
                                summary={s}
                                patient={activeEntry.patient}
                                expanded={expandedChartSummaryId === s.responseId}
                                onToggleExpand={() =>
                                  setExpandedChartSummaryId((prev) =>
                                    prev === s.responseId ? null : s.responseId
                                  )
                                }
                                onContinueFill={() => openChartFormPanel(s.formId, s.formTitle)}
                                focusRequest={
                                  clinicalFocus?.responseId === s.responseId
                                    ? clinicalFocus
                                    : null
                                }
                                onFocusConsumed={clearClinicalFocus}
                              />
                            ))}
                          </div>
                        ) : activeEntry.patient.clinicalNotes.length > 0 ? (
                          <div className="space-y-2">
                            {activeEntry.patient.clinicalNotes.map((note) => (
                              <div
                                key={note.id}
                                className="rounded-lg border border-sky-100 bg-sky-50/60 px-2.5 py-2 text-[11px]"
                              >
                                <div className="flex items-center justify-between gap-2">
                                  <span className="font-extrabold text-sky-950">
                                    {note.doctorName}{" "}
                                    <span className="font-semibold text-sky-700">
                                      ({note.specialty})
                                    </span>
                                  </span>
                                  <span className="text-[10px] text-slate-500">
                                    {formatFaTime(note.createdAt)}
                                  </span>
                                </div>
                                <p className="mt-1 text-slate-700">
                                  <span className="font-bold">معاینه:</span> {note.examFindings}
                                </p>
                                <p className="mt-0.5 font-semibold text-slate-900">
                                  <span className="text-sky-700">تشخیص:</span> {note.diagnosis}
                                </p>
                              </div>
                            ))}
                          </div>
                        ) : (
                          <p className="text-[11px] text-slate-500">
                            هنوز فرم بالینی برای این جلسه ثبت نشده است.
                          </p>
                        )}
                      </div>
                    )}

                    {briefTab === "para" && (
                      <div>
                        {activeEntry.patient.paraclinicResults.length === 0 ? (
                          <p className="text-[11px] text-slate-500">نتیجه پاراکلینیک ثبت نشده است.</p>
                        ) : (
                          <div className="space-y-2">
                            {activeEntry.patient.paraclinicResults.map((res) => (
                              <div
                                key={res.id}
                                className="rounded-lg border border-slate-200 bg-slate-50/60 px-2.5 py-2 text-[11px]"
                              >
                                <div className="flex items-center justify-between gap-2">
                                  <span className="inline-flex items-center gap-1 font-extrabold text-slate-900">
                                    <FlaskConical className="h-3.5 w-3.5 text-teal-600" />
                                    {res.title}
                                  </span>
                                  <span
                                    className={`rounded-full px-2 py-0.5 text-[10px] font-bold ${
                                      res.summaryStatus === "نرمال"
                                        ? "bg-emerald-100 text-emerald-800"
                                        : "bg-amber-100 text-amber-800"
                                    }`}
                                  >
                                    {res.summaryStatus}
                                  </span>
                                </div>
                                {res.interpretation ? (
                                  <p className="mt-1 text-slate-700">{res.interpretation}</p>
                                ) : null}
                                {res.metrics.length > 0 && (
                                  <div className="mt-1.5 grid gap-1 sm:grid-cols-2">
                                    {res.metrics.map((m, i) => (
                                      <div
                                        key={i}
                                        className={`flex items-center justify-between rounded-md border px-2 py-1 ${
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
                                  <div className="mt-2 overflow-hidden rounded-lg border border-slate-200 bg-white">
                                    <ResultAttachment
                                      url={res.attachmentUrl}
                                      title={res.title}
                                      fileName={res.fileName}
                                    />
                                  </div>
                                )}
                              </div>
                            ))}
                          </div>
                        )}
                      </div>
                    )}

                    {briefTab === "docs" && (
                      <div>
                        {!(activeEntry.patient.intakeDocuments?.length) ||
                        briefCounts?.docs === 0 ? (
                          <p className="text-[11px] text-slate-500">مدرکی ثبت نشده است.</p>
                        ) : (
                          <div className="space-y-3">
                            {groupDocumentsByType(activeEntry.patient.intakeDocuments).map(
                              ([label, groups]) => {
                                const files = groups.flatMap((g) => g.files ?? []);
                                if (!files.length) return null;
                                return (
                                  <div key={label}>
                                    <div className="mb-1.5 inline-flex items-center gap-1 text-[11px] font-bold text-slate-700">
                                      <FolderOpen className="h-3.5 w-3.5" />
                                      {label}
                                    </div>
                                    <IntakeFileThumbGrid
                                      files={files}
                                      title={label}
                                      fallbackDocumentDate={groups[0]?.documentDate}
                                      disabled
                                    />
                                  </div>
                                );
                              }
                            )}
                          </div>
                        )}
                      </div>
                    )}

                    {briefTab === "his" && (
                      <div className="space-y-3">
                        <p className="text-[10px] leading-relaxed text-slate-500">
                          مراجعات همگام‌شده از بیمارستان. همگام از هاب ادمین است؛ اتصال به جلسه اختیاری است (UC-SPC-23).
                        </p>
                        <HisReceptionTimeline
                          items={hisReceptions}
                          loading={hisReceptionsLoading}
                          error={hisReceptionsError}
                          attachedReceptionId={attachedReceptionId}
                          attachBusy={hisAttachBusy}
                          onAttach={
                            activeEntry.patient.openClinicalVisitId
                              ? (row) => {
                                  const visitId = activeEntry.patient.openClinicalVisitId!;
                                  setHisAttachBusy(true);
                                  void attachVisitHisReception(
                                    visitId,
                                    row.externalReceptionId,
                                    row.hisInsuranceExternalId
                                  )
                                    .then(() => setAttachedReceptionId(row.externalReceptionId))
                                    .catch((err: unknown) => {
                                      setHisReceptionsError(
                                        err instanceof Error ? err.message : "اتصال مراجعه ناموفق بود."
                                      );
                                    })
                                    .finally(() => setHisAttachBusy(false));
                                }
                              : undefined
                          }
                          onDetach={
                            activeEntry.patient.openClinicalVisitId
                              ? () => {
                                  const visitId = activeEntry.patient.openClinicalVisitId!;
                                  setHisAttachBusy(true);
                                  void attachVisitHisReception(visitId, null)
                                    .then(() => setAttachedReceptionId(null))
                                    .catch((err: unknown) => {
                                      setHisReceptionsError(
                                        err instanceof Error ? err.message : "قطع اتصال ناموفق بود."
                                      );
                                    })
                                    .finally(() => setHisAttachBusy(false));
                                }
                              : undefined
                          }
                        />
                        {!activeEntry.patient.openClinicalVisitId ? (
                          <p className="text-[10px] text-slate-400">
                            برای اتصال مراجعه، ابتدا جلسهٔ ویزیت را باز کنید.
                          </p>
                        ) : null}
                        <div className="space-y-1">
                          <p className="text-[11px] font-bold text-slate-800">نتایج بیمارستان</p>
                          <p className="text-[10px] text-slate-500">
                            تا ویوی انجام‌شده تحویل نشود فقط seed/خالی نمایش داده می‌شود.
                          </p>
                          {(hisResults?.length ?? 0) === 0 ? (
                            <p className="text-[11px] text-slate-500">نتیجه‌ای ثبت نشده است.</p>
                          ) : (
                            <ul className="space-y-1 text-[11px] text-slate-700">
                              {hisResults!.map((r) => (
                                <li
                                  key={r.id}
                                  className="rounded-lg border border-slate-200 bg-slate-50/80 px-2.5 py-1.5"
                                >
                                  <span className="font-semibold">{r.title}</span>
                                  <span className="text-slate-500">
                                    {" "}
                                    · Reception {toFaDigits(r.externalReceptionId)}
                                  </span>
                                  {r.statusRaw ? (
                                    <span className="text-slate-500"> · {r.statusRaw}</span>
                                  ) : null}
                                  {r.valueRaw ? (
                                    <div className="mt-0.5 text-slate-600" dir="ltr">
                                      {r.valueRaw}
                                    </div>
                                  ) : null}
                                </li>
                              ))}
                            </ul>
                          )}
                        </div>
                        <div className="space-y-1">
                          <p className="text-[11px] font-bold text-slate-800">مطالعات تصویر (PACS)</p>
                          <p className="text-[10px] text-slate-500">
                            اسکلت فقط‌خواندنی — بدون ادعای فید زنده تا تحویل ویو.
                          </p>
                          {(pacsStudies?.length ?? 0) === 0 ? (
                            <p className="text-[11px] text-slate-500">مطالعه‌ای ثبت نشده است.</p>
                          ) : (
                            <ul className="space-y-1 text-[11px] text-slate-700">
                              {pacsStudies!.map((s) => (
                                <li
                                  key={s.id}
                                  className="rounded-lg border border-slate-200 bg-slate-50/80 px-2.5 py-1.5"
                                >
                                  <span className="font-semibold">{s.titleFa}</span>
                                  <span className="text-slate-500"> · {s.modality}</span>
                                </li>
                              ))}
                            </ul>
                          )}
                        </div>
                      </div>
                    )}

                    {briefTab === "report" &&
                      (activeEntry.patient.serverId ? (
                        <SpecialistReportRunner
                          clinicId={
                            snapshot.platform.clinics.find((c) => c.isCurrentTenant)?.id ??
                            snapshot.platform.clinics[0]?.id ??
                            ""
                          }
                          patientServerId={activeEntry.patient.serverId}
                          visitId={activeEntry.patient.openClinicalVisitId ?? undefined}
                        />
                      ) : (
                        <p className="text-[11px] text-slate-500">
                          برای گزارش، پرونده باید شناسه سرور داشته باشد.
                        </p>
                      ))}
                  </div>
                </div>
              </>
            )}
              </>
            )}
          </div>
        )}

      </section>

      {/* UC-SPC-21 — داک درست بالای ناوبری پایین (~pb-16)؛ دسکتاپ bottom-0 */}
      {shouldShowChartFormDock(chartFormSession) && (
        <div
          className="fixed inset-x-0 bottom-16 z-[45] border-t border-teal-300 bg-teal-900/95 px-4 py-3 text-white shadow-lg backdrop-blur-md lg:bottom-0"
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

/** UC-SPC-15 — کارت فرم جلسه؛ بدنه = همان FormSummarySectionList پیش‌پذیرش */
function ClinicalChartSummaryCard({
  summary,
  patient,
  expanded,
  onToggleExpand,
  onContinueFill,
  focusRequest,
  onFocusConsumed,
}: {
  summary: ClinicalChartSummaryDto;
  patient: PatientFullDto;
  expanded: boolean;
  onToggleExpand: () => void;
  onContinueFill: () => void;
  focusRequest?: {
    sectionCode: string;
    itemCode: string;
    nonce: number;
  } | null;
  onFocusConsumed?: () => void;
}) {
  const [glanceMode, setGlanceMode] = useState<ClinicalChartGlanceMode>("flags");
  const [openSectionId, setOpenSectionId] = useState<string | null>(null);
  const [highlightItemCode, setHighlightItemCode] = useState<string | null>(null);
  const bundles = useMemo(
    () =>
      clinicalChartSectionsToBundles(
        filterClinicalChartSectionsForGlance(summary.filledSections, glanceMode),
      ),
    [summary.filledSections, glanceMode],
  );
  const statusFa = clinicalResponseStatusFa(summary.status);
  const specialCount = useMemo(() => clinicalChartSpecialCount(summary), [summary]);

  useEffect(() => {
    setOpenSectionId(null);
    setHighlightItemCode(null);
  }, [summary.formId]);

  useEffect(() => {
    if (!expanded) return;
    setOpenSectionId((prev) => {
      if (prev && bundles.some((b) => b.section.id === prev)) return prev;
      const firstFlagged = bundles.find((b) => b.flagCount > 0) ?? bundles[0];
      return firstFlagged?.section.id ?? null;
    });
  }, [summary.formId, glanceMode, bundles, expanded]);

  const onFocusConsumedRef = useRef(onFocusConsumed);
  onFocusConsumedRef.current = onFocusConsumed;

  useEffect(() => {
    if (!expanded || !focusRequest) return;
    setGlanceMode("flags");
    setOpenSectionId(focusRequest.sectionCode);
    setHighlightItemCode(focusRequest.itemCode);
    const scrollTimer = window.setTimeout(() => {
      scrollChartAnchor(`form-answer-${focusRequest.itemCode}`);
      // یک‌بار مصرف شد تا remount/برگشت از فهرست دوباره پرش نکند
      onFocusConsumedRef.current?.();
    }, 100);
    const clearHighlightTimer = window.setTimeout(() => setHighlightItemCode(null), 1700);
    return () => {
      window.clearTimeout(scrollTimer);
      window.clearTimeout(clearHighlightTimer);
    };
  }, [expanded, focusRequest?.nonce, focusRequest?.sectionCode, focusRequest?.itemCode]);

  return (
    <div
      id={`chart-clinical-${summary.responseId}`}
      className="overflow-hidden rounded-lg border border-sky-100 bg-sky-50/60 text-[11px]"
    >
      <button
        type="button"
        onClick={onToggleExpand}
        className="flex w-full items-center justify-between gap-2 px-2.5 py-2 text-right hover:bg-teal-50/50"
      >
        <span className="inline-flex min-w-0 items-center gap-1.5 font-extrabold text-sky-950">
          <Stethoscope className="h-3.5 w-3.5 shrink-0 text-sky-600" />
          <span className="truncate">{summary.formTitle}</span>
          <span className="shrink-0 text-[10px] font-semibold text-slate-500">
            {formatFaPastDayLabel(summary.submittedAt)}
          </span>
        </span>
        <span className="inline-flex shrink-0 items-center gap-1">
          <span className="rounded-md bg-white px-1.5 py-0.5 text-[10px] font-bold text-slate-600">
            {clinicalChartProgressBadge(summary, statusFa, { specialCount })}
          </span>
          <ChevronDown
            className={`h-3.5 w-3.5 text-slate-400 transition ${expanded ? "rotate-180" : ""}`}
          />
        </span>
      </button>
      {expanded && (
        <div className="space-y-3 border-t border-sky-100 bg-white/80 px-2.5 py-2">
          <FormSummaryViewToggle
            mode={glanceMode}
            onChange={setGlanceMode}
            fullLabel="پرسشنامه کامل"
          />
          <FormSummarySectionList
            bundles={bundles}
            expandAll={false}
            openSectionId={openSectionId}
            onOpenSection={setOpenSectionId}
            patient={patient}
            highlightItemCode={highlightItemCode}
          />
          <div className="pt-1">
            <button
              type="button"
              className="secondary-button text-[10px]"
              onClick={onContinueFill}
            >
              ادامه تکمیل همین فرم
            </button>
          </div>
        </div>
      )}
    </div>
  );
}

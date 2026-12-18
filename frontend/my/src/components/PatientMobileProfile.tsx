/*
 File: frontend/my/src/components/PatientMobileProfile.tsx
 Description: پروفایل موبایل سلامتجو؛ بنر تاریخ مراجعه قابل بستن
 Parent Dependencies: ResultAttachment, IntakeFileThumbGrid, PreAdmitFormRenderer
 */
import { ResultAttachment } from "./ResultAttachment";
import { IntakeFileThumbGrid } from "./IntakeFileThumbGrid";

import { AppInput, AppTextarea } from "@/components/AppInput";
import React, { useEffect, useMemo, useState } from "react";
import {
  Bell,
  Check,
  CheckCircle2,
  ClipboardList,
  Clock,
  Compass,
  Download,
  FileCheck2,
  FileText,
  FileUp,
  FlaskConical,
  HeartPulse,
  MapPin,
  Navigation,
  QrCode,
  ShieldAlert,
  Stethoscope,
  UserCheck,
} from "lucide-react";
import type {
  ClinicSnapshot,
  PatientFullDto,
  RoomDto,
} from "@/types/clinic";
import { activeClinicRooms } from "@/lib/api/clinic-stations";
import {
  formatFaDate,
  formatFaTime,
  toFaDigits,
} from "@/lib/persian";
import {
  buildHealthRoadmap,
  findActiveContractMembership,
  preAdmitPartialPct,
  roadmapProgress,
} from "@/lib/health-roadmap";
import { roomStaffDisplay } from "@/lib/workspace";
import { QrCodeVisual } from "./QrCodeVisual";
import { PrintableEmrReport } from "./PrintableEmrReport";
import { PreAdmitFormRenderer } from "./PreAdmitFormRenderer";
import { HoldToConfirmButton } from "./HoldToConfirmButton";
import { fetchPatientDayVisits } from "@/lib/api/day-visits";
import { mapDayVisitToStation } from "@/lib/day-visit-map";
import { V2_DAY_BRIDGE_ENABLED } from "@/lib/workspace";
import type { VisitStationDto } from "@/types/clinic";

type MobileTab = "journey" | "intake" | "wayfinding" | "emr";

interface PatientMobileProfileProps {
  snapshot: ClinicSnapshot;
  selectedPatientId: number;
  onSelectPatient: (id: number) => void;
  onAction: (payload: Record<string, unknown>) => Promise<unknown>;
  busy: boolean;
  userId?: number | null;
  compactEmbed?: boolean;
  desktop?: boolean;
  hidePatientSwitch?: boolean;
  initialTab?: MobileTab;
  readOnly?: boolean;
  hideTabBar?: boolean;
  /** مخفی‌کردن مسیر/هیرو و قفل تب‌ها روی پیش‌پذیرش (نشست یا گیت عکس) */
  lockNonIntakeTabs?: boolean;
}

export function PatientMobileProfile({
  snapshot,
  selectedPatientId,
  onSelectPatient,
  onAction,
  busy,
  userId = null,
  compactEmbed = false,
  desktop = false,
  hidePatientSwitch = false,
  initialTab = "journey",
  readOnly = false,
  hideTabBar = false,
  lockNonIntakeTabs = false,
}: PatientMobileProfileProps) {
  const basePatient: PatientFullDto | undefined =
    snapshot.patients.find((p) => p.id === selectedPatientId) ??
    snapshot.patients[0];

  // UC-OWN-15 — ایستگاه‌های روز از API (نه mock عددی)
  const [dayStations, setDayStations] = useState<VisitStationDto[]>([]);

  useEffect(() => {
    const sid = basePatient?.serverId;
    if (!V2_DAY_BRIDGE_ENABLED || !sid) {
      setDayStations([]);
      return;
    }
    let cancelled = false;
    void fetchPatientDayVisits(sid)
      .then((rows) => {
        if (cancelled) return;
        setDayStations(rows.map((r) => mapDayVisitToStation(r, basePatient!.id)));
      })
      .catch(() => {
        if (!cancelled) setDayStations([]);
      });
    return () => {
      cancelled = true;
    };
  }, [basePatient?.serverId, basePatient?.id]);

  const patient: PatientFullDto | undefined = useMemo(() => {
    if (!basePatient) return undefined;
    if (dayStations.length === 0) return basePatient;
    return { ...basePatient, stations: dayStations };
  }, [basePatient, dayStations]);

  const [activeTab, setActiveTab] = useState<MobileTab>(initialTab);
  const [showQrScannerModal, setShowQrScannerModal] = useState(false);
  const [showPdfModal, setShowPdfModal] = useState(false);
  const [qrInputToken, setQrInputToken] = useState("");
  const [qrError, setQrError] = useState("");
  const [alertBannerDismissed, setAlertBannerDismissed] = useState(false);
  // بنر تاریخ مراجعه — نشست‌محور تا برای همان نوبت دوباره مزاحم نشود
  const visitBannerKey =
    patient?.scheduledVisitDate && patient?.id
      ? `nabz_visit_banner_${patient.id}_${String(patient.scheduledVisitDate).slice(0, 10)}`
      : null;
  const [visitBannerDismissed, setVisitBannerDismissed] = useState(() => {
    if (!visitBannerKey || typeof sessionStorage === "undefined") return false;
    try {
      return sessionStorage.getItem(visitBannerKey) === "1";
    } catch {
      return false;
    }
  });

  // Wayfinding selected floor
  const [selectedFloor, setSelectedFloor] = useState<number>(2);

  const roomMap = useMemo(() => {
    return new Map<string, RoomDto>(snapshot.rooms.map((r) => [r.code, r]));
  }, [snapshot.rooms]);

  const activeStation = useMemo(() => {
    if (!patient) return undefined;
    return (
      patient.stations.find(
        (s) =>
          s.status === "in_progress" ||
          s.status === "checked_in" ||
          s.status === "waiting"
      ) ?? patient.stations.find((s) => s.status === "pending")
    );
  }, [patient]);

  const activeRoom = activeStation
    ? roomMap.get(activeStation.roomCode)
    : undefined;

  useEffect(() => {
    setAlertBannerDismissed(false);
  }, [patient?.id]);

  useEffect(() => {
    if (!visitBannerKey) {
      setVisitBannerDismissed(false);
      return;
    }
    try {
      setVisitBannerDismissed(sessionStorage.getItem(visitBannerKey) === "1");
    } catch {
      setVisitBannerDismissed(false);
    }
  }, [visitBannerKey]);

  // Sync floor & auto-open wayfinding when triggered by specialist completion!
  useEffect(() => {
    if (activeRoom) {
      setSelectedFloor(activeRoom.floor);
    }
  }, [activeRoom]);

  useEffect(() => {
    if (lockNonIntakeTabs) {
      setActiveTab("intake");
      return;
    }
    if (!desktop && patient?.autoOpenWayfinding && patient.intakeCompleted) {
      setActiveTab("wayfinding");
    }
  }, [desktop, patient?.id, patient?.autoOpenWayfinding, patient?.intakeCompleted, lockNonIntakeTabs]);

  useEffect(() => {
    if (lockNonIntakeTabs && activeTab !== "intake") setActiveTab("intake");
  }, [lockNonIntakeTabs, activeTab]);

  if (!patient) {
    return (
      <div className="p-8 text-center text-sm text-slate-500">
        هیچ سلامتجویی در کلینیک ثبت نشده است.
      </div>
    );
  }

  const completedCount = patient.stations.filter(
    (s) => s.status === "completed"
  ).length;
  const allCompleted =
    patient.stations.length > 0 && completedCount === patient.stations.length;

  const unreadAlerts = patient.alerts.filter((a) => !a.isRead);
  const hasCardio = patient.stations.some((s) => ["CARDIO", "ECG"].includes(s.roomCode));
  const hasPulmo = patient.stations.some((s) => s.roomCode === "PULMO");
  const hasDental = patient.stations.some((s) => s.roomCode === "DENTAL");
  const hasRadiology = patient.stations.some((s) => s.roomCode === "RADIO");

  // کیوسک/سوییچ QR — به API وصل نیست؛ مسیر ساختگی حذف شد (موج ۷)
  const handleQrTokenLookup = (e: React.FormEvent) => {
    e.preventDefault();
    setQrError("ورود با اسکن QR پذیرش هنوز به سامانه وصل نشده است.");
  };

  // نقشه فقط ایستگاه‌های فعال کاتالوگ را نشان می‌دهد (UC-ADM-25)
  const roomsOnFloor = activeClinicRooms(snapshot.rooms).filter((r) => r.floor === selectedFloor);

  const membership = findActiveContractMembership(snapshot.contracts, patient.nationalId);
  const clinicRow =
    snapshot.platform.clinics.find((c) => c.isCurrentTenant) ?? snapshot.platform.clinics[0];
  const coordinationPhone =
    clinicRow?.preAdmitSupportPhone?.trim() ||
    clinicRow?.adminPhone?.trim() ||
    snapshot.platform.settings.supportPhone?.trim() ||
    "";
  const roadmapStages = buildHealthRoadmap(patient, membership?.member ?? null, {
    catalog: { pathways: snapshot.pathways, rooms: snapshot.rooms },
    coordinationPhone,
  });
  const roadmap = roadmapProgress(
    roadmapStages,
    preAdmitPartialPct(patient, membership?.member?.profileProgressPct ?? 0)
  );
  const roadmapActive = roadmapStages.find((s) => s.state === "active");
  const hideGlobalRoadmap = lockNonIntakeTabs;

  const goRoadmapStage = (stageId: string) => {
    if (lockNonIntakeTabs) {
      setActiveTab("intake");
      return;
    }
    if (stageId === "pre") setActiveTab("intake");
    else if (stageId === "emr" || stageId === "analysis" || stageId === "monitor") setActiveTab("emr");
    else if (stageId === "visit") setActiveTab("wayfinding");
    else setActiveTab("journey");
  };

  return (
    <div
      className={`mx-auto w-full ${
        desktop ? "patient-desktop" : compactEmbed ? "max-w-[410px]" : "max-w-[650px]"
      }`}
      data-tab={activeTab}
    >
      {/* Responsive patient workspace */}
      <div className={desktop ? "flex flex-col" : "relative flex min-h-screen flex-col bg-slate-50 pb-2"}>
        {/* Top Mobile Companion Header (Passwordless QR Session) */}
        <header className={desktop ? "hidden" : "bg-[#20745c] px-5 pt-5 pb-4 text-white"}>
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2.5">
              <div className="flex h-10 w-10 items-center justify-center rounded-2xl bg-white/15 backdrop-blur-xs">
                <QrCode className="h-5 w-5 text-white" />
              </div>
              <div>
                <div className="flex items-center gap-1.5">
                  <span className="text-sm font-extrabold">
                    {patient.fullName}
                  </span>
                  <span className="rounded-full bg-emerald-400/25 px-2 py-0.5 text-[10px] font-bold text-emerald-50">
                    ورود با QR بدون رمز
                  </span>
                </div>
                <div className="mt-0.5 flex items-center gap-2 text-[11px] text-sky-100">
                  <span dir="ltr" className="font-mono">
                    {patient.qrToken}
                  </span>
                  <span>•</span>
                  <span className="truncate">{patient.pathwayTitle}</span>
                </div>
              </div>
            </div>

            <button
              type="button"
              onClick={() => setShowQrScannerModal(true)}
              className={`${hidePatientSwitch ? "hidden" : ""} shrink-0 rounded-xl border border-white/25 bg-white/15 px-2.5 py-1.5 text-[11px] font-bold text-white transition hover:bg-white/25`}
            >
              اسکن QR دیگر
            </button>
          </div>

          {/* Shared 6-stage health roadmap strip — hidden while intake is locked */}
          {!hideGlobalRoadmap && (
            <>
              <div className="mt-3 flex items-center justify-between text-[11px] text-emerald-50/90">
                <span>
                  نقشه راه سلامتی:{" "}
                  {roadmapActive
                    ? roadmapActive.id === "pre"
                      ? "شما در ابتدای مسیر هستید"
                      : `مرحله «${roadmapActive.title}»`
                    : "مسیر کامل شد"}
                </span>
                <span className="font-bold text-white">
                  {toFaDigits(roadmap.done)}/{toFaDigits(roadmap.total)} · {toFaDigits(roadmap.pct)}٪
                </span>
              </div>
              <div className="mt-2 flex items-center gap-1">
                {roadmapStages.map((stage) => (
                  <button
                    key={stage.id}
                    type="button"
                    disabled={stage.state === "locked" || (lockNonIntakeTabs && stage.id !== "pre")}
                    title={stage.title}
                    onClick={() => goRoadmapStage(stage.id)}
                    className={`h-1.5 flex-1 rounded-full transition ${
                      stage.state === "done"
                        ? "bg-emerald-300"
                        : stage.state === "active"
                          ? "bg-white shadow-[0_0_0_2px_rgba(255,255,255,0.35)]"
                          : "bg-white/25"
                    } ${stage.state === "locked" || (lockNonIntakeTabs && stage.id !== "pre") ? "cursor-not-allowed" : "cursor-pointer"}`}
                  />
                ))}
              </div>
              {roadmapActive?.id === "pre" && !readOnly && (
                <button
                  type="button"
                  onClick={() => setActiveTab("intake")}
                  className="mt-3 flex w-full items-center justify-center gap-1.5 rounded-xl bg-white px-3 py-2 text-[11px] font-extrabold text-[#1d4f3c]"
                >
                  <ClipboardList className="h-3.5 w-3.5" />
                  ورود به پیش‌پذیرش
                </button>
              )}
              <div className="mt-2 text-[10px] text-emerald-50/70">
                {patient.stations.length > 0
                  ? `مسیر امروز: ${toFaDigits(completedCount)} از ${toFaDigits(patient.stations.length)} ایستگاه`
                  : (patient.pathwayItinerary?.length ?? 0) > 0
                    ? `مسیر مراجعه: ${toFaDigits((patient.pathwayItinerary ?? []).filter((s) => s.confirmed).length)} از ${toFaDigits(patient.pathwayItinerary!.length)} ایستگاه`
                    : null}
              </div>
            </>
          )}
        </header>

        {/* بنر معرفی به بیمارستان — مستقل از مجوز اکشن‌های پنل */}
        {patient.hospitalIntroStatus === "not_introduced" && (
          <div className="border-b border-amber-200 bg-amber-50 px-3.5 py-2.5 text-[11px] leading-relaxed text-amber-950">
            هنوز در فهرستی به بیمارستان{" "}
            <span className="font-bold">{patient.hospitalName || "کلینیک"}</span> معرفی نشده‌اید.
            در صورت نیاز با سازمان یا ادمین کلینیک هماهنگ کنید.
          </div>
        )}
        {patient.hospitalIntroStatus === "mobile_mismatch" && (
          <div className="border-b border-amber-200 bg-amber-50 px-3.5 py-2.5 text-[11px] leading-relaxed text-amber-950">
            شما با شمارهٔ دیگری
            {patient.introducedMobileMasked ? ` (${toFaDigits(patient.introducedMobileMasked)})` : ""} به
            بیمارستان{" "}
            <span className="font-bold">{patient.hospitalName || "کلینیک"}</span> معرفی شده‌اید. با همان
            شماره وارد شوید؛ یا در پنل موبایل خود را تغییر دهید، یا از ادمین کلینیک بخواهید شماره را اصلاح
            کند.
          </div>
        )}
        {/* تاریخ مراجعه از رستر — قبل از تکمیل پیش‌پذیرش؛ با «متوجه شدم» بسته می‌شود */}
        {patient.scheduledVisitDate && !patient.intakeCompleted && !visitBannerDismissed && (
          <div className="border-b border-teal-200 bg-teal-50 px-3.5 py-2.5">
            <div className="flex items-start justify-between gap-2">
              <p className="min-w-0 flex-1 text-[11px] leading-relaxed text-teal-950">
                مراجعه شما در تاریخ{" "}
                <span className="font-bold">{toFaDigits(formatFaDate(patient.scheduledVisitDate))}</span> است.
                لطفاً پیش‌پذیرش را قبل از آن روز تکمیل کنید تا در بیمارستان معطل نشوید.
              </p>
              <button
                type="button"
                onClick={() => {
                  setVisitBannerDismissed(true);
                  if (visitBannerKey) {
                    try {
                      sessionStorage.setItem(visitBannerKey, "1");
                    } catch {
                      /* private mode */
                    }
                  }
                }}
                className="shrink-0 rounded-lg bg-teal-700 px-2 py-1 text-[10px] font-bold text-white hover:bg-teal-800"
              >
                متوجه شدم
              </button>
            </div>
          </div>
        )}
        {patient.scheduledVisitDate && patient.intakeCompleted && (
          <div className="border-b border-slate-200 bg-slate-50 px-3.5 py-2 text-[11px] text-slate-700">
            تاریخ مراجعه: {toFaDigits(formatFaDate(patient.scheduledVisitDate))}
          </div>
        )}

        {/* UC-OWN-14: مسیر ایستگاه‌ها پس از پیش‌پذیرش — ترتیب پیشنهادی؛ تیک بدون الزام ترتیب */}
        {patient.intakeCompleted && (patient.pathwayItinerary?.length ?? 0) > 0 && (
          <div className="border-b border-teal-100 bg-white px-3.5 py-3">
            <div className="mb-2 flex items-center justify-between gap-2">
              <div>
                <div className="text-[11px] font-extrabold text-teal-900">مسیر مراجعه شما</div>
                <div className="text-[10px] text-slate-500">
                  ترتیب پیشنهادی است؛ در صورت نیاز می‌توانید خارج از ترتیب تأیید کنید.
                </div>
              </div>
              {patient.pathwayTitle ? (
                <span className="rounded-full bg-teal-50 px-2 py-0.5 text-[10px] font-bold text-teal-800 ring-1 ring-teal-100">
                  {patient.pathwayTitle}
                </span>
              ) : null}
            </div>
            <ol className="space-y-2">
              {(patient.pathwayItinerary ?? []).map((st) => (
                <li
                  key={st.stationDefId}
                  className="flex items-center gap-2 rounded-xl border border-slate-100 bg-slate-50/80 px-2.5 py-2"
                >
                  <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-white text-[10px] font-bold text-slate-600 ring-1 ring-slate-200">
                    {toFaDigits(st.stepOrder)}
                  </span>
                  <div className="min-w-0 flex-1">
                    <div className="truncate text-[12px] font-bold text-slate-800">{st.titleFa}</div>
                    {st.isOptional ? (
                      <div className="text-[10px] text-amber-700">اختیاری — در صورت صلاح‌دید پزشک</div>
                    ) : null}
                  </div>
                  <HoldToConfirmButton
                    confirmed={st.confirmed}
                    disabled={busy || readOnly}
                    label="انجام دادم (۳ ثانیه نگه دارید)"
                    doneLabel="رفتم"
                    onConfirm={() =>
                      onAction({
                        action: "CONFIRM_PATHWAY_STATION",
                        stationDefId: st.stationDefId,
                        patientId: patient.id,
                      })
                    }
                  />
                </li>
              ))}
            </ol>
          </div>
        )}

        {/* Desktop / embedded compact roadmap bar — hidden while intake is locked */}
        {desktop && !hideGlobalRoadmap && (
          <div className="mb-3 rounded-2xl border border-[#cfe2d7] bg-[linear-gradient(120deg,#edf7f2,#ffffff)] px-4 py-3">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div>
                <div className="text-[11px] font-semibold text-[#3f7b60]">نقشه راه سلامتی شما</div>
                <div className="mt-0.5 text-sm font-extrabold text-[#1d3f32]">
                  {roadmapActive
                    ? roadmapActive.id === "pre"
                      ? "شما در ابتدای مسیر هستید"
                      : `شما در مرحله «${roadmapActive.title}» هستید`
                    : "تمام مراحل نقشه راه کامل شد"}
                </div>
              </div>
              <span className="rounded-full bg-white px-2.5 py-1 text-[11px] font-bold text-[#20745c] ring-1 ring-[#d7e8df]">
                {toFaDigits(roadmap.pct)}٪
              </span>
            </div>
            <div className="mt-2.5 flex gap-1">
              {roadmapStages.map((stage) => (
                <button
                  key={stage.id}
                  type="button"
                  disabled={stage.state === "locked" || (lockNonIntakeTabs && stage.id !== "pre")}
                  onClick={() => goRoadmapStage(stage.id)}
                  className={`group flex min-w-0 flex-1 flex-col items-center gap-1 disabled:cursor-not-allowed`}
                >
                  <span
                    className={`h-1.5 w-full rounded-full ${
                      stage.state === "done"
                        ? "bg-emerald-500"
                        : stage.state === "active"
                          ? "bg-[#20745c]"
                          : "bg-slate-200"
                    }`}
                  />
                  <span className={`truncate text-[9px] font-semibold ${stage.state === "active" ? "text-[#20745c]" : "text-slate-400"}`}>
                    {stage.title}
                  </span>
                </button>
              ))}
            </div>
            {roadmapActive?.id === "pre" && !readOnly && (
              <button type="button" onClick={() => setActiveTab("intake")} className="primary-button mt-3 w-full justify-center py-2.5">
                <ClipboardList className="h-4 w-4" />
                ورود به پیش‌پذیرش
              </button>
            )}
          </div>
        )}

        {/* Live Unread Notification / Auto-Wayfinding Alert Banner */}
        {(() => {
          if (alertBannerDismissed) return null;
          const preAdmitPending = !patient.intakeCompleted;
          const visibleAlerts = preAdmitPending
            ? unreadAlerts.filter(
                (a) =>
                  a.alertType !== "move_to_room" &&
                  !/ایستگاه فعلی شما/.test(a.message) &&
                  !/تشریف ببرید/.test(a.message)
              )
            : unreadAlerts;
          const bannerMessage = visibleAlerts[0]?.message;
          const showWayfinding = Boolean(patient.autoOpenWayfinding && activeRoom && !preAdmitPending);
          if (!bannerMessage && !showWayfinding) return null;
          return (
          <div className="border-b border-sky-200 bg-sky-50 px-3.5 py-2.5">
            <div className="flex items-start justify-between gap-2">
              <div className="flex items-start gap-2">
                <Bell className="mt-0.5 h-4 w-4 shrink-0 animate-bounce text-sky-600" />
                <div className="text-xs leading-relaxed text-sky-950">
                  {showWayfinding ? (
                    <span className="font-bold text-emerald-700">
                      ایستگاه قبلی سبز شد! نقشه هدایت به «{activeRoom!.name}»
                      (طبقه {toFaDigits(activeRoom!.floor)}، اتاق{" "}
                      {activeRoom!.roomNumber}) به صورت خودکار باز شد.{" "}
                    </span>
                  ) : null}
                  {bannerMessage}
                </div>
              </div>
              <button
                type="button"
                disabled={busy || readOnly}
                onClick={() => {
                  setAlertBannerDismissed(true);
                  void onAction({
                    action: "MARK_ALERTS_READ",
                    patientId: patient.id,
                  });
                }}
                className="shrink-0 rounded-lg bg-sky-600 px-2 py-1 text-[10px] font-bold text-white hover:bg-sky-700"
              >
                متوجه شدم
              </button>
            </div>
          </div>
          );
        })()}

        {/* Persistent Allergy Pill if allergies exist */}
        {patient.allergies.length > 0 && (
          <div className="flex items-center justify-between border-b border-red-200 bg-red-50/90 px-3.5 py-1.5 text-[11px] text-red-800">
            <div className="flex items-center gap-1.5 font-bold">
              <ShieldAlert className="h-3.5 w-3.5 text-red-600" />
              <span>
                هشدار قرمز حساسیت فعال برای پزشکان:{" "}
                {patient.allergies.map((a) => a.substance).join("، ")}
              </span>
            </div>
          </div>
        )}

        {/* Main Scrollable Content Area */}
        <div className={desktop ? "patient-content py-5" : "patient-content flex-1 px-3.5 pt-3.5 pb-24"}>
          {/* ================= TAB 1: MY LIVE JOURNEY ================= */}
          {activeTab === "journey" && (
            <div className="space-y-4">
              {/* Current Station Spotlight Card */}
              {allCompleted ? (
                <div className="rounded-2xl border border-emerald-300 bg-gradient-to-bl from-emerald-50 to-teal-50 p-4 shadow-xs">
                  <div className="flex items-center gap-2.5">
                    <div className="flex h-11 w-11 items-center justify-center rounded-2xl bg-emerald-600 text-white">
                      <CheckCircle2 className="h-6 w-6" />
                    </div>
                    <div>
                      <div className="text-xs font-bold text-emerald-700">
                        پایان موفقیت‌آمیز مراجعات امروز
                      </div>
                      <h2 className="text-base font-extrabold text-slate-900">
                        کلیه ایستگاه‌های درمانی شما تکمیل شد
                      </h2>
                    </div>
                  </div>
                  <p className="mt-2.5 text-xs leading-relaxed text-slate-700">
                    تمامی نتایج آزمایشگاه، نوار قلب، تشخیص‌های پزشکان متخصص و نسخه‌های
                    دارویی امروز شما تجمیع شده است.
                  </p>
                  <button
                    type="button"
                    onClick={() => setActiveTab("emr")}
                    className="mt-3 flex w-full items-center justify-center gap-2 rounded-xl bg-emerald-600 py-2.5 text-xs font-bold text-white shadow-xs transition hover:bg-emerald-700"
                  >
                    <FileCheck2 className="h-4 w-4" />
                    مشاهده پرونده کامل امروز
                  </button>
                </div>
              ) : !patient.intakeCompleted ? (
                <div className="rounded-2xl border-2 border-amber-400 bg-amber-50/80 p-4 shadow-xs">
                  <div className="flex items-center justify-between">
                    <span className="inline-flex items-center gap-1.5 rounded-full bg-amber-100 px-2.5 py-0.5 text-[11px] font-extrabold text-amber-900">
                      <span className="h-2 w-2 animate-ping rounded-full bg-amber-600" />
                      قدم فعلی: پیش‌پذیرش
                    </span>
                  </div>
                  <h2 className="mt-2.5 text-base font-extrabold text-slate-900">
                    پرسشنامه پیش‌پذیرش هنوز تکمیل نشده است
                  </h2>
                  <p className="mt-1 text-xs leading-6 text-slate-700">
                    پذیرش کلینیک ثبت شده، اما مسیر ایستگاه‌ها (مثل آزمایشگاه) بعد از ثبت نهایی پرسشنامه فعال می‌شود.
                  </p>
                  <button
                    type="button"
                    onClick={() => setActiveTab("intake")}
                    className="mt-3 flex w-full items-center justify-center gap-2 rounded-xl bg-amber-600 py-3 text-xs font-extrabold text-white"
                  >
                    <ClipboardList className="h-4 w-4" />
                    شروع پرسشنامه پیش‌پذیرش
                  </button>
                </div>
              ) : (
                <div className="mb-3 rounded-2xl border border-emerald-200 bg-emerald-50/80 p-3.5 text-xs text-emerald-900">
                  <strong className="block font-bold">پیش‌پذیرش تکمیل شده</strong>
                  <span className="mt-1 block leading-6">
                    شما قبلاً پیش‌پذیرش را تکمیل کرده‌اید؛ نیازی به تکرار این مرحله نیست. اگر پرسشنامهٔ جدیدی برای شما منتشر شود، اینجا نمایش داده می‌شود.
                  </span>
                </div>
              )}
              {patient.intakeCompleted && activeStation && activeRoom ? (
                <div className="rounded-2xl border-2 border-sky-500 bg-white p-4 shadow-xs">
                  <div className="flex items-center justify-between">
                    <span className="inline-flex items-center gap-1.5 rounded-full bg-sky-100 px-2.5 py-0.5 text-[11px] font-extrabold text-sky-800">
                      <span className="h-2 w-2 animate-ping rounded-full bg-sky-600" />
                      موقعیت لحظه‌ای شما در کلینیک
                    </span>
                    <span className="text-[11px] font-semibold text-slate-500">
                      ایستگاه {toFaDigits(activeStation.stepOrder)} از{" "}
                      {toFaDigits(patient.stations.length)}
                    </span>
                  </div>

                  <h2 className="mt-2.5 text-base font-extrabold text-slate-900">
                    ایستگاه فعلی: {activeRoom.name} — طبقه{" "}
                    {toFaDigits(activeRoom.floor)}، اتاق {activeRoom.roomNumber}
                  </h2>
                  <p className="mt-1 text-xs text-slate-600">
                    مسئول ایستگاه: {roomStaffDisplay(activeRoom, snapshot.staff).name}
                  </p>

                  <div className="mt-3.5 grid grid-cols-2 gap-2">
                    {activeStation.status === "waiting" ? (
                      <button
                        type="button"
                        disabled={busy || readOnly}
                        onClick={() =>
                          onAction({
                            action: "PATIENT_STATION_CHECKIN",
                            patientId: patient.id,
                            stationId: activeStation.serverId ?? activeStation.id,
                            stationServerId: activeStation.serverId,
                          })
                        }
                        className="col-span-2 flex items-center justify-center gap-2 rounded-xl bg-sky-600 py-3 text-xs font-extrabold text-white shadow-sm transition hover:bg-sky-700 disabled:opacity-50"
                      >
                        <UserCheck className="h-4 w-4" />
                        اعلام حضور در ایستگاه (Check-in)
                      </button>
                    ) : (
                      <div className="col-span-2 flex items-center justify-center gap-2 rounded-xl border border-emerald-200 bg-emerald-50 py-2.5 text-xs font-bold text-emerald-800">
                        <CheckCircle2 className="h-4 w-4 text-emerald-600" />
                        {activeStation.status === "checked_in"
                          ? "حضور شما پشت درب اتاق ثبت شد — منتظر فراخوان باشید"
                          : "در داخل اتاق — در حال دریافت خدمت درمانی"}
                      </div>
                    )}

                    <button
                      type="button"
                      onClick={() => setActiveTab("wayfinding")}
                      className="col-span-2 flex items-center justify-center gap-1.5 rounded-xl border border-slate-200 bg-slate-50 py-2 text-xs font-bold text-slate-700 hover:bg-slate-100"
                    >
                      <Navigation className="h-3.5 w-3.5 text-sky-600" />
                      نمایش نقشه مسیر و نکات آمادگی قبل از ورود
                    </button>
                  </div>
                </div>
              ) : null}

              {/* Graphical Station Timeline */}
              <div className="rounded-2xl border border-slate-200 bg-white p-4">
                <div className="mb-3 flex items-center justify-between">
                  <h3 className="text-xs font-extrabold text-slate-800">
                    تایم‌لاین گرافیکی مسیر درمانی امروز
                  </h3>
                  <div className="flex items-center gap-2 text-[10px] font-semibold">
                    <span className="flex items-center gap-1 text-emerald-700">
                      <span className="h-2 w-2 rounded-full bg-emerald-600" />
                      انجام‌شده
                    </span>
                    <span className="flex items-center gap-1 text-sky-700">
                      <span className="h-2 w-2 rounded-full bg-sky-600" />
                      در جریان
                    </span>
                    <span className="flex items-center gap-1 text-slate-500">
                      <span className="h-2 w-2 rounded-full bg-slate-300" />
                      باقی‌مانده
                    </span>
                  </div>
                </div>

                <div className="relative space-y-3 pr-2">
                  {patient.stations.map((st, idx) => {
                    const rm = roomMap.get(st.roomCode);
                    const isDone = st.status === "completed";
                    const isSampleTaken = st.status === "sample_taken";
                    const isCurrent =
                      st.status === "waiting" ||
                      st.status === "checked_in" ||
                      st.status === "in_progress";

                    return (
                      <div key={st.id} className="relative flex gap-3">
                        {/* Vertical connector line */}
                        {idx < patient.stations.length - 1 && (
                          <div
                            className={`absolute top-8 right-[13px] bottom-[-14px] w-0.5 ${
                              isDone
                                ? "bg-emerald-500"
                                : isSampleTaken
                                  ? "bg-teal-400"
                                  : isCurrent
                                    ? "bg-sky-300"
                                    : "bg-slate-200"
                            }`}
                          />
                        )}

                        {/* Status Circle */}
                        <div
                          className={`z-10 mt-1 flex h-7 w-7 shrink-0 items-center justify-center rounded-full text-xs font-extrabold ${
                            isDone
                              ? "bg-emerald-600 text-white"
                              : isSampleTaken
                                ? "bg-teal-600 text-white"
                                : isCurrent
                                  ? "bg-blue-500 text-white ring-4 ring-blue-100"
                                  : "bg-slate-200 text-slate-600"
                          }`}
                        >
                          {isDone ? (
                            <Check className="h-4 w-4" />
                          ) : (
                            toFaDigits(st.stepOrder)
                          )}
                        </div>

                        {/* Station Card */}
                        <div
                          className={`flex-1 rounded-xl border p-3 transition ${
                            isDone
                              ? "border-emerald-200 bg-emerald-50/50"
                              : isSampleTaken
                                ? "border-teal-200 bg-teal-50/60"
                                : isCurrent
                                  ? "border-blue-300 bg-blue-50/40 shadow-2xs"
                                  : "border-slate-200 bg-slate-50/60 opacity-85"
                          }`}
                        >
                          <div className="flex flex-wrap items-center justify-between gap-1">
                            <span className="text-xs font-extrabold text-slate-900">
                              {st.roomName}
                            </span>
                            <span
                              className={`rounded-full px-2 py-0.5 text-[10px] font-bold ${
                                isDone
                                  ? "bg-emerald-100 text-emerald-800"
                                  : isSampleTaken
                                    ? "bg-amber-100 text-amber-900"
                                    : isCurrent
                                      ? "bg-sky-600 text-white"
                                      : "bg-slate-200 text-slate-600"
                              }`}
                            >
                              {isDone
                                ? "انجام شد"
                                : isSampleTaken
                                  ? "نمونه‌گیری شد • جواب در دست تهیه"
                                  : st.status === "checked_in"
                                    ? "اعلام حضور شده"
                                    : st.status === "in_progress"
                                      ? "در حال ویزیت"
                                      : isCurrent
                                        ? "ایستگاه فعلی"
                                        : "باقی‌مانده"}
                            </span>
                          </div>

                          {rm && (
                            <div className="mt-1 flex items-center gap-2 text-[11px] text-slate-600">
                              <MapPin className="h-3 w-3 text-slate-400" />
                              <span>
                                طبقه {toFaDigits(rm.floor)}، اتاق {rm.roomNumber}
                              </span>
                              <span>•</span>
                              <span className="truncate">{roomStaffDisplay(rm, snapshot.staff).name}</span>
                            </div>
                          )}

                          {st.addedByDoctor && (
                            <div className="mt-1.5 inline-block rounded-md bg-purple-100 px-2 py-0.5 text-[10px] font-bold text-purple-800">
                              {st.addedByDoctor}
                            </div>
                          )}

                          {isSampleTaken && (
                            <p className="mt-1.5 text-[11px] font-medium text-teal-900">
                              بدون نیاز به انتظار در سالن آزمایشگاه، به ایستگاه بعدی
                              مراجعه فرمایید؛ جواب خودکار به پزشک ارسال می‌شود.
                            </p>
                          )}

                          {isCurrent && st.status === "waiting" && (
                            <button
                              type="button"
                              disabled={busy || readOnly}
                              onClick={() =>
                                onAction({
                                  action: "PATIENT_STATION_CHECKIN",
                                  patientId: patient.id,
                                  stationId: st.serverId ?? st.id,
                                  stationServerId: st.serverId,
                                })
                              }
                              className="mt-2.5 inline-flex items-center gap-1.5 rounded-lg bg-sky-600 px-3 py-1.5 text-[11px] font-bold text-white hover:bg-sky-700"
                            >
                              <UserCheck className="h-3.5 w-3.5" />
                              اعلام حضور در این ایستگاه
                            </button>
                          )}
                        </div>
                      </div>
                    );
                  })}
                </div>
              </div>
            </div>
          )}

          {/* ================= TAB 2: DOCS-DRIVEN PRE-ADMIT QUESTIONNAIRE ================= */}
          {activeTab === "intake" && (
            <div className="space-y-4">
              <PreAdmitFormRenderer
                patient={patient}
                forms={snapshot.forms ?? []}
                onAction={onAction}
                busy={busy}
                readOnly={readOnly}
                userId={userId}
                fraudIntervalSeconds={snapshot.platform?.settings?.fraudAutoCaptureSeconds ?? 7}
                clinicLocation={snapshot.clinicLocation}
                enableFraudWatch={snapshot.platform?.settings?.featureFlags?.fraudWatch !== false}
                enableGpsTracking={snapshot.platform?.settings?.featureFlags?.gpsTracking !== false}
              />
            </div>
          )}

          {/* ================= TAB 3: HOSPITAL WAYFINDING ================= */}
          {activeTab === "wayfinding" && (
            <div className="space-y-4">
              {/* Target Destination Card */}
              {activeRoom ? (
                <div className="rounded-2xl border-2 border-sky-500 bg-white p-3.5 shadow-2xs">
                  <div className="flex items-center justify-between">
                    <span className="inline-flex items-center gap-1 rounded-full bg-sky-100 px-2.5 py-0.5 text-[10px] font-extrabold text-sky-800">
                      <Navigation className="h-3 w-3" />
                      مسیریابی زنده تا ایستگاه مقصد
                    </span>
                    <span className="text-xs font-bold text-sky-700">
                      طبقه {toFaDigits(activeRoom.floor)} • اتاق{" "}
                      {activeRoom.roomNumber}
                    </span>
                  </div>
                  <h2 className="mt-2 text-sm font-extrabold text-slate-900">
                    مقصد فعلی: {activeRoom.name}
                  </h2>
                  <p className="mt-1 text-xs leading-relaxed text-slate-600">
                    {activeRoom.wayfindingSteps}
                  </p>
                </div>
              ) : (
                <div className="rounded-2xl border border-emerald-200 bg-emerald-50 p-3.5 text-xs font-bold text-emerald-800">
                  کلیه ایستگاه‌های امروز شما به پایان رسیده است. جهت خروج به لابی
                  طبقه ۱ مراجعه فرمایید.
                </div>
              )}

              {/* Floor Selector */}
              <div className="grid grid-cols-3 gap-1.5 rounded-xl bg-slate-200/70 p-1">
                {[1, 2, 3].map((fl) => (
                  <button
                    key={fl}
                    type="button"
                    onClick={() => setSelectedFloor(fl)}
                    className={`rounded-lg py-2 text-xs font-bold transition ${
                      selectedFloor === fl
                        ? "bg-white text-sky-700 shadow-xs"
                        : "text-slate-600 hover:text-slate-900"
                    }`}
                  >
                    طبقه {toFaDigits(fl)}
                    {activeRoom?.floor === fl ? " (مقصد)" : ""}
                  </button>
                ))}
              </div>

              {/* Architectural Clinic Floor SVG Map */}
              <div className="overflow-hidden rounded-2xl border border-slate-200 bg-white p-3">
                <div className="mb-2 flex items-center justify-between text-[11px] text-slate-500">
                  <span className="font-bold text-slate-800">
                    پشته‌نگاری معماری طبقه {toFaDigits(selectedFloor)} نفس
                  </span>
                  <span>آسانسور مرکزی ⇆ راهروها</span>
                </div>

                <svg
                  viewBox="0 0 400 230"
                  className="w-full rounded-xl border border-slate-100 bg-slate-50"
                >
                  {/* Corridor Cross Layout */}
                  <rect
                    x="20"
                    y="98"
                    width="360"
                    height="36"
                    rx="8"
                    fill="#E2E8F0"
                  />
                  <rect
                    x="175"
                    y="20"
                    width="50"
                    height="190"
                    rx="8"
                    fill="#E2E8F0"
                  />

                  {/* Central Elevator Core */}
                  <rect
                    x="176"
                    y="92"
                    width="48"
                    height="48"
                    rx="10"
                    fill="#0F172A"
                  />
                  <text
                    x="200"
                    y="114"
                    textAnchor="middle"
                    fill="#FFFFFF"
                    fontSize="9"
                    fontWeight="bold"
                  >
                    آسانسور
                  </text>
                  <text
                    x="200"
                    y="128"
                    textAnchor="middle"
                    fill="#38BDF8"
                    fontSize="8"
                  >
                    طبقه {toFaDigits(selectedFloor)}
                  </text>

                  {/* Animated Walking Route Line from Elevator to Active Room if on this floor */}
                  {activeRoom && activeRoom.floor === selectedFloor && (
                    <g>
                      <path
                        d={`M 200 116 L ${activeRoom.mapX} 116 L ${activeRoom.mapX} ${activeRoom.mapY}`}
                        fill="none"
                        stroke="#0284C7"
                        strokeWidth="4"
                        strokeDasharray="7 5"
                        strokeLinecap="round"
                      />
                      <circle
                        cx={activeRoom.mapX}
                        cy={activeRoom.mapY}
                        r="18"
                        fill="#0284C7"
                        opacity="0.2"
                      />
                    </g>
                  )}

                  {/* Rooms on Selected Floor */}
                  {roomsOnFloor.map((rm) => {
                    const isTarget = activeRoom?.code === rm.code;
                    const stForRoom = patient.stations.find(
                      (s) => s.roomCode === rm.code
                    );
                    const isDone = stForRoom?.status === "completed";

                    return (
                      <g key={rm.code}>
                        <rect
                          x={rm.mapX - 48}
                          y={rm.mapY - 26}
                          width="96"
                          height="52"
                          rx="10"
                          fill={
                            isTarget
                              ? "#0284C7"
                              : isDone
                                ? "#ECFDF5"
                                : "#FFFFFF"
                          }
                          stroke={
                            isTarget
                              ? "#0369A1"
                              : isDone
                                ? "#059669"
                                : "#94A3B8"
                          }
                          strokeWidth={isTarget ? "2.5" : "1.5"}
                        />
                        <text
                          x={rm.mapX}
                          y={rm.mapY - 5}
                          textAnchor="middle"
                          fill={isTarget ? "#FFFFFF" : "#0F172A"}
                          fontSize="9.5"
                          fontWeight="bold"
                        >
                          اتاق {rm.roomNumber}
                        </text>
                        <text
                          x={rm.mapX}
                          y={rm.mapY + 11}
                          textAnchor="middle"
                          fill={isTarget ? "#E0F2FE" : "#475569"}
                          fontSize="8.5"
                        >
                          {rm.name.slice(0, 18)}
                        </text>
                      </g>
                    );
                  })}
                </svg>
              </div>

              {/* Pre-Service Preparation Instructions Card */}
              <div className="rounded-2xl border border-amber-300 bg-amber-50/80 p-4">
                <div className="flex items-center gap-2 text-xs font-extrabold text-amber-900">
                  <Clock className="h-4 w-4 text-amber-600" />
                  نکات آمادگی الزامی قبل از ورود به ایستگاه
                </div>
                {activeRoom ? (
                  <p className="mt-2 text-xs leading-relaxed text-amber-950">
                    <span className="font-bold">{activeRoom.name}:</span>{" "}
                    {activeRoom.prepInstructions}
                  </p>
                ) : (
                  <p className="mt-2 text-xs text-amber-900">
                    برای مشاهده نکات هر اتاق، یکی از طبقات بالا را بررسی فرمایید.
                  </p>
                )}
              </div>

              {/* Directory of All Clinic Rooms */}
              <div className="rounded-2xl border border-slate-200 bg-white p-3.5">
                <h3 className="text-xs font-extrabold text-slate-800">
                  راهنمای کامل اتاق‌های طبقه {toFaDigits(selectedFloor)}
                </h3>
                <div className="mt-2.5 space-y-2">
                  {roomsOnFloor.map((rm) => (
                    <div
                      key={rm.code}
                      className="rounded-xl border border-slate-100 bg-slate-50 p-2.5 text-xs"
                    >
                      <div className="flex items-center justify-between font-bold text-slate-900">
                        <span>{rm.name}</span>
                        <span className="rounded-md bg-white px-2 py-0.5 text-[11px] text-sky-700">
                          اتاق {rm.roomNumber}
                        </span>
                      </div>
                      <div className="mt-1 text-[11px] text-slate-600">
                        {rm.prepInstructions}
                      </div>
                    </div>
                  ))}
                </div>
              </div>
            </div>
          )}

          {/* ================= TAB 4: TODAY'S EMR & REPORT ================= */}
          {activeTab === "emr" && (
            <div className="space-y-4">
              {/* Header & PDF Download Action */}
              <div className="rounded-2xl border border-sky-200 bg-gradient-to-bl from-sky-50 to-white p-4">
                <div className="flex items-center justify-between">
                  <div>
                    <h2 className="text-sm font-extrabold text-slate-900">
                      پرونده الکترونیک تجمیعی امروز
                    </h2>
                    <p className="mt-0.5 text-[11px] text-slate-600">
                      تجمیع خودکار آزمایشگاه، نوار قلب، تشخیص متخصصین و نسخه‌ها
                    </p>
                  </div>
                  <span
                    className={`rounded-full px-2.5 py-1 text-[10px] font-bold ${
                      allCompleted
                        ? "bg-emerald-100 text-emerald-800"
                        : "bg-sky-100 text-sky-800"
                    }`}
                  >
                    {allCompleted ? "پرونده نهایی کامل" : "در حال تکمیل زنده"}
                  </span>
                </div>

                <button
                  type="button"
                  disabled={!allCompleted}
                  onClick={() => setShowPdfModal(true)}
                  className={`mt-3.5 flex w-full items-center justify-center gap-2 rounded-xl py-3 text-xs font-extrabold text-white shadow-sm transition ${
                    allCompleted
                      ? "bg-emerald-600 hover:bg-emerald-700"
                      : "bg-sky-600 hover:bg-sky-700"
                  }`}
                >
                  <Download className="h-4 w-4" />
                  {allCompleted ? "مشاهده و ذخیره PDF گزارش جامع امروز" : "گزارش نهایی بعد از تکمیل تمام ایستگاه‌ها فعال می‌شود"}
                </button>
              </div>

              {/* کارت خالی با شمارندهٔ صفر نشان داده نمی‌شود — فقط وقتی محتوا هست */}
              {(patient.intakeDocuments?.length ?? 0) > 0 && (
                <div className="rounded-2xl border border-slate-200 bg-white p-3.5">
                  <div className="flex items-center gap-2 text-xs font-extrabold text-slate-900">
                    <FileUp className="h-4 w-4 text-teal-600" />
                    مدارک و نتایج ارسالی (
                    {toFaDigits(patient.intakeDocuments!.length)})
                  </div>
                  <div className="mt-3 space-y-3">
                    {patient.intakeDocuments!.map((group) => (
                      <div
                        key={group.id}
                        className="rounded-xl border border-slate-200 bg-slate-50/70 p-3"
                      >
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <span className="text-xs font-bold text-slate-900">{group.typeLabelFa}</span>
                          <span className="text-[10px] text-slate-400">
                            {toFaDigits(group.files.length)} فایل
                          </span>
                        </div>
                        {group.note && group.note !== group.typeLabelFa && (
                          <p className="mt-1 text-[11px] text-slate-600">{group.note}</p>
                        )}
                        <div className="mt-2.5">
                          <IntakeFileThumbGrid
                            files={group.files}
                            title={group.typeLabelFa}
                            fallbackDocumentDate={group.documentDate}
                            disabled
                          />
                        </div>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {patient.paraclinicResults.length > 0 && (
                <div className="rounded-2xl border border-slate-200 bg-white p-3.5">
                  <div className="flex items-center gap-2 text-xs font-extrabold text-slate-900">
                    <FlaskConical className="h-4 w-4 text-sky-600" />
                    نتایج آزمایشگاه و نوار قلب امروز (
                    {toFaDigits(patient.paraclinicResults.length)})
                  </div>
                  <div className="mt-3 space-y-3">
                    {patient.paraclinicResults.map((res) => (
                      <div
                        key={res.id}
                        className="rounded-xl border border-slate-200 bg-slate-50/70 p-3"
                      >
                        <div className="flex items-center justify-between gap-2">
                          <span className="text-xs font-bold text-slate-900">
                            {res.title}
                          </span>
                          <span
                            className={`shrink-0 rounded-full px-2 py-0.5 text-[10px] font-bold ${
                              res.summaryStatus === "نرمال"
                                ? "bg-emerald-100 text-emerald-800"
                                : "bg-amber-100 text-amber-800"
                            }`}
                          >
                            {res.summaryStatus}
                          </span>
                        </div>

                        <p className="mt-1.5 text-[11px] leading-relaxed text-slate-700">
                          {res.interpretation}
                        </p>

                        {res.metrics.length > 0 && (
                          <div className="mt-2 space-y-1 rounded-lg bg-white p-2">
                            {res.metrics.map((m, idx) => (
                              <div
                                key={idx}
                                className="flex items-center justify-between border-b border-slate-100 pb-1 text-[11px] last:border-none last:pb-0"
                              >
                                <span className="text-slate-700">
                                  {m.parameter}
                                </span>
                                <span
                                  dir="ltr"
                                  className={`font-bold ${
                                    m.abnormal
                                      ? "text-red-600"
                                      : "text-slate-900"
                                  }`}
                                >
                                  {m.value} {m.unit}
                                </span>
                              </div>
                            ))}
                          </div>
                        )}

                        {res.attachmentUrl && (
                          <div className="mt-2 overflow-hidden rounded-lg border border-slate-200 bg-white">
                            <ResultAttachment url={res.attachmentUrl} title={res.title} fileName={res.fileName} />
                          </div>
                        )}
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {patient.clinicalNotes.length > 0 && (
                <div className="rounded-2xl border border-slate-200 bg-white p-3.5">
                  <div className="flex items-center gap-2 text-xs font-extrabold text-slate-900">
                    <Stethoscope className="h-4 w-4 text-emerald-600" />
                    تشخیص‌های متخصصین و نسخه‌های دارویی امروز (
                    {toFaDigits(patient.clinicalNotes.length)})
                  </div>
                  <div className="mt-3 space-y-3">
                    {patient.clinicalNotes.map((note) => (
                      <div
                        key={note.id}
                        className="rounded-xl border border-slate-200 bg-slate-50/70 p-3"
                      >
                        <div className="flex items-center justify-between">
                          <div>
                            <span className="text-xs font-extrabold text-slate-900">
                              {note.doctorName}
                            </span>
                            <span className="mr-1.5 text-[11px] text-sky-700">
                              ({note.specialty})
                            </span>
                          </div>
                          <span className="text-[10px] text-slate-500">
                            {formatFaTime(note.createdAt)}
                          </span>
                        </div>
                        <div className="mt-2 rounded-lg bg-white p-2.5 text-xs text-slate-800">
                          <span className="font-bold text-sky-800">تشخیص: </span>
                          {note.diagnosis}
                        </div>

                        {note.prescriptions.length > 0 && (
                          <div className="mt-2 space-y-1">
                            <div className="text-[11px] font-bold text-emerald-800">
                              نسخه الکترونیک تجویز شده:
                            </div>
                            {note.prescriptions.map((rx, idx) => (
                              <div
                                key={idx}
                                className="rounded-lg border border-emerald-200 bg-emerald-50/70 px-2.5 py-1.5 text-[11px] text-slate-800"
                              >
                                <span className="font-bold">{rx.drug}</span> (
                                {rx.dosage}) — {rx.instruction}
                              </div>
                            ))}
                          </div>
                        )}
                      </div>
                    ))}
                  </div>
                </div>
              )}

              {(patient.intakeDocuments?.length ?? 0) === 0 &&
                patient.paraclinicResults.length === 0 &&
                patient.clinicalNotes.length === 0 && (
                  <p className="rounded-xl border border-dashed border-slate-200 bg-white px-3 py-4 text-center text-xs text-slate-500">
                    هنوز مدرک، نتیجه پاراکلینیک یا تشخیصی برای امروز ثبت نشده است.
                  </p>
                )}
            </div>
          )}
        </div>

        {/* ================= BOTTOM NAVIGATION BAR (NO SIDEBAR!) ================= */}
        {!hideTabBar && (<nav
          aria-label={desktop ? "بخش‌های پرونده سلامتجو" : "نوار ناوبری پایین همراه سلامتجو"}
          className={desktop ? "patient-desktop-tabs order-first grid grid-cols-4 gap-2 border-b border-slate-200 bg-white px-2 py-2" : "fixed right-0 bottom-0 left-0 z-20 mx-auto grid max-w-[650px] grid-cols-4 border-t border-slate-200 bg-white/95 px-1.5 py-2 backdrop-blur-md"}
        >
          <button
            type="button"
            disabled={lockNonIntakeTabs}
            onClick={() => !lockNonIntakeTabs && setActiveTab("journey")}
            className={`flex flex-col items-center gap-1 rounded-xl py-1.5 text-[11px] font-bold transition ${
              activeTab === "journey"
                ? "bg-sky-50 text-sky-700"
                : lockNonIntakeTabs
                  ? "cursor-not-allowed text-slate-300"
                  : "text-slate-500 hover:text-slate-800"
            }`}
          >
            <HeartPulse className="h-5 w-5" />
            <span>مسیر امروز</span>
          </button>

          <button
            type="button"
            onClick={() => setActiveTab("intake")}
            className={`relative flex flex-col items-center gap-1 rounded-xl py-1.5 text-[11px] font-bold transition ${
              activeTab === "intake"
                ? "bg-sky-50 text-sky-700"
                : "text-slate-500 hover:text-slate-800"
            }`}
          >
            {!patient.intakeCompleted && (
              <span className="absolute top-1 right-4 h-2 w-2 rounded-full bg-amber-500" />
            )}
            <ClipboardList className="h-5 w-5" />
            <span>پرسشنامه</span>
          </button>

          <button
            type="button"
            disabled={lockNonIntakeTabs}
            onClick={() => !lockNonIntakeTabs && setActiveTab("wayfinding")}
            className={`relative flex flex-col items-center gap-1 rounded-xl py-1.5 text-[11px] font-bold transition ${
              activeTab === "wayfinding"
                ? "bg-sky-50 text-sky-700"
                : lockNonIntakeTabs
                  ? "cursor-not-allowed text-slate-300"
                  : "text-slate-500 hover:text-slate-800"
            }`}
          >
            {patient.autoOpenWayfinding && patient.intakeCompleted && (
              <span className="absolute top-1 right-4 h-2 w-2 animate-ping rounded-full bg-emerald-500" />
            )}
            <Compass className="h-5 w-5" />
            <span>نقشه کلینیک</span>
          </button>

          <button
            type="button"
            disabled={lockNonIntakeTabs}
            onClick={() => !lockNonIntakeTabs && setActiveTab("emr")}
            className={`flex flex-col items-center gap-1 rounded-xl py-1.5 text-[11px] font-bold transition ${
              activeTab === "emr"
                ? "bg-sky-50 text-sky-700"
                : lockNonIntakeTabs
                  ? "cursor-not-allowed text-slate-300"
                  : "text-slate-500 hover:text-slate-800"
            }`}
          >
            <FileText className="h-5 w-5" />
            <span>پرونده امروز</span>
          </button>
        </nav>)}
      </div>

      {/* QR — نمایش کد خود بیمار؛ سوییچ کیوسک هنوز وصل نشده */}
      {showQrScannerModal && (
        <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-900/60 p-4 backdrop-blur-xs">
          <div className="w-full max-w-md rounded-2xl border border-slate-200 bg-white p-5 shadow-2xl">
            <div className="flex items-center justify-between">
              <h3 className="text-sm font-extrabold text-slate-900">
                کد پذیرش شما
              </h3>
              <button
                type="button"
                onClick={() => setShowQrScannerModal(false)}
                className="rounded-lg px-2 py-1 text-xs text-slate-500 hover:bg-slate-100"
              >
                بستن
              </button>
            </div>

            <p className="mt-2 rounded-xl border border-amber-200 bg-amber-50 px-3 py-2 text-[11px] font-semibold text-amber-900">
              ورود/سوییچ بیمار با اسکن QR کیوسک هنوز به سامانه وصل نشده است.
            </p>

            <div className="mt-3 flex justify-center">
              <QrCodeVisual token={patient.qrToken} size={120} />
            </div>

            <form onSubmit={handleQrTokenLookup} className="mt-3 flex gap-2">
              <AppInput
                type="text"
                dir="ltr"
                value={qrInputToken}
                onChange={(e) => setQrInputToken(e.target.value)}
                placeholder="کد پذیرش"
                disabled
                className="flex-1 rounded-xl border border-slate-200 px-3 py-2 font-mono text-xs opacity-60"
              />
              <button
                type="submit"
                disabled
                className="rounded-xl bg-slate-300 px-4 py-2 text-xs font-bold text-slate-600"
              >
                وصل نشده
              </button>
            </form>
            {qrError && (
              <p className="mt-1.5 text-xs text-red-600">{qrError}</p>
            )}

            <div className="mt-4 border-t border-slate-100 pt-3">
              <div className="mb-2 text-xs font-bold text-slate-600">
                انتخاب پرونده سلامتجو:
              </div>
              <div className="max-h-52 space-y-1.5 overflow-y-auto">
                {snapshot.patients.map((p) => (
                  <button
                    key={p.id}
                    type="button"
                    onClick={() => {
                      onSelectPatient(p.id);
                      setShowQrScannerModal(false);
                    }}
                    className={`flex w-full items-center justify-between rounded-xl border px-3 py-2 text-right text-xs transition ${
                      p.id === patient.id
                        ? "border-sky-500 bg-sky-50 font-bold text-sky-900"
                        : "border-slate-200 bg-slate-50 hover:bg-slate-100"
                    }`}
                  >
                    <div>
                      <div className="font-bold">{p.fullName}</div>
                      <div className="text-[11px] text-slate-500">
                        {p.pathwayTitle}
                      </div>
                    </div>
                    <span
                      dir="ltr"
                      className="rounded-md bg-white px-2 py-0.5 font-mono text-[11px] text-sky-700"
                    >
                      {p.qrToken}
                    </span>
                  </button>
                ))}
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Printable & Downloadable Complete Today's EMR Modal */}
      {showPdfModal && (
        <PrintableEmrReport
          patient={patient}
          onClose={() => setShowPdfModal(false)}
        />
      )}
    </div>
  );
}

/*
 File: frontend/my/src/components/ClinicalFormFillPanel.tsx
 Description: پنل مشترک تکمیل فرم بالینی — صف، hydrate، draft/submit؛ حالت hub و chart
 Parent Dependencies: lib/api/clinical-forms, lib/clinical-form-engine, form-engine
 */

import React, {
  forwardRef,
  useCallback,
  useEffect,
  useImperativeHandle,
  useMemo,
  useRef,
  useState,
} from "react";
import { AppInput, AppTextarea } from "@/components/AppInput";
import { ClinicalOptionSearchSelect } from "@/components/ClinicalOptionSearchSelect";
import { CheckCircle2, Loader2, Minimize2, Users } from "lucide-react";
import type { FormAnswer, FormAnswerValue, FormDefinition, PatientFullDto } from "@/types/clinic";
import {
  closeClinicalVisit,
  ensureClinicalVisit,
  fetchClinicalFormQueue,
  fetchClinicalPeerResponses,
  hydrateClinicalForm,
  mapClinicalFormStructure,
  resolveOpenClinicalVisit,
  saveClinicalFormResponse,
  type ClinicalPeerResponseApi,
  type ClinicalQueueItemApi,
} from "@/lib/api/clinical-forms";
import {
  clinicalNumberQuickTips,
  filterFilledPeerAnswers,
  mergePrefillAnswers,
  resolveClinicalAutoFill,
  sortClinicalFormQueue,
  type ClinicalSessionContext,
} from "@/lib/clinical-form-engine";
import { buildContext, isItemVisible, upsertAnswer } from "@/lib/form-engine";
import { iranLocalDayOffset } from "@/lib/date-iso";
import { formatFaDate, toFaDigits } from "@/lib/persian";

function isClinicalAnswerFilled(ans: FormAnswer | undefined): boolean {
  if (!ans) return false;
  return Boolean(ans.valueCode?.trim() || ans.valueRaw?.trim());
}

function clinicalItemShellClass(filled: boolean): string {
  // پر: لبه سبز و زمینه ملایم؛ خالی: لبه کهربایی تا در یک نگاه پیدا باشد
  return filled
    ? "rounded-xl border border-[#9cc9b0] bg-[#f3faf6] px-2.5 py-2"
    : "rounded-xl border border-dashed border-amber-300 bg-amber-50/40 px-2.5 py-2";
}

export interface ClinicalFormFillPanelHandle {
  /** ذخیرهٔ Draft اگر dirty؛ true = موفق یا نیازی نبود */
  flushDraft: () => Promise<boolean>;
  openForm: (formId: string) => Promise<void>;
  isDirty: () => boolean;
}

export interface ClinicalFormFillPanelProps {
  clinicId: string;
  patient: PatientFullDto;
  /** hub = ویزیت کامل؛ chart = فقط صف+ویرایشگر روی پرونده */
  layout: "hub" | "chart";
  showPeers?: boolean;
  showVisitControls?: boolean;
  /** پزشک لاگین / نام مرکز برای autofill متا */
  actorFullName?: string;
  clinicName?: string;
  /** باز کردن خودکار یک فرم (مثلاً restore از داک) */
  initialFormId?: string | null;
  onDirtyChange?: (dirty: boolean) => void;
  onActiveMetaChange?: (meta: {
    formId: string | null;
    title: string;
    visitClosed: boolean;
  }) => void;
  onSubmitted?: () => void;
  /** درخواست مینیمایز از والد (فقط chart) — والد flush را صدا می‌زند */
  onRequestMinimize?: () => void;
}

function ynLabel(code: string | null | undefined, raw: string | undefined): string {
  if (code === "yes") return "بله";
  if (code === "no") return "خیر";
  if (code === "unknown") return "نمی‌دانم";
  return raw?.trim() || "—";
}

export const ClinicalFormFillPanel = forwardRef<
  ClinicalFormFillPanelHandle,
  ClinicalFormFillPanelProps
>(function ClinicalFormFillPanel(
  {
    clinicId,
    patient,
    layout,
    showPeers,
    showVisitControls,
    actorFullName = "",
    clinicName = "",
    initialFormId = null,
    onDirtyChange,
    onActiveMetaChange,
    onSubmitted,
    onRequestMinimize,
  },
  ref
) {
  const patientId = patient.serverId ?? "";
  const peersEnabled = showPeers ?? layout === "hub";
  const visitControlsEnabled = showVisitControls ?? layout === "hub";
  const sessionCtx: ClinicalSessionContext = useMemo(() => {
    const todayIso = iranLocalDayOffset(0);
    return {
      actorFullName: actorFullName.trim(),
      clinicName: clinicName.trim(),
      todayIso,
      todayFa: formatFaDate(todayIso),
    };
  }, [actorFullName, clinicName]);

  const [visitId, setVisitId] = useState("");
  const [queue, setQueue] = useState<ClinicalQueueItemApi[]>([]);
  const [activeFormId, setActiveFormId] = useState<string | null>(null);
  const [formDef, setFormDef] = useState<FormDefinition | null>(null);
  const [answers, setAnswers] = useState<FormAnswer[]>([]);
  const [visibleCodes, setVisibleCodes] = useState<Set<string>>(new Set());
  const [peers, setPeers] = useState<ClinicalPeerResponseApi[]>([]);
  const [notice, setNotice] = useState("");
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [audienceReject, setAudienceReject] = useState<string | null>(null);
  const [visitClosed, setVisitClosed] = useState(false);
  // UC-SPC-19 — نمایش عمدی آیتم‌های مخفی مخاطب برای همین پاسخ ویزیت
  const [includeAudienceHidden, setIncludeAudienceHidden] = useState(false);
  const [dirty, setDirty] = useState(false);

  const dirtyRef = useRef(false);
  const answersRef = useRef(answers);
  const metaRef = useRef({
    formDef,
    visitId,
    patientId,
    activeFormId,
    visibleCodes,
    includeAudienceHidden,
  });

  useEffect(() => {
    answersRef.current = answers;
  }, [answers]);

  useEffect(() => {
    metaRef.current = {
      formDef,
      visitId,
      patientId,
      activeFormId,
      visibleCodes,
      includeAudienceHidden,
    };
  }, [formDef, visitId, patientId, activeFormId, visibleCodes, includeAudienceHidden]);

  const markDirty = useCallback(
    (next: boolean) => {
      dirtyRef.current = next;
      setDirty(next);
      onDirtyChange?.(next);
    },
    [onDirtyChange]
  );

  const sortedQueue = useMemo(
    () =>
      sortClinicalFormQueue(
        queue.map((q) => ({
          formId: q.formId,
          code: q.code,
          title: q.title,
          priorityRank: q.priorityRank,
          audienceMatch: q.audienceMatch,
          specialtyMatch: Boolean(q.specialtyMatch),
          myResponseStatus: q.myResponseStatus,
        }))
      ),
    [queue]
  );

  const loadSeqRef = useRef(0);

  const loadVisitAndQueue = useCallback(async () => {
    if (!clinicId || !patientId) return;
    const seq = ++loadSeqRef.current;
    setError("");
    setBusy(true);
    try {
      // یک مسیر resolve تا مسابقهٔ Strict Mode به ۵۰۰ و قفل UI نرسد
      const visit = await resolveOpenClinicalVisit(clinicId, patientId);
      if (seq !== loadSeqRef.current) return;
      setVisitId(visit.id);
      setVisitClosed(Boolean(visit.closedAt));
      const q = await fetchClinicalFormQueue(clinicId, patientId, visit.id);
      if (seq !== loadSeqRef.current) return;
      setQueue(q);
      if (peersEnabled) {
        const peerRows = await fetchClinicalPeerResponses(patientId, visit.id);
        if (seq !== loadSeqRef.current) return;
        setPeers(peerRows);
      } else {
        setPeers([]);
      }
    } catch (e) {
      if (seq !== loadSeqRef.current) return;
      setError(e instanceof Error ? e.message : "بارگذاری ویزیت یا صف ناموفق بود.");
    } finally {
      if (seq === loadSeqRef.current) setBusy(false);
    }
  }, [clinicId, patientId, peersEnabled]);

  useEffect(() => {
    void loadVisitAndQueue();
  }, [loadVisitAndQueue]);

  const openForm = useCallback(
    async (formId: string) => {
      if (!visitId || !patientId) return;
      setBusy(true);
      setNotice("");
      setActiveFormId(formId);
      try {
        const hydrated = await hydrateClinicalForm(formId, patientId, visitId);
        const def = mapClinicalFormStructure(hydrated.form);
        setFormDef(def);
        setAudienceReject(hydrated.audienceRejectReason ?? null);
        setIncludeAudienceHidden(Boolean(hydrated.includeAudienceHidden));
        setVisibleCodes(new Set(hydrated.visibleItemCodes ?? []));
        const own = hydrated.myResponse?.answers?.map((a) => ({
          itemCode: a.itemCode,
          valueCode: (a.valueCode as FormAnswerValue) ?? null,
          valueRaw: a.valueRaw ?? "",
          notes: a.notes ?? "",
          skippedByRule: Boolean(a.skippedByRule),
        }));
        // autofill هویت + متا نشست (تاریخ/پزشک/مرکز/قالب) — بدون تایپ پزشک
        const merged = mergePrefillAnswers(own, hydrated.prefillAnswers);
        const withAuto = [...merged];
        for (const item of def.items) {
          const auto = resolveClinicalAutoFill(item, patient, sessionCtx);
          if (!auto?.valueRaw) continue;
          const idx = withAuto.findIndex((a) => a.itemCode === item.code);
          if (idx >= 0) {
            if (!withAuto[idx].valueRaw?.trim() && !withAuto[idx].valueCode) {
              withAuto[idx] = { ...withAuto[idx], valueRaw: auto.valueRaw, valueCode: null };
            }
          } else {
            withAuto.push({
              itemCode: item.code,
              valueCode: null,
              valueRaw: auto.valueRaw,
              notes: "",
            });
          }
        }
        setAnswers(withAuto);
        markDirty(false);
        onActiveMetaChange?.({
          formId,
          title: def.title,
          visitClosed: Boolean(hydrated.visit?.closedAt) || visitClosed,
        });
      } catch (e) {
        setNotice(e instanceof Error ? e.message : "بارگذاری فرم ناموفق بود.");
        setActiveFormId(null);
        setFormDef(null);
        onActiveMetaChange?.({ formId: null, title: "", visitClosed });
      } finally {
        setBusy(false);
      }
    },
    [visitId, patientId, patient, sessionCtx, markDirty, onActiveMetaChange, visitClosed]
  );

  // restore از داک / باز کردن از خلاصه — فقط اگر همان فرم هنوز active نیست
  useEffect(() => {
    if (!initialFormId || !visitId || visitClosed) return;
    if (activeFormId === initialFormId) return;
    void openForm(initialFormId);
    // عمداً activeFormId در deps نیست تا openForm دستی صف دوباره تریگر نشود
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [initialFormId, visitId, visitClosed]);

  const persist = useCallback(
    async (submit: boolean, overrideFlag?: boolean): Promise<boolean> => {
      const m = metaRef.current;
      if (!m.formDef || !m.visitId || !m.patientId || !m.activeFormId) return false;
      setBusy(true);
      try {
        const hiddenOn = overrideFlag ?? m.includeAudienceHidden;
        const payload = answersRef.current
          .filter((a) => hiddenOn || m.visibleCodes.has(a.itemCode))
          .map((a) => ({
            itemCode: a.itemCode,
            valueCode: a.valueCode,
            valueRaw: a.valueRaw || null,
            notes: a.notes || null,
            skippedByRule: Boolean(a.skippedByRule),
          }));
        await saveClinicalFormResponse({
          patientId: m.patientId,
          formId: m.activeFormId,
          visitId: m.visitId,
          status: submit ? "Submitted" : "Draft",
          answers: payload,
          includeAudienceHidden: hiddenOn,
        });
        setIncludeAudienceHidden(hiddenOn);
        setNotice(submit ? "فرم ارسال شد." : "پیش‌نویس ذخیره شد.");
        markDirty(false);
        await loadVisitAndQueue();
        if (overrideFlag !== undefined) await openForm(m.activeFormId);
        if (submit) onSubmitted?.();
        return true;
      } catch (e) {
        setNotice(e instanceof Error ? e.message : "ذخیره پاسخ ناموفق بود.");
        return false;
      } finally {
        setBusy(false);
      }
    },
    [loadVisitAndQueue, markDirty, openForm, onSubmitted]
  );

  useImperativeHandle(
    ref,
    () => ({
      flushDraft: async () => {
        if (!dirtyRef.current) return true;
        if (visitClosed) return false;
        return persist(false);
      },
      openForm,
      isDirty: () => dirtyRef.current,
    }),
    [openForm, persist, visitClosed]
  );

  // قبل از ترک صفحه اگر dirty — هشدار مرورگر
  useEffect(() => {
    if (layout !== "chart") return;
    const onBeforeUnload = (e: BeforeUnloadEvent) => {
      if (!dirtyRef.current) return;
      e.preventDefault();
      e.returnValue = "";
    };
    window.addEventListener("beforeunload", onBeforeUnload);
    return () => window.removeEventListener("beforeunload", onBeforeUnload);
  }, [layout]);

  const ctx = useMemo(() => {
    if (!formDef) {
      return {
        gender: patient.gender,
        age: patient.age ?? 0,
        maritalStatus: patient.maritalStatus ?? "",
      };
    }
    return buildContext(patient, answers, formDef);
  }, [patient, answers, formDef]);

  if (!patientId) {
    return (
      <div className="rounded-2xl border border-amber-200 bg-amber-50 p-6 text-xs text-amber-900">
        این پرونده هنوز در سرور ثبت نشده است؛ ابتدا پذیرش یا ثبت پرونده را کامل کنید.
      </div>
    );
  }

  const closeVisit = async () => {
    if (!visitId || visitClosed) return;
    setBusy(true);
    setError("");
    try {
      await closeClinicalVisit(visitId);
      setVisitClosed(true);
      setNotice("جلسه ویزیت بسته شد. برای ادامه، «شروع ویزیت جدید» را بزنید.");
      setActiveFormId(null);
      setFormDef(null);
      markDirty(false);
      onActiveMetaChange?.({ formId: null, title: "", visitClosed: true });
    } catch (e) {
      setError(e instanceof Error ? e.message : "بستن ویزیت ناموفق بود.");
    } finally {
      setBusy(false);
    }
  };

  const startNewVisit = async () => {
    if (!clinicId || !patientId) return;
    setBusy(true);
    setError("");
    try {
      const visit = await ensureClinicalVisit(clinicId, patientId);
      setVisitId(visit.id);
      setVisitClosed(Boolean(visit.closedAt));
      setNotice("ویزیت جدید باز شد.");
      await loadVisitAndQueue();
    } catch (e) {
      setError(e instanceof Error ? e.message : "شروع ویزیت جدید ناموفق بود.");
    } finally {
      setBusy(false);
    }
  };

  const patchAnswer = (code: string, patch: Partial<FormAnswer>) => {
    setAnswers((prev) => {
      const existing = prev.find((a) => a.itemCode === code);
      const next: FormAnswer = {
        itemCode: code,
        valueCode: patch.valueCode ?? existing?.valueCode ?? null,
        valueRaw: patch.valueRaw ?? existing?.valueRaw ?? "",
        notes: patch.notes ?? existing?.notes ?? "",
        skippedByRule: patch.skippedByRule ?? existing?.skippedByRule,
      };
      return upsertAnswer(prev, next);
    });
    markDirty(true);
  };

  const statusFa = (raw?: string | null) => {
    const s = (raw ?? "").toLowerCase();
    if (s === "draft") return "پیش‌نویس";
    if (s === "submitted") return "ارسال‌شده";
    return raw || "";
  };

  const visibleItems = useMemo(() => {
    if (!formDef) return [];
    return formDef.items
      .filter((i) => visibleCodes.size === 0 || visibleCodes.has(i.code))
      .filter((i) => includeAudienceHidden || isItemVisible(i, ctx));
  }, [formDef, visibleCodes, includeAudienceHidden, ctx]);

  // فقط وقتی واقعاً آیتمی برای این مخاطب مخفی است دکمه دیده شود
  const hasAudienceHiddenItems = useMemo(() => {
    if (!formDef) return false;
    return formDef.items
      .filter((i) => visibleCodes.size === 0 || visibleCodes.has(i.code))
      .some((i) => !isItemVisible(i, ctx));
  }, [formDef, visibleCodes, ctx]);

  const autoMetaRows = useMemo(() => {
    const rows: { code: string; label: string; value: string; source: string }[] = [];
    for (const item of visibleItems) {
      const auto = resolveClinicalAutoFill(item, patient, sessionCtx);
      if (!auto?.locked) continue;
      const ans = answers.find((a) => a.itemCode === item.code);
      const raw = (ans?.valueRaw?.trim() || auto.valueRaw || "").trim();
      const shown =
        auto.sourceLabel === "امروز" && raw === sessionCtx.todayIso ? sessionCtx.todayFa : raw;
      rows.push({
        code: item.code,
        label: item.labelFa,
        value: shown || "—",
        source: auto.sourceLabel,
      });
    }
    return rows;
  }, [visibleItems, answers, patient, sessionCtx]);

  const formBody =
    formDef && activeFormId && !visitClosed ? (
      <div className="space-y-3">
        <header className="flex flex-wrap items-center justify-between gap-2 border-b border-[#e5ebe7] pb-2">
          <h2 className="min-w-0 text-base font-semibold text-[#2d4638] md:text-lg">{formDef.title}</h2>
          {dirty ? (
            <span className="rounded-md bg-amber-50 px-2 py-0.5 text-[10px] font-semibold text-amber-900">
              ذخیره‌نشده
            </span>
          ) : (
            <span className="rounded-md bg-[#eef6f1] px-2 py-0.5 text-[10px] font-semibold text-[#2d7352]">
              هم‌تراز سرور
            </span>
          )}
        </header>
        {audienceReject && (
          <p className="rounded-lg bg-amber-50 px-3 py-1.5 text-[11px] text-amber-900">{audienceReject}</p>
        )}

        {/* متاهای خودکار فشرده — نه کارت جدا برای هر فیلد */}
        {autoMetaRows.length > 0 && (
          <div className="rounded-xl border border-[#dce6e0] bg-[#f3f7f4] px-3 py-2">
            <p className="mb-1.5 text-[10px] font-semibold text-[#6e7c74]">اطلاعات خودکار</p>
            <dl className="grid gap-x-4 gap-y-1 sm:grid-cols-2">
              {autoMetaRows.map((row) => (
                <div key={row.code} className="flex min-w-0 items-baseline justify-between gap-2 text-[11px]">
                  <dt className="shrink-0 text-[#6e7c74]">{row.label}</dt>
                  <dd className="truncate font-semibold text-[#2d4638]" title={row.value}>
                    {row.value}
                  </dd>
                </div>
              ))}
            </dl>
          </div>
        )}

        {formDef.sections
          .sort((a, b) => a.sortOrder - b.sortOrder)
          .map((sec) => {
            const items = visibleItems
              .filter((i) => i.sectionId === sec.id)
              .sort((a, b) => a.sortOrder - b.sortOrder)
              // فیلدهای قفل‌شده در نوار خودکار بالا هستند
              .filter((i) => !resolveClinicalAutoFill(i, patient, sessionCtx)?.locked);
            if (!items.length) return null;
            const filledCount = items.filter((i) =>
              isClinicalAnswerFilled(answers.find((a) => a.itemCode === i.code))
            ).length;
            return (
              <section key={sec.id} className="space-y-1.5">
                <div className="flex items-center justify-between gap-2">
                  <h3 className="text-xs font-semibold text-[#3d5748]">{sec.title}</h3>
                  <span className="text-[10px] tabular-nums text-[#6e7c74]">
                    {toFaDigits(filledCount)}/{toFaDigits(items.length)}
                  </span>
                </div>
                <ClinicalFormItemsEditor items={items} answers={answers} onPatch={patchAnswer} />
              </section>
            );
          })}

        {/* قبل از ارسال — فقط اگر واقعاً بخشی برای این مخاطب مخفی باشد */}
        {(hasAudienceHiddenItems || includeAudienceHidden) && (
          <div className="border-t border-dashed border-[#e5ebe7] pt-3">
            <button
              type="button"
              disabled={busy}
              className={`w-full min-h-10 rounded-xl px-3 py-2 text-[11px] font-semibold sm:w-auto ${
                includeAudienceHidden
                  ? "bg-amber-600 text-white"
                  : "border border-[#e0e7e2] bg-white text-[#4a5c52]"
              }`}
              onClick={() => void persist(false, !includeAudienceHidden)}
            >
              {includeAudienceHidden
                ? "بخش‌های مخفی مخاطب نمایان است"
                : "نمایش بخش‌های مخفی برای این ویزیت"}
            </button>
          </div>
        )}

        {/* ارسال فقط بعد از فرم (+ بخش مخفی در صورت وجود) */}
        <div className="sticky bottom-0 z-10 -mx-1 border-t border-[#e5ebe7] bg-white/95 px-1 pt-2 pb-[max(0.5rem,env(safe-area-inset-bottom))] backdrop-blur-md">
          <div className="flex flex-wrap gap-2">
            <button
              type="button"
              disabled={busy}
              className="primary-button min-h-11 flex-1 justify-center text-sm sm:flex-none"
              onClick={() => void persist(true)}
            >
              <CheckCircle2 className="h-4 w-4" />
              ارسال نهایی
            </button>
            <button
              type="button"
              disabled={busy}
              className="secondary-button min-h-11 flex-1 justify-center text-sm sm:flex-none"
              onClick={() => void persist(false)}
            >
              ذخیره پیش‌نویس
            </button>
            {layout === "chart" && onRequestMinimize && (
              <button
                type="button"
                disabled={busy}
                className="secondary-button min-h-11 flex-1 justify-center text-sm sm:flex-none"
                onClick={() => onRequestMinimize()}
              >
                <Minimize2 className="h-4 w-4" />
                پرونده را ببین
              </button>
            )}
          </div>
        </div>
      </div>
    ) : (
      <div className="flex min-h-[220px] flex-col items-center justify-center rounded-2xl border border-dashed border-[#d5e0d9] bg-[#f7faf8] px-6 py-10 text-center">
        <p className="text-sm font-semibold text-[#3d5748]">یک فرم از فهرست کنار انتخاب کنید</p>
        <p className="mt-2 max-w-sm text-xs leading-relaxed text-[#6e7c74]">
          فقط همان فرم در این فضا باز می‌شود تا حواس‌پرتی کمتر باشد. با «پرونده را ببین» خلاصه و گزارش
          برمی‌گردد.
        </p>
      </div>
    );

  return (
    <div className={`space-y-5 ${layout === "chart" ? "clinical-fill-chart" : ""}`}>
      {visitControlsEnabled && (
        <ClinicalVisitBanner
          patient={patient}
          visitId={visitId}
          busy={busy}
          visitClosed={visitClosed}
          onRefresh={() => void loadVisitAndQueue()}
          onClose={() => void closeVisit()}
          onStartNew={() => void startNewVisit()}
        />
      )}

      {layout === "chart" && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl bg-[#f3f7f4] px-4 py-3">
          <p className="text-xs leading-relaxed text-[#4a5c52]">
            ویزیت {visitClosed ? "بسته" : "باز"}
            {busy ? " · در حال بارگذاری…" : ""}
          </p>
          {onRequestMinimize && activeFormId && !visitClosed && (
            <button
              type="button"
              disabled={busy}
              className="secondary-button inline-flex min-h-10 items-center gap-1.5 text-xs"
              onClick={() => onRequestMinimize()}
            >
              <Minimize2 className="h-3.5 w-3.5" />
              پرونده را ببین
            </button>
          )}
        </div>
      )}

      {error && (
        <div className="rounded-xl border border-rose-200 bg-rose-50 px-4 py-3 text-sm text-rose-800">
          {error}
        </div>
      )}
      {notice && (
        <div className="rounded-xl border border-emerald-200 bg-emerald-50 px-4 py-3 text-sm font-semibold text-emerald-900">
          {notice}
        </div>
      )}

      {visitClosed && (
        <div className="rounded-xl border border-slate-200 bg-slate-50 px-4 py-3 text-sm text-slate-700">
          این جلسه بسته است؛ برای نوشتن پاسخ، ویزیت جدید را از «فرم‌های بالینی و ویزیت» شروع کنید.
        </div>
      )}

      {/* تبلت/دسکتاپ: فهرست فرم + بوم تکمیل — min-w-0 تا از کارت بیرون نزند */}
      <div className="grid min-w-0 gap-5 lg:grid-cols-[minmax(0,280px)_minmax(0,1fr)] lg:items-start">
        <ClinicalQueuePanel
          queue={sortedQueue}
          rawQueue={queue}
          activeFormId={activeFormId}
          statusFa={statusFa}
          compact={layout === "chart"}
          onOpen={(id: string) => void openForm(id)}
        />
        <div
          className={`min-w-0 rounded-2xl border border-[#e5ebe7] bg-white ${
            layout === "chart" ? "p-3 md:p-4" : "p-4 md:p-6"
          }`}
        >
          {formBody}
        </div>
      </div>

      {peersEnabled && (
        <PeerResponsesPanel peers={peers} onUseTemplate={(formId: string) => void openForm(formId)} />
      )}
    </div>
  );
});

function ClinicalVisitBanner({
  patient,
  visitId,
  busy,
  visitClosed,
  onRefresh,
  onClose,
  onStartNew,
}: {
  patient: PatientFullDto;
  visitId: string;
  busy: boolean;
  visitClosed: boolean;
  onRefresh: () => void;
  onClose: () => void;
  onStartNew: () => void;
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-teal-100 bg-teal-50/50 p-4">
      <div>
        <p className="text-sm font-extrabold text-slate-900">{patient.fullName}</p>
        <p className="text-[11px] text-slate-600">
          جلسه ویزیت: {visitId ? visitId.slice(0, 8) : "—"}
          {visitClosed ? " · بسته" : " · باز"}
        </p>
      </div>
      <div className="flex flex-wrap gap-2">
        <button type="button" disabled={busy} onClick={onRefresh} className="secondary-button text-xs">
          {busy ? <Loader2 className="inline h-3 w-3 animate-spin" /> : null}
          تازه‌سازی صف
        </button>
        {!visitClosed ? (
          <button
            type="button"
            disabled={busy || !visitId}
            onClick={onClose}
            className="secondary-button text-xs text-rose-700"
          >
            اتمام ویزیت
          </button>
        ) : (
          <button type="button" disabled={busy} onClick={onStartNew} className="primary-button text-xs">
            شروع ویزیت جدید
          </button>
        )}
      </div>
    </div>
  );
}

function ClinicalQueuePanel({
  queue,
  rawQueue,
  activeFormId,
  onOpen,
  statusFa,
  compact,
}: {
  queue: ReturnType<typeof sortClinicalFormQueue>;
  rawQueue: ClinicalQueueItemApi[];
  activeFormId: string | null;
  onOpen: (formId: string) => void;
  statusFa: (raw?: string | null) => string;
  compact?: boolean;
}) {
  const statusById = new Map(rawQueue.map((q) => [q.formId, q]));
  return (
    <aside
      className={`min-w-0 overflow-hidden rounded-2xl border border-[#e5ebe7] bg-[#f7faf8] p-3 md:p-4 ${
        compact ? "lg:sticky lg:top-24" : ""
      }`}
    >
      <h2 className="px-1 text-sm font-semibold text-[#3d5748]">فرم‌های این ویزیت</h2>
      <p className="mt-1 px-1 text-[11px] leading-relaxed text-[#6e7c74]">
        یکی را بزنید؛ بقیه کنار می‌مانند.
      </p>
      {/* افقی اسکرول روی موبایل/تبلت باریک؛ ستونی روی lg — بدون ring بیرون‌زده */}
      <ul className="mt-3 flex max-w-full gap-2 overflow-x-auto overscroll-x-contain pb-1 lg:flex-col lg:overflow-x-visible lg:pb-0">
        {queue.map((row) => {
          const meta = statusById.get(row.formId);
          const active = activeFormId === row.formId;
          const st = statusFa(meta?.myResponseStatus);
          return (
            <li key={row.formId} className="w-[min(200px,100%)] shrink-0 lg:w-full lg:min-w-0">
              <button
                type="button"
                onClick={() => onOpen(row.formId)}
                className={`flex min-h-14 w-full max-w-full flex-col items-stretch gap-1 rounded-xl border px-3 py-2.5 text-right transition ${
                  active
                    ? "border-[#287957] bg-white shadow-sm ring-1 ring-inset ring-[#287957]/35"
                    : "border-transparent bg-white/70 hover:border-[#bfd9c8] hover:bg-white"
                }`}
              >
                <span className="break-words text-sm font-semibold leading-snug text-[#2d4638]">
                  {row.title}
                </span>
                <span className="flex flex-wrap items-center gap-1.5 text-[10px] text-[#6e7c74]">
                  {row.specialtyMatch && (
                    <span className="rounded-md bg-[#eef6f1] px-1.5 py-0.5 font-semibold text-[#2d7352]">
                      تخصص شما
                    </span>
                  )}
                  {!row.audienceMatch && (
                    <span className="rounded-md bg-amber-50 px-1.5 py-0.5 font-semibold text-amber-800">
                      خارج مخاطب
                    </span>
                  )}
                  {st ? (
                    <span className="font-medium">{st}</span>
                  ) : (
                    <span>اولویت {toFaDigits(row.priorityRank)}</span>
                  )}
                </span>
              </button>
            </li>
          );
        })}
        {!queue.length && (
          <li className="px-1 py-4 text-xs text-[#6e7c74]">فرم منتشرشده‌ای در صف نیست.</li>
        )}
      </ul>
    </aside>
  );
}

/** ورودی فشرده — لبه پررنگ برای دیده شدن روی کارت */
const clinicalFieldClass =
  "app-input mt-1.5 min-h-10 w-full border border-[#c5d4cb] bg-white text-sm placeholder:text-[#9aab9f]";

const clinicalTextareaClass =
  "app-input mt-1.5 min-h-[4rem] w-full resize-y border border-[#c5d4cb] bg-white text-sm placeholder:text-[#9aab9f]";

function ClinicalFormItemsEditor({
  items,
  answers,
  onPatch,
}: {
  items: FormDefinition["items"];
  answers: FormAnswer[];
  onPatch: (code: string, patch: Partial<FormAnswer>) => void;
}) {
  return (
    <div className="space-y-1.5">
      {items.map((item) => {
        const ans = answers.find((a) => a.itemCode === item.code);
        const value = ans?.valueCode ?? null;
        const fieldId = `clinical-field-${item.code}`;
        const filled = isClinicalAnswerFilled(ans);
        const shell = clinicalItemShellClass(filled);

        if (item.inputType === "yn_unk") {
          return (
            <div key={item.id} className={shell}>
              <div className="flex items-center justify-between gap-2">
                <p className="text-xs font-semibold text-[#2d4638]">
                  {item.labelFa}
                  {item.required ? <span className="mr-1 text-rose-600">*</span> : null}
                </p>
                {filled ? (
                  <span className="text-[10px] font-semibold text-[#2d7352]">پر شده</span>
                ) : (
                  <span className="text-[10px] font-semibold text-amber-800">خالی</span>
                )}
              </div>
              <div className="mt-1.5 grid grid-cols-3 gap-1.5" role="group" aria-label={item.labelFa}>
                {(["yes", "no", "unknown"] as const).map((v) => (
                  <button
                    key={v}
                    type="button"
                    onClick={() => onPatch(item.code, { valueCode: v, valueRaw: "" })}
                    className={`min-h-9 rounded-lg border text-xs font-semibold ${
                      value === v
                        ? "border-[#287957] bg-[#eef6f1] text-[#1e6548]"
                        : "border-[#c5d4cb] bg-white text-[#4a5c52]"
                    }`}
                  >
                    {v === "yes" ? "بله" : v === "no" ? "خیر" : "نمی‌دانم"}
                  </button>
                ))}
              </div>
              {item.notesPolicy !== "never" && (
                <details className="mt-1.5">
                  <summary className="cursor-pointer text-[10px] font-medium text-[#6e7c74]">
                    یادداشت
                  </summary>
                  <AppTextarea
                    id={`${fieldId}-notes`}
                    rows={2}
                    value={ans?.notes ?? ""}
                    onChange={(e) => onPatch(item.code, { notes: e.target.value })}
                    placeholder="فقط در صورت نیاز…"
                    className={clinicalTextareaClass}
                  />
                </details>
              )}
            </div>
          );
        }

        if (item.inputType === "select" && item.selectOptions?.length) {
          // فهرست بلند (مثل یافته اصلی): کمبوی جستجو؛ کوتاه: دکمه‌های لمسی
          if (item.selectOptions.length > 4) {
            return (
              <ClinicalOptionSearchSelect
                key={item.id}
                id={fieldId}
                label={item.labelFa}
                options={item.selectOptions}
                value={ans?.valueRaw ?? ""}
                required={item.required}
                filled={filled}
                placeholder="جستجو و انتخاب…"
                onChange={(next) => onPatch(item.code, { valueRaw: next, valueCode: null })}
              />
            );
          }
          return (
            <div key={item.id} className={shell}>
              <div className="flex items-center justify-between gap-2">
                <label htmlFor={fieldId} className="text-xs font-semibold text-[#2d4638]">
                  {item.labelFa}
                  {item.required ? <span className="mr-1 text-rose-600">*</span> : null}
                </label>
                {filled ? (
                  <span className="text-[10px] font-semibold text-[#2d7352]">پر شده</span>
                ) : (
                  <span className="text-[10px] font-semibold text-amber-800">خالی</span>
                )}
              </div>
              <div className="mt-1.5 flex flex-wrap gap-1.5">
                {item.selectOptions.map((opt) => {
                  const selected = (ans?.valueRaw ?? "") === opt;
                  return (
                    <button
                      key={opt}
                      type="button"
                      onClick={() => onPatch(item.code, { valueRaw: opt, valueCode: null })}
                      className={`min-h-9 rounded-lg border px-2.5 text-xs font-semibold ${
                        selected
                          ? "border-[#287957] bg-[#eef6f1] text-[#1e6548]"
                          : "border-[#c5d4cb] bg-white text-[#4a5c52]"
                      }`}
                    >
                      {opt}
                    </button>
                  );
                })}
              </div>
            </div>
          );
        }

        if (item.inputType === "textarea") {
          return (
            <div key={item.id} className={shell}>
              <div className="flex items-center justify-between gap-2">
                <label htmlFor={fieldId} className="text-xs font-semibold text-[#2d4638]">
                  {item.labelFa}
                  {item.required ? <span className="mr-1 text-rose-600">*</span> : null}
                </label>
                {filled ? (
                  <span className="text-[10px] font-semibold text-[#2d7352]">پر شده</span>
                ) : (
                  <span className="text-[10px] font-semibold text-amber-800">خالی</span>
                )}
              </div>
              <AppTextarea
                id={fieldId}
                rows={2}
                value={ans?.valueRaw ?? ""}
                onChange={(e) => onPatch(item.code, { valueRaw: e.target.value, valueCode: null })}
                placeholder="در صورت نیاز…"
                className={clinicalTextareaClass}
              />
            </div>
          );
        }

        const htmlType = item.inputType === "number" ? "number" : "text";
        const tips = item.inputType === "number" ? clinicalNumberQuickTips(item) : [];
        return (
          <div key={item.id} className={shell}>
            <div className="flex items-center justify-between gap-2">
              <label htmlFor={fieldId} className="text-xs font-semibold text-[#2d4638]">
                {item.labelFa}
                {item.required ? <span className="mr-1 text-rose-600">*</span> : null}
              </label>
              {filled ? (
                <span className="text-[10px] font-semibold text-[#2d7352]">پر شده</span>
              ) : (
                <span className="text-[10px] font-semibold text-amber-800">خالی</span>
              )}
            </div>
            {tips.length > 0 && (
              <div className="mt-1.5 flex flex-wrap gap-1" role="group" aria-label="مقادیر تیپیک">
                {tips.map((tip) => {
                  const selected = (ans?.valueRaw ?? "") === tip;
                  return (
                    <button
                      key={tip}
                      type="button"
                      onClick={() => onPatch(item.code, { valueRaw: tip, valueCode: null })}
                      className={`min-h-8 min-w-10 rounded-lg border px-2 text-xs font-bold tabular-nums ${
                        selected
                          ? "border-[#287957] bg-[#eef6f1] text-[#1e6548]"
                          : "border-[#c5d4cb] bg-white text-[#4a5c52]"
                      }`}
                    >
                      {toFaDigits(tip)}
                    </button>
                  );
                })}
              </div>
            )}
            <AppInput
              id={fieldId}
              type={htmlType}
              value={ans?.valueRaw ?? ""}
              onChange={(e) => onPatch(item.code, { valueRaw: e.target.value, valueCode: null })}
              placeholder={item.inputType === "number" ? (tips.length ? "یا عدد…" : "عدد…") : "مقدار…"}
              className={clinicalFieldClass}
            />
          </div>
        );
      })}
    </div>
  );
}

function PeerResponsesPanel({
  peers,
  onUseTemplate,
}: {
  peers: ClinicalPeerResponseApi[];
  onUseTemplate: (formId: string) => void;
}) {
  if (!peers.length) return null;
  return (
    <section className="rounded-2xl border border-slate-200 bg-slate-50 p-4">
      <h2 className="flex items-center gap-2 text-sm font-extrabold text-slate-900">
        <Users className="h-4 w-4 text-slate-600" />
        پاسخ‌های هم‌تیم (فقط خواندنی)
      </h2>
      <PeerResponseList peers={peers} onUseTemplate={onUseTemplate} />
    </section>
  );
}

function PeerResponseList({
  peers,
  onUseTemplate,
}: {
  peers: ClinicalPeerResponseApi[];
  onUseTemplate: (formId: string) => void;
}) {
  return (
    <div className="mt-3 space-y-4">
      {peers.map((p) => (
        <article key={p.responseId} className="rounded-xl border border-white bg-white p-3">
          <PeerResponseHeader p={p} onUseTemplate={onUseTemplate} />
          {p.sections.map((sec) => {
            // فقط پاسخ‌های پر در UI هم‌تیم — هم‌تراز فیلتر سرور
            const filled = filterFilledPeerAnswers(sec.filledAnswers);
            if (!filled.length) return null;
            return (
              <div key={sec.sectionCode} className="mt-2 border-t border-slate-100 pt-2">
                <p className="text-[11px] font-bold text-slate-700">{sec.sectionTitle}</p>
                <ul className="mt-1 space-y-1 text-[11px] text-slate-600">
                  {filled.map((a) => (
                    <li key={a.itemCode}>
                      <span className="font-mono text-[10px] text-slate-400">{a.itemCode}</span>:{" "}
                      {ynLabel(a.valueCode, a.valueRaw ?? undefined)}
                      {a.notes ? ` — ${a.notes}` : ""}
                    </li>
                  ))}
                </ul>
              </div>
            );
          })}
        </article>
      ))}
    </div>
  );
}

function PeerResponseHeader({
  p,
  onUseTemplate,
}: {
  p: ClinicalPeerResponseApi;
  onUseTemplate: (formId: string) => void;
}) {
  return (
    <div className="flex flex-wrap items-center justify-between gap-2">
      <div>
        <p className="text-xs font-bold text-slate-900">{p.formTitle}</p>
        <p className="text-[10px] text-slate-500">{p.formCode}</p>
      </div>
      <button type="button" className="secondary-button text-[10px]" onClick={() => onUseTemplate(p.formId)}>
        پر کردن همین قالب برای من
      </button>
    </div>
  );
}

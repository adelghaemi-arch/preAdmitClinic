/*
 File: frontend/my/src/components/FormResponseSummary.tsx
 Description: خلاصه پاسخ پرسشنامه — مود اولویت بالینی / کامل؛ chrome=embedded جمع‌شونده روی chart
 Parent Dependencies: form-engine, types/clinic, person-identity, persian
 */
import React, { forwardRef, useEffect, useImperativeHandle, useMemo, useState } from "react";
import { AlertTriangle, ChevronDown, ClipboardList, FileText, ListFilter } from "lucide-react";
import type { ClinicSnapshot, FormDefinition, PatientFullDto } from "@/types/clinic";
import {
  answersBySection,
  buildAiPayload,
  redFlagAnswers,
  resolveFormFromResponse,
  submittedResponse,
  ynLabel,
  type FormAnswerRow,
  type SectionAnswerBundle,
} from "@/lib/form-engine";
import { formatFaDate, formatFaPastDayLabel, toFaDigits } from "@/lib/persian";
import { formatBirthIsoWithAge, isBirthDateFieldMeta } from "@/lib/person-identity";
import { isIsoDay } from "@/lib/date-iso";
import { CHART_ANCHOR, scrollChartAnchor } from "@/lib/specialist-risk-brief";

export type FormSummaryViewMode = "flags" | "full";

export type FormResponseSummaryHandle = {
  /** باز کردن پوسته + بخش و اسکرول به پاسخ */
  focusItem: (sectionId: string, itemCode: string) => void;
};

interface FormResponseSummaryProps {
  patient: PatientFullDto;
  forms: FormDefinition[];
  /** @deprecated use viewMode / enableViewToggle — maps to flags without toggle */
  compact?: boolean;
  enableViewToggle?: boolean;
  viewMode?: FormSummaryViewMode;
  expandAllSections?: boolean;
  showAiPayloadToggle?: boolean;
  /**
   * default: عنوان + محتوا باز
   * embedded: روی chart — ردیف جمع‌شونده با آمار (مثل فرم جلسه)
   */
  chrome?: "default" | "embedded";
  /** فقط embedded — پیش‌فرض جمع‌شده */
  defaultExpanded?: boolean;
}

function formatAnswerDisplay(row: FormAnswerRow, patient: PatientFullDto): string {
  const { item, answer } = row;
  if (item.inputType === "yn_unk") return ynLabel(answer.valueCode);
  if (item.inputType === "date" && isIsoDay(answer.valueRaw)) {
    if (
      isBirthDateFieldMeta({
        code: item.code,
        labelFa: item.labelFa,
        prefillFromPatient: item.prefillFromPatient,
      })
    ) {
      return formatBirthIsoWithAge(answer.valueRaw, patient.age);
    }
    return formatFaDate(answer.valueRaw);
  }
  // همهٔ ارقام نمایشی فارسی — مقدار خام ممکن است لاتین باشد
  const raw = (answer.valueRaw || "").trim();
  return raw ? toFaDigits(raw) : "—";
}

function AnswerRowView({
  row,
  patient,
  highlight,
}: {
  row: FormAnswerRow;
  patient: PatientFullDto;
  highlight?: boolean;
}) {
  const value = formatAnswerDisplay(row, patient);
  const notes =
    row.hasNotes || (row.answer.notes.trim() && (row.item.inputType !== "yn_unk" || row.answer.valueCode === "yes"))
      ? row.answer.notes.trim()
      : "";
  // مورد خاص (بله / سابقه دارد) همان تم کهربایی توضیح — نه فقط bold
  const emphasized = row.isRedFlag || Boolean(notes) || row.isSpecial;
  return (
    <div
      id={`form-answer-${row.item.code}`}
      className={`rounded-md px-2 py-1 text-[11px] leading-snug transition ${emphasized ? "sm:col-span-2" : ""} ${
        highlight ? "ring-2 ring-amber-400 ring-offset-1" : ""
      } ${
        row.isRedFlag
          ? "border border-rose-200 bg-rose-50 text-rose-950"
          : emphasized
            ? "border border-amber-200 bg-amber-50/80 text-slate-800"
            : "text-slate-700"
      }`}
    >
      <div className="flex flex-wrap items-baseline gap-x-1 gap-y-0.5">
        {row.isRedFlag && (
          <span className="inline-flex items-center gap-0.5 rounded bg-rose-100 px-1 py-0.5 text-[9px] font-bold text-rose-800">
            <AlertTriangle className="h-2.5 w-2.5" />
            هشدار
          </span>
        )}
        {!row.isRedFlag && notes ? (
          <span className="rounded bg-amber-100 px-1 py-0.5 text-[9px] font-bold text-amber-900">نکته</span>
        ) : null}
        {!row.isRedFlag && !notes && row.isSpecial ? (
          <span className="rounded bg-amber-100 px-1 py-0.5 text-[9px] font-bold text-amber-900">مورد خاص</span>
        ) : null}
        <span className="min-w-0">
          <span className="text-slate-500">{row.item.labelFa}: </span>
          <span
            className={
              row.isRedFlag || row.isSpecial
                ? "font-semibold text-slate-900"
                : "font-medium text-slate-800"
            }
          >
            {value}
          </span>
        </span>
      </div>
      {notes ? (
        <div className="mt-0.5 text-[10px] leading-snug text-slate-600">توضیح: {notes}</div>
      ) : null}
    </div>
  );
}

/** سوئیچ اولویت / کامل — همان مدل برای پیش‌پذیرش و خلاصه فرم جلسه */
export function FormSummaryViewToggle({
  mode,
  onChange,
  fullLabel = "پرسشنامه کامل",
}: {
  mode: FormSummaryViewMode;
  onChange: (mode: FormSummaryViewMode) => void;
  fullLabel?: string;
}) {
  return (
    <div className="inline-flex rounded-xl border border-slate-200 bg-slate-50 p-0.5 text-[11px]">
      <button
        type="button"
        onClick={() => onChange("flags")}
        className={`inline-flex items-center gap-1 rounded-lg px-3 py-1.5 font-semibold transition ${
          mode === "flags" ? "bg-white text-teal-800 shadow-sm" : "text-slate-500 hover:text-slate-700"
        }`}
      >
        <ListFilter className="h-3.5 w-3.5" />
        اولویت بالینی
      </button>
      <button
        type="button"
        onClick={() => onChange("full")}
        className={`inline-flex items-center gap-1 rounded-lg px-3 py-1.5 font-semibold transition ${
          mode === "full" ? "bg-white text-teal-800 shadow-sm" : "text-slate-500 hover:text-slate-700"
        }`}
      >
        <FileText className="h-3.5 w-3.5" />
        {fullLabel}
      </button>
    </div>
  );
}

/** آکوردئون بخش‌ها — یک ساختار برای پیش‌پذیرش و chart بالینی */
export function FormSummarySectionList({
  bundles,
  expandAll,
  openSectionId,
  onOpenSection,
  patient,
  highlightItemCode,
}: {
  bundles: SectionAnswerBundle[];
  expandAll: boolean;
  openSectionId: string | null;
  onOpenSection: (id: string | null) => void;
  patient: PatientFullDto;
  highlightItemCode?: string | null;
}) {
  if (!bundles.length) {
    return (
      <div className="rounded-xl border border-slate-200 bg-white p-3 text-[11px] text-slate-500">
        موردی برای نمایش در این مود ثبت نشده است.
      </div>
    );
  }

  return (
    <div className="space-y-1.5">
      {bundles.map((bundle) => {
        const open = expandAll || openSectionId === bundle.section.id;
        return (
          <div
            key={bundle.section.id}
            className={`overflow-hidden rounded-xl border ${
              bundle.flagCount > 0 ? "border-rose-200" : "border-slate-200"
            } bg-white`}
          >
            <button
              type="button"
              disabled={expandAll}
              onClick={() => onOpenSection(open && !expandAll ? null : bundle.section.id)}
              className={`flex w-full items-center justify-between gap-2 px-2.5 py-2 text-right ${
                expandAll ? "cursor-default" : "hover:bg-slate-50"
              }`}
            >
              <div className="min-w-0">
                <div className="text-[11px] font-semibold text-slate-800">{bundle.section.title}</div>
                <div className="mt-0.5 flex flex-wrap gap-1 text-[9px]">
                  {bundle.flagCount > 0 && (
                    <span className="rounded-full bg-rose-100 px-1.5 py-0.5 font-bold text-rose-800">
                      {toFaDigits(bundle.flagCount)} هشدار
                    </span>
                  )}
                  {bundle.specialCount > 0 && (
                    <span className="rounded-full bg-slate-100 px-1.5 py-0.5 font-medium text-slate-600">
                      {toFaDigits(bundle.specialCount)} مورد خاص
                    </span>
                  )}
                  <span className="rounded-full bg-slate-50 px-1.5 py-0.5 text-slate-500">
                    {toFaDigits(bundle.rows.length)} پاسخ
                  </span>
                </div>
              </div>
              {!expandAll && (
                <ChevronDown className={`h-4 w-4 shrink-0 text-slate-400 transition ${open ? "rotate-180" : ""}`} />
              )}
            </button>
            {open && (
              <div className="border-t border-slate-100 px-2 py-1.5">
                {/* دو ستونه فشرده تا فهرست دموگرافیک ارتفاع زیادی نگیرد */}
                <div className="grid gap-x-3 gap-y-0.5 sm:grid-cols-2">
                  {bundle.rows.map((row) => (
                    <AnswerRowView
                      key={row.item.code}
                      row={row}
                      patient={patient}
                      highlight={highlightItemCode === row.item.code}
                    />
                  ))}
                </div>
              </div>
            )}
          </div>
        );
      })}
    </div>
  );
}

/** بج جمع‌شدهٔ پیش‌پذیرش: «ارسال‌شده · ۴۵ پاسخ · ۱۲ مورد خاص» */
export function preadmitProgressBadge(opts: {
  statusFa?: string;
  answerCount: number;
  specialCount: number;
  flagCount?: number;
}): string {
  const status = opts.statusFa ?? "ارسال‌شده";
  const parts = [status, `${toFaDigits(opts.answerCount)} پاسخ`];
  if (opts.specialCount > 0) parts.push(`${toFaDigits(opts.specialCount)} مورد خاص`);
  if ((opts.flagCount ?? 0) > 0) parts.push(`${toFaDigits(opts.flagCount!)} هشدار`);
  return parts.join(" · ");
}

export const FormResponseSummary = forwardRef<FormResponseSummaryHandle, FormResponseSummaryProps>(
  function FormResponseSummary(
    {
      patient,
      forms,
      compact = false,
      enableViewToggle = false,
      viewMode: viewModeProp,
      expandAllSections = false,
      showAiPayloadToggle = false,
      chrome = "default",
      defaultExpanded = false,
    },
    ref
  ) {
  const response = submittedResponse(patient);
  const form = useMemo(() => resolveFormFromResponse(forms, response), [forms, response]);

  const [mode, setMode] = useState<FormSummaryViewMode>(
    () => viewModeProp ?? (compact ? "flags" : enableViewToggle ? "flags" : "full")
  );
  const [showPayload, setShowPayload] = useState(false);
  const [openSectionId, setOpenSectionId] = useState<string | null>(null);
  const [shellExpanded, setShellExpanded] = useState(defaultExpanded);
  const [highlightItemCode, setHighlightItemCode] = useState<string | null>(null);
  const collapsible = chrome === "embedded";

  useImperativeHandle(ref, () => ({
    focusItem: (sectionId: string, itemCode: string) => {
      if (enableViewToggle) setMode("flags");
      if (collapsible) setShellExpanded(true);
      setOpenSectionId(sectionId);
      setHighlightItemCode(itemCode);
      window.setTimeout(() => {
        scrollChartAnchor(`form-answer-${itemCode}`);
        window.setTimeout(() => setHighlightItemCode(null), 1600);
      }, 80);
    },
  }));

  const activeMode: FormSummaryViewMode = viewModeProp
    ? viewModeProp
    : enableViewToggle
      ? mode
      : compact
        ? "flags"
        : "full";

  const flags = useMemo(() => (form && response ? redFlagAnswers(form, response) : []), [form, response]);
  const bundles = useMemo(
    () => (form && response ? answersBySection(form, response, activeMode) : []),
    [form, response, activeMode]
  );
  const statsBundles = useMemo(
    () => (form && response ? answersBySection(form, response, "full") : []),
    [form, response]
  );
  const specialBundles = useMemo(
    () => (form && response ? answersBySection(form, response, "flags") : []),
    [form, response]
  );
  const answerCount = useMemo(
    () => statsBundles.reduce((n, b) => n + b.rows.length, 0),
    [statsBundles]
  );
  const specialCount = useMemo(
    () => specialBundles.reduce((n, b) => n + b.specialCount, 0),
    [specialBundles]
  );
  const expandAll = expandAllSections || (!enableViewToggle && activeMode === "full" && !compact);
  const payload = useMemo(() => (form && response ? buildAiPayload(form, response) : null), [form, response]);

  useEffect(() => {
    if (viewModeProp) setMode(viewModeProp);
  }, [viewModeProp]);

  useEffect(() => {
    setOpenSectionId(null);
    setHighlightItemCode(null);
  }, [patient.id]);

  useEffect(() => {
    if (collapsible) setShellExpanded(defaultExpanded);
  }, [patient.id, collapsible, defaultExpanded]);

  useEffect(() => {
    if (expandAll) return;
    if (collapsible && !shellExpanded) return;
    setOpenSectionId((prev) => {
      if (prev && bundles.some((b) => b.section.id === prev)) return prev;
      const firstFlagged = bundles.find((b) => b.flagCount > 0) ?? bundles[0];
      return firstFlagged?.section.id ?? null;
    });
  }, [patient.id, activeMode, expandAll, bundles, collapsible, shellExpanded]);

  if (!response || !form) {
    return (
      <div className="rounded-xl border border-amber-200 bg-amber-50 p-3 text-[11px] text-amber-900">
        {patient.intakeCompleted
          ? "خلاصه پرسشنامه پیش‌پذیرش در وضعیت تحلیل اولیه بوده و در پرونده نیست."
          : "پرسشنامه پیش‌پذیرش این مراجعه هنوز ثبت نهایی نشده است."}
      </div>
    );
  }

  const jumpToFlag = (sectionId: string) => {
    if (enableViewToggle) setMode("flags");
    setOpenSectionId(sectionId);
  };

  const body = (
    <div className="space-y-3">
      {chrome !== "embedded" && (
        <div>
          <h3 className="text-sm font-semibold text-slate-900">{form.title}</h3>
          <p className="text-[10px] text-slate-500">
            نسخه {toFaDigits(form.version)} · ثبت{" "}
            {response.completedAt ? new Date(response.completedAt).toLocaleString("fa-IR") : "—"}
            {activeMode === "full" ? " · فقط خواندنی" : ""}
          </p>
        </div>
      )}

      {enableViewToggle && (
        <FormSummaryViewToggle mode={activeMode} onChange={setMode} />
      )}

      {flags.length > 0 && (
        <div className="rounded-xl border border-rose-200 bg-rose-50 p-3">
          <div className="mb-1 flex items-center gap-1 text-[11px] font-semibold text-rose-800">
            <AlertTriangle className="h-3.5 w-3.5" />
            موارد هشدار گزارش‌شده توسط سلامتجو
          </div>
          <ul className="space-y-1 text-[11px] text-rose-900">
            {flags.map(({ item, answer }) => (
              <li key={item.code}>
                {enableViewToggle || !expandAll ? (
                  <button
                    type="button"
                    className="text-right underline-offset-2 hover:underline"
                    onClick={() => jumpToFlag(item.sectionId)}
                  >
                    • {item.labelFa}
                    {answer.notes ? ` — ${answer.notes}` : ""}
                  </button>
                ) : (
                  <>
                    • {item.labelFa}
                    {answer.notes ? ` — ${answer.notes}` : ""}
                  </>
                )}
              </li>
            ))}
          </ul>
        </div>
      )}

      {activeMode === "full" && enableViewToggle && (
        <p className="text-[10px] text-slate-500">
          کل فرم ثبت‌شده همان پاسخ‌های سلامتجو است؛ فقط خواندنی برای مرور پزشک.
        </p>
      )}

      <FormSummarySectionList
        bundles={bundles}
        expandAll={expandAll}
        openSectionId={openSectionId}
        onOpenSection={setOpenSectionId}
        patient={patient}
        highlightItemCode={highlightItemCode}
      />

      {showAiPayloadToggle && payload && (
        <div>
          <button
            type="button"
            onClick={() => setShowPayload((v) => !v)}
            className="text-[10px] text-teal-700 underline"
          >
            {showPayload ? "پنهان کردن" : "نمایش"} خروجی ساخت‌یافته برای تحلیل AI
          </button>
          {showPayload && (
            <pre
              className="mt-2 max-h-64 overflow-auto rounded-xl bg-slate-950 p-3 text-[10px] text-emerald-100"
              dir="ltr"
            >
              {JSON.stringify(payload, null, 2)}
            </pre>
          )}
        </div>
      )}
    </div>
  );

  if (!collapsible) return body;

  const badge = preadmitProgressBadge({
    answerCount,
    specialCount,
    flagCount: flags.length,
  });

  return (
    <div
      id={CHART_ANCHOR.preadmit}
      className="overflow-hidden rounded-lg border border-teal-200 bg-teal-50/40 text-[11px]"
    >
      <button
        type="button"
        onClick={() => setShellExpanded((v) => !v)}
        className="flex w-full items-center justify-between gap-2 px-2.5 py-2 text-right hover:bg-teal-50/80"
      >
        <span className="inline-flex min-w-0 items-center gap-1.5 font-extrabold text-teal-950">
          <ClipboardList className="h-3.5 w-3.5 shrink-0 text-teal-700" />
          <span className="truncate">{form.title}</span>
          <span className="shrink-0 text-[10px] font-semibold text-slate-500">
            {formatFaPastDayLabel(response.completedAt ?? response.updatedAt)}
          </span>
        </span>
        <span className="inline-flex shrink-0 items-center gap-1">
          <span className="rounded-md bg-white px-1.5 py-0.5 text-[10px] font-bold text-slate-600">
            {badge}
          </span>
          <ChevronDown
            className={`h-3.5 w-3.5 text-slate-400 transition ${shellExpanded ? "rotate-180" : ""}`}
          />
        </span>
      </button>
      {shellExpanded ? (
        <div className="border-t border-teal-100 bg-white/80 px-2.5 py-2">{body}</div>
      ) : null}
    </div>
  );
});

export function formsOfSnapshot(snapshot: ClinicSnapshot): FormDefinition[] {
  return snapshot.forms ?? [];
}

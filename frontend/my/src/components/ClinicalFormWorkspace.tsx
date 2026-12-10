/*
 File: frontend/my/src/components/ClinicalFormWorkspace.tsx
 Description: ویزیت بالینی — صف فرم، hydrate، draft/submit، پنل هم‌تیم
 Parent Dependencies: lib/api/clinical-forms, lib/clinical-form-engine, form-engine
 */

import React, { useCallback, useEffect, useMemo, useState } from "react";
import { AppInput, AppTextarea } from "@/components/AppInput";
import { CheckCircle2, Loader2, Users } from "lucide-react";
import type { FormAnswer, FormAnswerValue, FormDefinition, PatientFullDto } from "@/types/clinic";
import {
  closeClinicalVisit,
  ensureClinicalVisit,
  fetchClinicalFormQueue,
  fetchClinicalPeerResponses,
  fetchCurrentClinicalVisit,
  hydrateClinicalForm,
  mapClinicalFormStructure,
  saveClinicalFormResponse,
  type ClinicalPeerResponseApi,
  type ClinicalQueueItemApi,
} from "@/lib/api/clinical-forms";
import {
  filterFilledPeerAnswers,
  mergePrefillAnswers,
  sortClinicalFormQueue,
} from "@/lib/clinical-form-engine";
import { buildContext, isItemVisible, upsertAnswer } from "@/lib/form-engine";
import { toFaDigits } from "@/lib/persian";
import { ClinicalFormsBuilder } from "./ClinicalFormsBuilder";

interface ClinicalFormWorkspaceProps {
  clinicId: string;
  patient: PatientFullDto;
}

function ynLabel(code: string | null | undefined, raw: string | undefined): string {
  if (code === "yes") return "بله";
  if (code === "no") return "خیر";
  if (code === "unknown") return "نمی‌دانم";
  return raw?.trim() || "—";
}

export function ClinicalFormWorkspace({ clinicId, patient }: ClinicalFormWorkspaceProps) {
  const patientId = patient.serverId ?? "";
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
  const [hubTab, setHubTab] = useState<"fill" | "design">("fill");
  // UC-SPC-19 — نمایش عمدی آیتم‌های مخفی مخاطب برای همین پاسخ ویزیت
  const [includeAudienceHidden, setIncludeAudienceHidden] = useState(false);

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

  const loadVisitAndQueue = useCallback(async () => {
    if (!clinicId || !patientId) return;
    setError("");
    setBusy(true);
    try {
      let visit = await fetchCurrentClinicalVisit(clinicId, patientId);
      if (!visit) visit = await ensureClinicalVisit(clinicId, patientId);
      setVisitId(visit.id);
      setVisitClosed(Boolean(visit.closedAt));
      const q = await fetchClinicalFormQueue(clinicId, patientId, visit.id);
      setQueue(q);
      const peerRows = await fetchClinicalPeerResponses(patientId, visit.id);
      setPeers(peerRows);
    } catch (e) {
      setError(e instanceof Error ? e.message : "بارگذاری ویزیت یا صف ناموفق بود.");
    } finally {
      setBusy(false);
    }
  }, [clinicId, patientId]);

  useEffect(() => {
    void loadVisitAndQueue();
  }, [loadVisitAndQueue]);

  const openForm = async (formId: string) => {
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
      setAnswers(mergePrefillAnswers(own, hydrated.prefillAnswers));
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "بارگذاری فرم ناموفق بود.");
      setActiveFormId(null);
    } finally {
      setBusy(false);
    }
  };

  const persist = async (submit: boolean, overrideFlag?: boolean) => {
    if (!formDef || !visitId || !patientId || !activeFormId) return;
    setBusy(true);
    try {
      const hiddenOn = overrideFlag ?? includeAudienceHidden;
      const payload = answers
        .filter((a) => hiddenOn || visibleCodes.has(a.itemCode))
        .map((a) => ({
          itemCode: a.itemCode,
          valueCode: a.valueCode,
          valueRaw: a.valueRaw || null,
          notes: a.notes || null,
          skippedByRule: Boolean(a.skippedByRule),
        }));
      await saveClinicalFormResponse({
        patientId,
        formId: activeFormId,
        visitId,
        status: submit ? "Submitted" : "Draft",
        answers: payload,
        includeAudienceHidden: hiddenOn,
      });
      setIncludeAudienceHidden(hiddenOn);
      setNotice(submit ? "فرم ارسال شد." : "پیش‌نویس ذخیره شد.");
      await loadVisitAndQueue();
      if (overrideFlag !== undefined) await openForm(activeFormId);
    } catch (e) {
      setNotice(e instanceof Error ? e.message : "ذخیره پاسخ ناموفق بود.");
    } finally {
      setBusy(false);
    }
  };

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

  return (
    <div className="space-y-5">
      <ClinicalVisitBanner
        patient={patient}
        visitId={visitId}
        busy={busy}
        visitClosed={visitClosed}
        onRefresh={() => void loadVisitAndQueue()}
        onClose={() => void closeVisit()}
        onStartNew={() => void startNewVisit()}
      />

      <div className="flex gap-2">
        <button
          type="button"
          className={`rounded-xl px-3 py-2 text-xs font-bold ${hubTab === "fill" ? "bg-teal-700 text-white" : "bg-slate-100 text-slate-700"}`}
          onClick={() => setHubTab("fill")}
        >
          تکمیل فرم
        </button>
        <button
          type="button"
          className={`rounded-xl px-3 py-2 text-xs font-bold ${hubTab === "design" ? "bg-teal-700 text-white" : "bg-slate-100 text-slate-700"}`}
          onClick={() => setHubTab("design")}
        >
          طراحی فرم‌های من
        </button>
      </div>

      {error && <div className="rounded-xl border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">{error}</div>}
      {notice && <div className="rounded-xl border border-emerald-200 bg-emerald-50 p-3 text-xs font-bold text-emerald-900">{notice}</div>}

      {hubTab === "design" ? (
        <ClinicalFormsBuilder clinicId={clinicId} asClinicAdmin={false} />
      ) : (
        <>
          {visitClosed && (
            <div className="rounded-xl border border-slate-200 bg-slate-50 p-3 text-xs text-slate-700">
              این جلسه بسته است؛ برای نوشتن پاسخ، ویزیت جدید را شروع کنید.
            </div>
          )}

          <ClinicalQueuePanel
            queue={sortedQueue}
            rawQueue={queue}
            activeFormId={activeFormId}
            onOpen={(id: string) => void openForm(id)}
          />

          {formDef && activeFormId && !visitClosed && (
            <section className="rounded-2xl border border-slate-200 bg-white p-4 shadow-2xs">
              <h2 className="text-base font-extrabold text-slate-900">{formDef.title}</h2>
              {audienceReject && (
                <p className="mt-1 text-xs text-amber-800">محدودیت مخاطب: {audienceReject}</p>
              )}
              <div className="mt-2 flex flex-wrap items-center gap-2">
                <button
                  type="button"
                  disabled={busy}
                  className={`rounded-xl px-3 py-1.5 text-[11px] font-bold ${
                    includeAudienceHidden ? "bg-amber-600 text-white" : "bg-slate-100 text-slate-700"
                  }`}
                  onClick={() => void persist(false, !includeAudienceHidden)}
                >
                  {includeAudienceHidden
                    ? "بخش‌های مخفی مخاطب نمایان است"
                    : "نمایش بخش‌های مخفی برای این ویزیت"}
                </button>
              </div>
              {formDef.sections
                .sort((a, b) => a.sortOrder - b.sortOrder)
                .map((sec) => {
                  const items = formDef.items
                    .filter((i) => i.sectionId === sec.id)
                    .sort((a, b) => a.sortOrder - b.sortOrder)
                    .filter((i) => visibleCodes.size === 0 || visibleCodes.has(i.code))
                    // با override، visibleCodes از سرور کامل است؛ isItemVisible دوباره مخفی نکند
                    .filter((i) => includeAudienceHidden || isItemVisible(i, ctx));
                  if (!items.length) return null;
                  return (
                    <div key={sec.id} className="mt-4 border-t border-slate-100 pt-4">
                      <h3 className="text-sm font-bold text-slate-800">{sec.title}</h3>
                      <ClinicalFormItemsEditor
                        items={items}
                        answers={answers}
                        onPatch={(code: string, patch: Partial<FormAnswer>) =>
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
                          })
                        }
                      />
                    </div>
                  );
                })}
              <div className="mt-4 flex flex-wrap gap-2">
                <button type="button" disabled={busy} className="secondary-button" onClick={() => void persist(false)}>
                  ذخیره پیش‌نویس
                </button>
                <button type="button" disabled={busy} className="primary-button inline-flex items-center gap-1" onClick={() => void persist(true)}>
                  <CheckCircle2 className="h-4 w-4" />
                  ارسال نهایی
                </button>
              </div>
            </section>
          )}

          <PeerResponsesPanel peers={peers} onUseTemplate={(formId: string) => void openForm(formId)} />
        </>
      )}
    </div>
  );
}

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
          <button type="button" disabled={busy || !visitId} onClick={onClose} className="secondary-button text-xs text-rose-700">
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
}: {
  queue: ReturnType<typeof sortClinicalFormQueue>;
  rawQueue: ClinicalQueueItemApi[];
  activeFormId: string | null;
  onOpen: (formId: string) => void;
}) {
  const statusById = new Map(rawQueue.map((q) => [q.formId, q]));
  return (
    <section className="rounded-2xl border border-slate-200 bg-white p-4">
      <h2 className="text-sm font-extrabold text-slate-900">صف فرم‌های بالینی</h2>
      <ul className="mt-3 space-y-2">
        {queue.map((row) => {
          const meta = statusById.get(row.formId);
          return (
            <li key={row.formId}>
              <button
                type="button"
                onClick={() => onOpen(row.formId)}
                className={`flex w-full items-center justify-between rounded-xl border px-3 py-2 text-xs ${
                  activeFormId === row.formId ? "border-teal-500 bg-teal-50" : "border-slate-200 bg-slate-50"
                }`}
              >
                <span>
                  <span className="font-bold">{row.title}</span>
                  {row.specialtyMatch && (
                    <span className="mr-2 text-[10px] text-teal-700">(پیشنهادی تخصص شما)</span>
                  )}
                  {!row.audienceMatch && (
                    <span className="mr-2 text-[10px] text-amber-700">(خارج از مخاطب)</span>
                  )}
                </span>
                <span className="text-[10px] text-slate-500">
                  اولویت {toFaDigits(row.priorityRank)}
                  {meta?.myResponseStatus ? ` · ${meta.myResponseStatus}` : ""}
                </span>
              </button>
            </li>
          );
        })}
        {!queue.length && <li className="text-xs text-slate-500">فرم منتشرشده‌ای در صف نیست.</li>}
      </ul>
    </section>
  );
}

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
    <div className="mt-2 space-y-3">
      {items.map((item) => {
        const ans = answers.find((a) => a.itemCode === item.code);
        const value = ans?.valueCode ?? null;
        if (item.inputType === "yn_unk") {
          return (
            <div key={item.id} className="rounded-xl border border-slate-100 p-3">
              <p className="text-xs font-bold text-slate-800">{item.labelFa}</p>
              <div className="mt-2 grid grid-cols-3 gap-2">
                {(["yes", "no", "unknown"] as const).map((v) => (
                  <button
                    key={v}
                    type="button"
                    onClick={() => onPatch(item.code, { valueCode: v, valueRaw: "" })}
                    className={`rounded-lg border py-2 text-[11px] ${
                      value === v ? "border-teal-600 bg-teal-50 font-bold" : "border-slate-200 bg-white"
                    }`}
                  >
                    {v === "yes" ? "بله" : v === "no" ? "خیر" : "نمی‌دانم"}
                  </button>
                ))}
              </div>
              <AppTextarea
                rows={2}
                value={ans?.notes ?? ""}
                onChange={(e) => onPatch(item.code, { notes: e.target.value })}
                placeholder="یادداشت"
                className="mt-2 w-full text-xs"
              />
            </div>
          );
        }
        if (item.inputType === "textarea") {
          return (
            <div key={item.id} className="rounded-xl border border-slate-100 p-3">
              <p className="text-xs font-bold text-slate-800">{item.labelFa}</p>
              <AppTextarea
                rows={3}
                value={ans?.valueRaw ?? ""}
                onChange={(e) => onPatch(item.code, { valueRaw: e.target.value, valueCode: null })}
                className="mt-2 w-full text-xs"
              />
            </div>
          );
        }
        const inputType =
          item.inputType === "number" ? "number" : item.inputType === "date" ? "date" : "text";
        return (
          <div key={item.id} className="rounded-xl border border-slate-100 p-3">
            <p className="text-xs font-bold text-slate-800">{item.labelFa}</p>
            <AppInput
              type={inputType}
              value={ans?.valueRaw ?? ""}
              onChange={(e) => onPatch(item.code, { valueRaw: e.target.value, valueCode: null })}
              className="mt-2 w-full text-xs"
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
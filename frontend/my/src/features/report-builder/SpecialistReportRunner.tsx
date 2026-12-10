/*
 File: frontend/my/src/features/report-builder/SpecialistReportRunner.tsx
 Description: انتخاب قالب منتشرشده و اجرای گزارش برای بیمار (UC-SPC-14)؛ چاپ داخل ReportViewer
 Parent Dependencies: api, ReportViewer, hasApiRole
 */

import { useEffect, useState } from "react";
import { FileSpreadsheet, Loader2 } from "lucide-react";
import { hasApiRole } from "@/lib/api/roles";
import { ApiError } from "@/lib/api/http";
import { executeReport, listReportTemplates } from "./api";
import { isPublishedStatus, type ReportRenderModel, type ReportTemplateSummary } from "./types";
import { ReportViewer } from "./viewer/ReportViewer";

interface Props {
  clinicId: string;
  patientServerId: string;
  /** visit باز از chart — برای patient.clinical_form_responses */
  visitId?: string | null;
}

export function SpecialistReportRunner({ clinicId, patientServerId, visitId }: Props) {
  const canRun = hasApiRole("Specialist", "Admin", "Platform");
  const [templates, setTemplates] = useState<ReportTemplateSummary[]>([]);
  const [templateId, setTemplateId] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [model, setModel] = useState<ReportRenderModel | null>(null);

  useEffect(() => {
    if (!clinicId || !canRun) return;
    let cancelled = false;
    (async () => {
      try {
        const rows = await listReportTemplates(clinicId, true);
        if (cancelled) return;
        const published = rows.filter((r) => isPublishedStatus(r.status));
        setTemplates(published);
        if (published[0]) setTemplateId(published[0].id);
      } catch (e) {
        if (!cancelled)
          setError(e instanceof ApiError ? e.message : e instanceof Error ? e.message : "خطا");
      }
    })();
    return () => {
      cancelled = true;
    };
  }, [clinicId, canRun]);

  const run = async () => {
    if (!canRun) {
      setError("اجرای گزارش به نقش پزشک (یا پیش‌نمایش Admin/Platform) نیاز دارد.");
      return;
    }
    if (!templateId || !patientServerId) {
      setError("قالب یا شناسهٔ بیمار ناقص است.");
      return;
    }
    setBusy(true);
    setError("");
    try {
      const parameters: Record<string, string> = {};
      // visitId اختیاری؛ بدون آن بک‌اند visit باز را انتخاب می‌کند
      if (visitId?.trim()) parameters.visitId = visitId.trim();
      const result = await executeReport(clinicId, {
        templateId,
        patientId: patientServerId,
        parameters: Object.keys(parameters).length ? parameters : undefined,
      });
      setModel(result);
    } catch (e) {
      setError(e instanceof ApiError ? e.message : e instanceof Error ? e.message : "خطای اجرا");
    } finally {
      setBusy(false);
    }
  };

  if (!canRun) return null;

  return (
    <>
      <div className="no-print flex flex-wrap items-center justify-between gap-3 rounded-2xl border border-teal-100 bg-teal-50/60 p-4">
        <div>
          <h3 className="text-xs font-semibold text-teal-900">گزارش قالبی EMR</h3>
          <p className="mt-1 text-[10px] text-teal-800/80">
            اجرای قطعی قالب منتشرشده — چاپ از داخل پیش‌نمایش پس از اجرا
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <select
            className="rounded-xl border border-teal-200 bg-white px-3 py-2 text-[11px]"
            value={templateId}
            onChange={(e) => setTemplateId(e.target.value)}
            disabled={busy || !templates.length}
          >
            {!templates.length ? <option value="">قالب منتشرشده‌ای نیست</option> : null}
            {templates.map((t) => (
              <option key={t.id} value={t.id}>
                {t.title} ({t.code})
              </option>
            ))}
          </select>
          <button type="button" className="primary-button" disabled={busy || !templateId} onClick={() => void run()}>
            {busy ? <Loader2 className="h-3.5 w-3.5 animate-spin" /> : <FileSpreadsheet className="h-3.5 w-3.5" />}
            اجرای گزارش
          </button>
        </div>
      </div>
      {error ? <p className="no-print text-[11px] text-rose-600">{error}</p> : null}
      {model ? <ReportViewer model={model} onClose={() => setModel(null)} /> : null}
    </>
  );
}

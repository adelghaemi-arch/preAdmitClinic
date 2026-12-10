/*
 File: frontend/my/src/features/report-builder/AdminReportTemplatesPanel.tsx
 Description: فهرست و ویرایش/انتشار قالب گزارش EMR (UC-ADM-28/29)
 Parent Dependencies: api, report-engine, types, hasApiRole
 */

import { useCallback, useEffect, useState } from "react";
import { FileText, Loader2, Plus, Save, Upload } from "lucide-react";
import { hasApiRole } from "@/lib/api/roles";
import { ApiError } from "@/lib/api/http";
import {
  getReportTemplate,
  listReportTemplates,
  publishReportTemplate,
  upsertReportTemplate,
} from "./api";
import { parseDefinitionJson, stringifyDefinition, validateDefinition } from "./report-engine";
import {
  emptyDefinition,
  isPublishedStatus,
  type ReportTemplateDefinition,
  type ReportTemplateSummary,
} from "./types";

interface Props {
  clinicId: string;
}

export function AdminReportTemplatesPanel({ clinicId }: Props) {
  const canMutate = hasApiRole("Admin", "Platform");
  const [rows, setRows] = useState<ReportTemplateSummary[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [editingId, setEditingId] = useState<string | null>(null);
  const [code, setCode] = useState("emr-basic");
  const [title, setTitle] = useState("گزارش پایه EMR");
  const [definition, setDefinition] = useState<ReportTemplateDefinition>(emptyDefinition);
  const [jsonText, setJsonText] = useState(() => stringifyDefinition(emptyDefinition()));

  const reload = useCallback(async () => {
    if (!clinicId) return;
    setBusy(true);
    setError("");
    try {
      setRows(await listReportTemplates(clinicId, false));
    } catch (e) {
      setError(e instanceof ApiError ? e.message : e instanceof Error ? e.message : "خطا در بارگذاری");
    } finally {
      setBusy(false);
    }
  }, [clinicId]);

  useEffect(() => {
    void reload();
  }, [reload]);

  const startNew = () => {
    setEditingId(null);
    setCode("emr-basic");
    setTitle("گزارش پایه EMR");
    const def = emptyDefinition();
    setDefinition(def);
    setJsonText(stringifyDefinition(def));
  };

  const openRow = async (id: string) => {
    setBusy(true);
    setError("");
    try {
      const detail = await getReportTemplate(clinicId, id);
      setEditingId(detail.id);
      setCode(detail.code);
      setTitle(detail.title);
      const def = parseDefinitionJson(detail.definitionJson);
      setDefinition(def);
      setJsonText(detail.definitionJson);
    } catch (e) {
      setError(e instanceof Error ? e.message : "خطا");
    } finally {
      setBusy(false);
    }
  };

  const applyJson = () => {
    try {
      const def = parseDefinitionJson(jsonText);
      const errs = validateDefinition(def);
      if (errs.length) {
        setError(errs.join(" · "));
        return;
      }
      setDefinition(def);
      setError("");
    } catch (e) {
      setError(e instanceof Error ? e.message : "JSON نامعتبر");
    }
  };

  const save = async () => {
    if (!canMutate) {
      setError("برای ذخیره نقش Admin یا Platform در JWT لازم است.");
      return;
    }
    const errs = validateDefinition(definition);
    if (errs.length) {
      setError(errs.join(" · "));
      return;
    }
    setBusy(true);
    setError("");
    try {
      const saved = await upsertReportTemplate(clinicId, {
        id: editingId,
        code,
        title,
        definitionJson: stringifyDefinition(definition),
      });
      setEditingId(saved.id);
      await reload();
    } catch (e) {
      setError(e instanceof ApiError ? e.message : e instanceof Error ? e.message : "خطای ذخیره");
    } finally {
      setBusy(false);
    }
  };

  const publish = async () => {
    if (!canMutate || !editingId) return;
    setBusy(true);
    setError("");
    try {
      await publishReportTemplate(clinicId, editingId);
      await reload();
    } catch (e) {
      setError(e instanceof ApiError ? e.message : e instanceof Error ? e.message : "خطای انتشار");
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="space-y-5">
      <header className="rounded-2xl border border-slate-200 bg-white p-5">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div>
            <h2 className="flex items-center gap-2 text-base font-bold text-slate-800">
              <FileText className="h-5 w-5 text-teal-700" />
              قالب‌های گزارش EMR
            </h2>
            <p className="mt-1 text-[11px] text-slate-500">
              طراحی قطعی قالب (بدون LLM). خلاصهٔ هوشمند فقط Stub برچسب‌دار است.
            </p>
          </div>
          <button type="button" className="secondary-button" onClick={startNew} disabled={busy}>
            <Plus className="h-3.5 w-3.5" />
            قالب جدید
          </button>
        </div>
        {error ? <p className="mt-3 rounded-lg bg-rose-50 px-3 py-2 text-[11px] text-rose-700">{error}</p> : null}
      </header>

      <div className="grid gap-4 lg:grid-cols-[280px_minmax(0,1fr)]">
        <aside className="rounded-2xl border border-slate-200 bg-white p-3">
          <h3 className="mb-2 px-1 text-[11px] font-semibold text-slate-500">فهرست</h3>
          {busy && !rows.length ? (
            <div className="flex items-center gap-2 p-3 text-[11px] text-slate-400">
              <Loader2 className="h-3.5 w-3.5 animate-spin" />
              بارگذاری…
            </div>
          ) : null}
          <ul className="space-y-1">
            {rows.map((r) => (
              <li key={r.id}>
                <button
                  type="button"
                  onClick={() => void openRow(r.id)}
                  className={`w-full rounded-xl px-3 py-2 text-right text-[11px] hover:bg-slate-50 ${
                    editingId === r.id ? "bg-teal-50 text-teal-900" : "text-slate-700"
                  }`}
                >
                  <div className="font-medium">{r.title}</div>
                  <div className="text-[10px] text-slate-400">
                    {r.code} · v{r.version} · {isPublishedStatus(r.status) ? "منتشر" : "پیش‌نویس"}
                  </div>
                </button>
              </li>
            ))}
          </ul>
        </aside>

        <section className="space-y-3 rounded-2xl border border-slate-200 bg-white p-4">
          <div className="grid gap-3 sm:grid-cols-2">
            <label className="block text-[11px] text-slate-500">
              کد
              <input
                className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2 text-[12px]"
                value={code}
                onChange={(e) => setCode(e.target.value)}
                disabled={!canMutate || busy}
              />
            </label>
            <label className="block text-[11px] text-slate-500">
              عنوان
              <input
                className="mt-1 w-full rounded-xl border border-slate-200 px-3 py-2 text-[12px]"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                disabled={!canMutate || busy}
              />
            </label>
          </div>

          <label className="block text-[11px] text-slate-500">
            Definition JSON
            <textarea
              className="mt-1 h-64 w-full rounded-xl border border-slate-200 px-3 py-2 font-mono text-[11px] leading-5"
              value={jsonText}
              onChange={(e) => setJsonText(e.target.value)}
              disabled={!canMutate || busy}
            />
          </label>

          <div className="flex flex-wrap gap-2">
            <button type="button" className="secondary-button" onClick={applyJson} disabled={!canMutate || busy}>
              اعتبارسنجی JSON
            </button>
            <button type="button" className="primary-button" onClick={() => void save()} disabled={!canMutate || busy}>
              <Save className="h-3.5 w-3.5" />
              ذخیره پیش‌نویس
            </button>
            <button
              type="button"
              className="secondary-button"
              onClick={() => void publish()}
              disabled={!canMutate || busy || !editingId}
            >
              <Upload className="h-3.5 w-3.5" />
              انتشار
            </button>
          </div>

          <div className="rounded-xl bg-slate-50 p-3 text-[10px] text-slate-500">
            بلوک‌ها: {definition.blocks.map((b) => `${b.id}:${b.type}`).join(" · ") || "—"}
          </div>
        </section>
      </div>
    </div>
  );
}

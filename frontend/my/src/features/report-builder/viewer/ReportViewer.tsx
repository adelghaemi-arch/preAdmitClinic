/*
 File: frontend/my/src/features/report-builder/viewer/ReportViewer.tsx
 Description: نمایش مدل اجرای قطعی گزارش EMR + چاپ از داخل مودال (ضد بن‌بست overlay)
 Parent Dependencies: ChartSvg, types, print-report-sheet
 */

import { FileText, Printer, X } from "lucide-react";
import type { ReportRenderBlock, ReportRenderModel } from "../types";
import { PRINTABLE_REPORT_SHEET_ID, printReportSheet } from "../print-report-sheet";
import { ChartSvg } from "./ChartSvg";

interface Props {
  model: ReportRenderModel;
  onClose: () => void;
}

function BlockView({ block }: { block: ReportRenderBlock }) {
  if (block.type === "ai_summary_stub") {
    return (
      <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-[11px] text-amber-950">
        <div className="font-semibold">{block.title || "خلاصهٔ هوشمند"}</div>
        <p className="mt-1">{block.text}</p>
        <p className="mt-2 text-[10px] text-amber-800">
          برچسب: غیرقطعی / غیرفعال — بدون ارسال PII و بدون LLM ({block.status})
        </p>
        {block.note ? <p className="mt-1 text-[10px] text-amber-700">{block.note}</p> : null}
      </div>
    );
  }

  if (block.type === "text_template") {
    return (
      <section className="rounded-xl border border-slate-200 bg-white p-4">
        {block.title ? <h4 className="mb-2 text-xs font-semibold text-slate-700">{block.title}</h4> : null}
        <p className="whitespace-pre-wrap text-[12px] leading-6 text-slate-700">{block.text}</p>
      </section>
    );
  }

  if (block.type === "table") {
    const rows = block.rows ?? [];
    const keys = rows[0] ? Object.keys(rows[0]) : [];
    return (
      <section className="overflow-x-auto rounded-xl border border-slate-200 bg-white p-4">
        {block.title ? <h4 className="mb-2 text-xs font-semibold text-slate-700">{block.title}</h4> : null}
        <table className="w-full border-collapse text-[11px]">
          <thead>
            <tr className="bg-slate-50 text-slate-500">
              {keys.map((k) => (
                <th key={k} className="border border-slate-200 px-2 py-1 text-right font-medium">
                  {k}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row, i) => (
              <tr key={i}>
                {keys.map((k) => (
                  <td key={k} className="border border-slate-100 px-2 py-1 text-slate-700">
                    {row[k]}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
        {!rows.length ? <p className="mt-2 text-[10px] text-slate-400">ردیفی نیست.</p> : null}
      </section>
    );
  }

  if (block.type === "chart") {
    return (
      <section className="rounded-xl border border-slate-200 bg-white p-4">
        {block.title ? <h4 className="mb-2 text-xs font-semibold text-slate-700">{block.title}</h4> : null}
        <ChartSvg chartType={block.chartType ?? block.note} series={block.series ?? []} />
      </section>
    );
  }

  if (block.type === "graph") {
    return (
      <section className="rounded-xl border border-slate-200 bg-white p-4 text-[11px]">
        {block.title ? <h4 className="mb-2 text-xs font-semibold text-slate-700">{block.title}</h4> : null}
        <ul className="space-y-1 text-slate-600">
          {(block.nodes ?? []).map((n) => (
            <li key={n.id}>گره: {n.label}</li>
          ))}
        </ul>
        <ul className="mt-2 space-y-1 text-slate-500">
          {(block.edges ?? []).map((e, i) => (
            <li key={i}>
              {e.from} → {e.to}
              {e.label ? ` (${e.label})` : ""}
            </li>
          ))}
        </ul>
      </section>
    );
  }

  return (
    <div className="rounded-xl border border-slate-200 p-3 text-[11px] text-slate-500">
      بلوک پشتیبانی‌نشده: {block.type}
    </div>
  );
}

export function ReportViewer({ model, onClose }: Props) {
  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label="گزارش قالبی EMR"
      className="fixed inset-0 z-[80] flex items-center justify-center bg-slate-900/60 p-3 backdrop-blur-xs md:p-6"
    >
      <div className="flex max-h-[92vh] w-full max-w-3xl flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-2xl">
        <div className="no-print flex flex-wrap items-center justify-between gap-3 border-b border-slate-200 bg-slate-50 px-5 py-3.5">
          <div className="flex items-center gap-2.5">
            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-teal-700 text-white">
              <FileText className="h-5 w-5" />
            </div>
            <div>
              <h2 className="text-sm font-bold text-slate-800">{model.templateTitle}</h2>
              <p className="text-[10px] text-slate-500">
                {model.templateCode} · اجرا قطعی ·{" "}
                {model.skippedSources.length
                  ? `منابع ردشده ACL: ${model.skippedSources.join(", ")}`
                  : "همهٔ منابع مجاز بارگذاری شد"}
              </p>
            </div>
          </div>
          <div className="flex items-center gap-2">
            {/* چاپ داخل مودال — نه پشت overlay در runner */}
            <button
              type="button"
              onClick={() => printReportSheet(model.templateTitle || "گزارش EMR")}
              className="inline-flex items-center gap-1.5 rounded-xl bg-teal-700 px-3.5 py-2 text-xs font-bold text-white hover:bg-teal-800"
            >
              <Printer className="h-4 w-4" />
              چاپ / ذخیره PDF
            </button>
            <button type="button" aria-label="بستن" onClick={onClose} className="rounded-lg p-2 hover:bg-slate-100">
              <X className="h-4 w-4 text-slate-500" />
            </button>
          </div>
        </div>
        <div id={PRINTABLE_REPORT_SHEET_ID} className="space-y-3 overflow-y-auto p-5">
          <header className="mb-2 border-b border-slate-100 pb-2">
            <h2 className="text-sm font-bold text-slate-800">{model.templateTitle}</h2>
            <p className="text-[10px] text-slate-500">{model.templateCode}</p>
          </header>
          {model.blocks.map((b) => (
            <BlockView key={b.id} block={b} />
          ))}
        </div>
      </div>
    </div>
  );
}

/*
 File: frontend/my/src/features/report-builder/viewer/ReportViewer.tsx
 Description: سند بالینی A4 گزارش EMR — letterhead + بلوک‌های پزشک‌پسند + چاپ
 Parent Dependencies: ChartSvg, types, print-report-sheet, clinical-report-styles, persian
 */

import { FileText, Printer, X } from "lucide-react";
import type { ReportRenderBlock, ReportRenderColumn, ReportRenderModel } from "../types";
import { PRINTABLE_REPORT_SHEET_ID, printReportSheet } from "../print-report-sheet";
import { ChartSvg } from "./ChartSvg";
import { formatFaDateTime, toFaDigits } from "@/lib/persian";

interface Props {
  model: ReportRenderModel;
  onClose: () => void;
}

type ProfileSnap = {
  fullName: string;
  nationalId: string;
  age: number | null;
  gender: string;
  pathway: string;
};

function readProfile(snapshot: Record<string, unknown>): ProfileSnap | null {
  const raw = snapshot.profile;
  if (!raw || typeof raw !== "object") return null;
  const o = raw as Record<string, unknown>;
  const ageNum = o.age != null && o.age !== "" ? Number(o.age) : NaN;
  return {
    fullName: String(o.fullName ?? "").trim(),
    nationalId: o.nationalId != null ? String(o.nationalId) : "",
    age: Number.isFinite(ageNum) ? ageNum : null,
    gender: o.gender != null ? String(o.gender) : "",
    pathway: o.assignedPathwayTitle != null ? String(o.assignedPathwayTitle) : "",
  };
}

/** بلوک سربرگ تکراری با letterhead ادغام می‌شود */
function isRedundantLetterheadBlock(block: ReportRenderBlock): boolean {
  const title = (block.title ?? "").trim();
  return block.type === "text_template" && (title === "سربرگ" || title === "");
}

function tableColumns(block: ReportRenderBlock): ReportRenderColumn[] {
  if (block.columns?.length) {
    return block.columns.map((c) => ({
      key: c.key,
      header: c.header?.trim() || c.key,
    }));
  }
  const rows = block.rows ?? [];
  const keys = rows[0] ? Object.keys(rows[0]) : [];
  return keys.map((k) => ({ key: k, header: k }));
}

function BlockView({ block }: { block: ReportRenderBlock }) {
  if (block.type === "ai_summary_stub") {
    // خارج از چاپ — فقط یادآوری روی صفحه
    return (
      <div className="no-print rounded-lg border border-slate-200 bg-slate-50 px-3 py-2 text-[10px] text-slate-500">
        <span className="font-medium text-slate-600">{block.title || block.text || "خلاصهٔ هوشمند"}</span>
        <span className="mx-1">·</span>
        غیرفعال در این نسخه (بدون LLM)
      </div>
    );
  }

  if (block.type === "text_template") {
    if (isRedundantLetterheadBlock(block)) {
      if (!block.text?.trim()) return null;
      return (
        <p className="mb-3 text-[11px] leading-6 text-[#5f7469]">{block.text}</p>
      );
    }
    return (
      <section className="emr-section">
        {block.title ? <h4 className="emr-section-title">{block.title}</h4> : null}
        <p className="whitespace-pre-wrap text-[12px] leading-7 text-[#243d32]">{block.text}</p>
      </section>
    );
  }

  if (block.type === "table") {
    const rows = block.rows ?? [];
    const cols = tableColumns(block);
    return (
      <section className="emr-section">
        {block.title ? <h4 className="emr-section-title">{block.title}</h4> : null}
        <div className="overflow-x-auto">
          <table className="emr-table w-full border-collapse text-[11px]">
            <thead>
              <tr>
                {cols.map((c) => (
                  <th
                    key={c.key}
                    className="border border-[#d5e3dc] bg-[#e8f3ee] px-2.5 py-1.5 text-right font-semibold text-[#243d32]"
                  >
                    {c.header}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.map((row, i) => (
                <tr key={i} className={i % 2 === 1 ? "bg-[#f7faf8]" : undefined}>
                  {cols.map((c) => (
                    <td key={c.key} className="border border-[#d5e3dc] px-2.5 py-1.5 text-[#243d32]">
                      {row[c.key] ?? ""}
                    </td>
                  ))}
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {!rows.length ? <p className="mt-2 text-[10px] text-[#5f7469]">موردی برای نمایش نیست.</p> : null}
      </section>
    );
  }

  if (block.type === "chart") {
    return (
      <section className="emr-section">
        {block.title ? <h4 className="emr-section-title">{block.title}</h4> : null}
        <ChartSvg chartType={block.chartType ?? block.note} series={block.series ?? []} />
      </section>
    );
  }

  if (block.type === "graph") {
    return (
      <section className="emr-section text-[11px]">
        {block.title ? <h4 className="emr-section-title">{block.title}</h4> : null}
        <ul className="space-y-1 text-[#243d32]">
          {(block.nodes ?? []).map((n) => (
            <li key={n.id}>{n.label}</li>
          ))}
        </ul>
        {(block.edges ?? []).length > 0 ? (
          <ul className="mt-2 space-y-1 text-[#5f7469]">
            {(block.edges ?? []).map((e, i) => (
              <li key={i}>
                {e.from} ← {e.to}
                {e.label ? ` · ${e.label}` : ""}
              </li>
            ))}
          </ul>
        ) : null}
      </section>
    );
  }

  return (
    <div className="no-print rounded-lg border border-slate-200 p-3 text-[11px] text-slate-500">
      بلوک پشتیبانی‌نشده: {block.type}
    </div>
  );
}

function Letterhead({ model, profile }: { model: ReportRenderModel; profile: ProfileSnap | null }) {
  const executed = formatFaDateTime(model.executedAtUtc);
  const ageGender = [profile?.age != null ? `${toFaDigits(profile.age)} ساله` : "", profile?.gender || ""]
    .filter(Boolean)
    .join(" · ");

  return (
    <header className="emr-letterhead mb-4 border-b-2 border-[#24795b] pb-3">
      <div className="emr-letterhead-brand flex flex-wrap items-baseline justify-between gap-2">
        <strong className="text-[15px] font-bold tracking-wide text-[#24795b]">نفس · گزارش بالینی</strong>
        <span className="text-[11px] text-[#5f7469]">{model.templateTitle}</span>
      </div>
      <dl className="emr-patient-band mt-3 grid gap-x-4 gap-y-1.5 text-[12px] sm:grid-cols-2">
        <div>
          <dt className="text-[10px] text-[#5f7469]">بیمار</dt>
          <dd className="font-semibold text-[#243d32]">{profile?.fullName || "—"}</dd>
        </div>
        <div>
          <dt className="text-[10px] text-[#5f7469]">کد ملی</dt>
          <dd className="font-semibold text-[#243d32]" dir="ltr">
            {profile?.nationalId ? toFaDigits(profile.nationalId) : "—"}
          </dd>
        </div>
        {ageGender ? (
          <div>
            <dt className="text-[10px] text-[#5f7469]">سن / جنسیت</dt>
            <dd className="font-semibold text-[#243d32]">{ageGender}</dd>
          </div>
        ) : null}
        {profile?.pathway ? (
          <div>
            <dt className="text-[10px] text-[#5f7469]">بسته درمانی</dt>
            <dd className="font-semibold text-[#243d32]">{profile.pathway}</dd>
          </div>
        ) : null}
        <div>
          <dt className="text-[10px] text-[#5f7469]">زمان تهیه</dt>
          <dd className="font-semibold text-[#243d32]">{executed || "—"}</dd>
        </div>
      </dl>
    </header>
  );
}

export function ReportViewer({ model, onClose }: Props) {
  const profile = readProfile(model.dataSnapshot ?? {});
  const bodyBlocks = model.blocks.filter((b) => !(b.type === "text_template" && (b.title ?? "").trim() === "سربرگ"));
  const letterheadNote = model.blocks.find((b) => b.type === "text_template" && (b.title ?? "").trim() === "سربرگ");

  return (
    <div
      role="dialog"
      aria-modal="true"
      aria-label="گزارش بالینی EMR"
      className="fixed inset-0 z-[80] flex items-center justify-center bg-slate-900/60 p-3 backdrop-blur-xs md:p-6"
    >
      <div className="flex max-h-[92vh] w-full max-w-3xl flex-col overflow-hidden rounded-2xl border border-[#d5e3dc] bg-white shadow-2xl">
        <div className="no-print flex flex-wrap items-center justify-between gap-3 border-b border-[#e4ebe7] bg-[#f7faf8] px-5 py-3">
          <div className="flex items-center gap-2.5">
            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-[#24795b] text-white">
              <FileText className="h-5 w-5" />
            </div>
            <div>
              <h2 className="text-sm font-bold text-[#243d32]">پیش‌نمایش گزارش بالینی</h2>
              <p className="text-[10px] text-[#5f7469]" title={model.skippedSources.join(", ") || undefined}>
                {model.templateTitle}
                {model.skippedSources.length ? " · برخی منابع به‌خاطر نقش رد شد" : ""}
              </p>
            </div>
          </div>
          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => printReportSheet(model.templateTitle || "گزارش EMR")}
              className="inline-flex items-center gap-1.5 rounded-xl bg-[#24795b] px-3.5 py-2 text-xs font-bold text-white hover:bg-[#1f684e]"
            >
              <Printer className="h-4 w-4" />
              چاپ / ذخیره PDF
            </button>
            <button type="button" aria-label="بستن" onClick={onClose} className="rounded-lg p-2 hover:bg-slate-100">
              <X className="h-4 w-4 text-slate-500" />
            </button>
          </div>
        </div>
        <div id={PRINTABLE_REPORT_SHEET_ID} className="overflow-y-auto bg-white px-5 py-5 text-[#243d32]">
          <Letterhead model={model} profile={profile} />
          {letterheadNote?.text?.trim() ? (
            <p className="mb-3 text-[11px] leading-6 text-[#5f7469]">{letterheadNote.text}</p>
          ) : null}
          {bodyBlocks.map((b) => (
            <BlockView key={b.id} block={b} />
          ))}
        </div>
      </div>
    </div>
  );
}

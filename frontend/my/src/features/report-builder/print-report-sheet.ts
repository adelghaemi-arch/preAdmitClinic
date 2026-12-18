/*
 File: frontend/my/src/features/report-builder/print-report-sheet.ts
 Description: چاپ iframe سند بالینی #printable-report-sheet با CSS حرفه‌ای
 Parent Dependencies: clinical-report-styles
 */

import { clinicalReportPrintCss } from "./clinical-report-styles";

/** id جدا از printable-emr-sheet تا با چاپ Owner تداخل نکند */
export const PRINTABLE_REPORT_SHEET_ID = "printable-report-sheet";

export function buildReportPrintDocument(title: string): string {
  const sheet = document.getElementById(PRINTABLE_REPORT_SHEET_ID);
  if (!sheet) return "";
  const styles = Array.from(document.querySelectorAll<HTMLLinkElement>('link[rel="stylesheet"]'))
    .map((link) => `<link rel="stylesheet" href="${link.href}" />`)
    .join("");
  const safeTitle = title.replace(/[<>&"]/g, (c) => ({ "<": "&lt;", ">": "&gt;", "&": "&amp;", '"': "&quot;" })[c]!);
  const inline = clinicalReportPrintCss(PRINTABLE_REPORT_SHEET_ID, window.location.origin);
  return `<!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8"/><title>${safeTitle}</title>${styles}<style>${inline}</style></head><body>${sheet.outerHTML}</body></html>`;
}

/** چاپ A4 از sheet داخل مودال ReportViewer — فقط وقتی مودال باز است */
export function printReportSheet(title: string) {
  const html = buildReportPrintDocument(title);
  if (!html) return;
  const frame = document.createElement("iframe");
  frame.title = "چاپ گزارش بالینی EMR";
  frame.style.cssText = "position:fixed;left:-10000px;top:0;width:800px;height:1100px;border:0";
  frame.onload = async () => {
    const doc = frame.contentDocument;
    if (doc) await doc.fonts.ready;
    frame.contentWindow?.addEventListener("afterprint", () => frame.remove(), { once: true });
    setTimeout(() => {
      frame.contentWindow?.focus();
      frame.contentWindow?.print();
    }, 250);
    setTimeout(() => frame.remove(), 120000);
  };
  frame.srcdoc = html;
  document.body.appendChild(frame);
}

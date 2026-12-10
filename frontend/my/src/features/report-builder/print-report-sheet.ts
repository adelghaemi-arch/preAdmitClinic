/*
 File: frontend/my/src/features/report-builder/print-report-sheet.ts
 Description: چاپ iframe از جزیرهٔ #printable-report-sheet (جدا از printable-emr-sheet Owner)
 Parent Dependencies: none
 */

/** id جدا از printable-emr-sheet تا با چاپ Owner تداخل نکند */
export const PRINTABLE_REPORT_SHEET_ID = "printable-report-sheet";

export function buildReportPrintDocument(title: string): string {
  const sheet = document.getElementById(PRINTABLE_REPORT_SHEET_ID);
  if (!sheet) return "";
  const styles = Array.from(document.querySelectorAll<HTMLLinkElement>('link[rel="stylesheet"]'))
    .map((link) => `<link rel="stylesheet" href="${link.href}" />`)
    .join("");
  const safeTitle = title.replace(/[<>&"]/g, (c) => ({ "<": "&lt;", ">": "&gt;", "&": "&amp;", '"': "&quot;" })[c]!);
  // استایل iframe مستقل از @media print سراسری صفحهٔ اصلی
  return `<!doctype html><html lang="fa" dir="rtl"><head><meta charset="utf-8"/><title>${safeTitle}</title>${styles}<style>
      @font-face{font-family:Vazirmatn;src:url('${window.location.origin}/fonts/Vazirmatn.woff2')}
      body{font-family:Vazirmatn,Tahoma,sans-serif;background:white;margin:0;color:#243d32}
      #${PRINTABLE_REPORT_SHEET_ID}{position:static!important;overflow:visible!important;width:100%!important;max-height:none!important;padding:20px!important;box-sizing:border-box}
      body *{visibility:visible!important}
      table{width:100%;border-collapse:collapse}th,td{border:1px solid #e2e9e4;padding:6px}
      h2,h3,h4{break-after:avoid}tr{break-inside:avoid}
      @page{size:A4;margin:12mm}
      @media print{#${PRINTABLE_REPORT_SHEET_ID}{padding:0!important}body{print-color-adjust:exact;-webkit-print-color-adjust:exact}}
    </style></head><body>${sheet.outerHTML}</body></html>`;
}

/** چاپ A4 از sheet داخل مودال ReportViewer — فقط وقتی مودال باز است */
export function printReportSheet(title: string) {
  const html = buildReportPrintDocument(title);
  if (!html) return;
  const frame = document.createElement("iframe");
  frame.title = "چاپ گزارش قالبی EMR";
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

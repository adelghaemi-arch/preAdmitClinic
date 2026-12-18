/*
 File: frontend/my/src/features/report-builder/clinical-report-styles.ts
 Description: ثابت‌های بصری سند بالینی EMR + CSS چاپ iframe
 Parent Dependencies: none
 */

/** پالت برند نفس برای سند/نمودار */
export const CLINICAL_REPORT = {
  ink: "#243d32",
  brand: "#24795b",
  brandSoft: "#e8f3ee",
  rule: "#d5e3dc",
  muted: "#5f7469",
  paper: "#ffffff",
} as const;

/** CSS داخل iframe چاپ — هم‌تراز letterhead در ReportViewer */
export function clinicalReportPrintCss(sheetId: string, fontOrigin: string): string {
  return `
@font-face{font-family:Vazirmatn;src:url('${fontOrigin}/fonts/Vazirmatn.woff2')}
body{font-family:Vazirmatn,Tahoma,sans-serif;background:white;margin:0;color:${CLINICAL_REPORT.ink}}
#${sheetId}{position:static!important;overflow:visible!important;width:100%!important;max-height:none!important;padding:16px 20px!important;box-sizing:border-box}
body *{visibility:visible!important}
.no-print{display:none!important}
.emr-letterhead{border-bottom:2px solid ${CLINICAL_REPORT.brand};padding-bottom:12px;margin-bottom:16px}
.emr-letterhead-brand{display:flex;align-items:baseline;justify-content:space-between;gap:12px}
.emr-letterhead-brand strong{font-size:15px;color:${CLINICAL_REPORT.brand};letter-spacing:0.02em}
.emr-letterhead-brand span{font-size:11px;color:${CLINICAL_REPORT.muted}}
.emr-patient-band{margin-top:10px;display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:6px 16px;font-size:12px}
.emr-patient-band dt{color:${CLINICAL_REPORT.muted};font-size:10px}
.emr-patient-band dd{margin:0;font-weight:600;color:${CLINICAL_REPORT.ink}}
.emr-section{margin:14px 0;break-inside:avoid}
.emr-section-title{font-size:12px;font-weight:700;color:${CLINICAL_REPORT.brand};border-bottom:1px solid ${CLINICAL_REPORT.rule};padding-bottom:4px;margin-bottom:8px}
.emr-table{width:100%;border-collapse:collapse;font-size:11px}
.emr-table th{background:${CLINICAL_REPORT.brandSoft};color:${CLINICAL_REPORT.ink};border:1px solid ${CLINICAL_REPORT.rule};padding:7px 8px;text-align:right;font-weight:600}
.emr-table td{border:1px solid ${CLINICAL_REPORT.rule};padding:6px 8px;color:${CLINICAL_REPORT.ink}}
.emr-table tbody tr:nth-child(even) td{background:#f7faf8}
h2,h3,h4,.emr-section-title{break-after:avoid}
tr{break-inside:avoid}
@page{size:A4;margin:12mm}
@media print{
  #${sheetId}{padding:0!important}
  body{print-color-adjust:exact;-webkit-print-color-adjust:exact}
}
`.trim();
}

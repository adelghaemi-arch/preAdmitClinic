/*
 File: frontend/my/src/features/report-builder/api.ts
 Description: کلاینت API قالب و اجرای گزارش EMR
 Parent Dependencies: api/http, types
 */

import { apiFetch } from "@/lib/api/http";
import type { ReportRenderModel, ReportTemplateDetail, ReportTemplateSummary } from "./types";

export async function listReportTemplates(clinicId: string, publishedOnly = false) {
  const q = new URLSearchParams({
    clinicId,
    publishedOnly: publishedOnly ? "true" : "false",
  });
  return apiFetch<ReportTemplateSummary[]>(`/api/report-templates?${q}`);
}

export async function getReportTemplate(clinicId: string, id: string) {
  return apiFetch<ReportTemplateDetail>(
    `/api/report-templates/${encodeURIComponent(id)}?clinicId=${encodeURIComponent(clinicId)}`
  );
}

export async function upsertReportTemplate(
  clinicId: string,
  body: { id?: string | null; code: string; title: string; definitionJson: string; version?: number }
) {
  return apiFetch<ReportTemplateDetail>(`/api/report-templates?clinicId=${encodeURIComponent(clinicId)}`, {
    method: "POST",
    body,
  });
}

export async function publishReportTemplate(clinicId: string, id: string) {
  return apiFetch<ReportTemplateDetail>(
    `/api/report-templates/${encodeURIComponent(id)}/publish?clinicId=${encodeURIComponent(clinicId)}`,
    { method: "POST" }
  );
}

export async function executeReport(
  clinicId: string,
  body: { templateId: string; patientId: string; parameters?: Record<string, string> }
) {
  return apiFetch<ReportRenderModel>(`/api/report-executions?clinicId=${encodeURIComponent(clinicId)}`, {
    method: "POST",
    body,
  });
}

/*
 File: frontend/my/src/features/report-builder/types.ts
 Description: DTO و اسکیمای قالب گزارش EMR
 Parent Dependencies: none
 */

export type ReportTemplateStatus = "Draft" | "Published" | 0 | 1;

export interface ReportTemplateSummary {
  id: string;
  clinicId: string;
  code: string;
  title: string;
  version: number;
  status: ReportTemplateStatus;
  createdByActor: string;
  updatedAt: string;
}

export interface ReportTemplateDetail extends ReportTemplateSummary {
  definitionJson: string;
  createdAt: string;
}

export interface ReportParameterDef {
  name: string;
  type: string;
  required: boolean;
}

export interface ReportDataSourceRef {
  key: string;
  sourceId: string;
}

export interface ReportTableColumnDef {
  key: string;
  header: string;
}

export interface ReportBlockDef {
  id: string;
  type: "text_template" | "table" | "chart" | "graph" | "ai_summary_stub" | string;
  title?: string;
  template?: string;
  binding?: string;
  columns?: ReportTableColumnDef[];
  chartType?: "bar" | "line" | "pie" | string;
  seriesBinding?: string;
  nodesBinding?: string;
  edgesBinding?: string;
  label?: string;
  piiPolicy?: string;
}

export interface ReportTemplateDefinition {
  version: number;
  parameters: ReportParameterDef[];
  dataSources: ReportDataSourceRef[];
  blocks: ReportBlockDef[];
}

export interface ReportChartPoint {
  label: string;
  value: number;
}

export interface ReportGraphNode {
  id: string;
  label: string;
}

export interface ReportGraphEdge {
  from: string;
  to: string;
  label?: string | null;
}

export interface ReportRenderColumn {
  key: string;
  header: string;
}

export interface ReportRenderBlock {
  id: string;
  type: string;
  title?: string | null;
  text?: string | null;
  rows?: Record<string, string>[] | null;
  series?: ReportChartPoint[] | null;
  nodes?: ReportGraphNode[] | null;
  edges?: ReportGraphEdge[] | null;
  status?: string | null;
  note?: string | null;
  chartType?: string | null;
  /** هدر فارسی ستون‌ها از binder — در نبود، از keys ردیف fallback */
  columns?: ReportRenderColumn[] | null;
}

export interface ReportRenderModel {
  templateId: string;
  templateCode: string;
  templateTitle: string;
  patientId: string;
  blocks: ReportRenderBlock[];
  dataSnapshot: Record<string, unknown>;
  skippedSources: string[];
  executedAtUtc: string;
}

export const APPROVED_SOURCE_IDS = [
  "patient.profile",
  "patient.form_responses",
  "patient.documents_meta",
  "patient.intake_flags",
  "patient.clinical_form_responses",
  "patient.open_visit_meta",
] as const;

export function emptyDefinition(): ReportTemplateDefinition {
  return {
    version: 1,
    parameters: [{ name: "patientId", type: "guid", required: true }],
    dataSources: [
      { key: "profile", sourceId: "patient.profile" },
      { key: "flags", sourceId: "patient.intake_flags" },
    ],
    blocks: [
      {
        id: "hdr",
        type: "text_template",
        title: "سربرگ",
        template: "بیمار: {{profile.fullName}} — پیش‌پذیرش: {{flags.intakeCompleted}}",
      },
      {
        id: "ai_stub",
        type: "ai_summary_stub",
        label: "خلاصهٔ هوشمند (غیرفعال — غیرقطعی)",
        piiPolicy: "deny",
      },
    ],
  };
}

export function isPublishedStatus(status: ReportTemplateStatus): boolean {
  return status === "Published" || status === 1;
}

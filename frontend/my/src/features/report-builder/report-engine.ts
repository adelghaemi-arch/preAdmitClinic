/*
 File: frontend/my/src/features/report-builder/report-engine.ts
 Description: اعتبارسنجی کلاینتی اسکیمای قالب گزارش EMR
 Parent Dependencies: types
 */

import { APPROVED_SOURCE_IDS, type ReportTemplateDefinition } from "./types";

const BLOCK_TYPES = new Set(["text_template", "table", "chart", "graph", "ai_summary_stub"]);

export function parseDefinitionJson(raw: string): ReportTemplateDefinition {
  const doc = JSON.parse(raw) as ReportTemplateDefinition;
  if (!doc || typeof doc !== "object") throw new Error("DefinitionJson نامعتبر است.");
  return doc;
}

export function validateDefinition(doc: ReportTemplateDefinition): string[] {
  const errors: string[] = [];
  if (!doc.version || doc.version < 1) errors.push("version باید ≥ ۱ باشد.");
  if (!Array.isArray(doc.blocks) || doc.blocks.length === 0) errors.push("حداقل یک بلوک لازم است.");

  const sourceKeys = new Set<string>();
  for (const ds of doc.dataSources ?? []) {
    if (!ds.key?.trim() || !ds.sourceId?.trim()) errors.push("dataSource ناقص است.");
    else if (!(APPROVED_SOURCE_IDS as readonly string[]).includes(ds.sourceId))
      errors.push(`منبع غیرمجاز: ${ds.sourceId}`);
    else if (sourceKeys.has(ds.key)) errors.push(`کلید منبع تکراری: ${ds.key}`);
    else sourceKeys.add(ds.key);
  }

  const blockIds = new Set<string>();
  for (const b of doc.blocks ?? []) {
    if (!b.id?.trim()) errors.push("شناسهٔ بلوک خالی است.");
    else if (blockIds.has(b.id)) errors.push(`بلوک تکراری: ${b.id}`);
    else blockIds.add(b.id);
    if (!BLOCK_TYPES.has(b.type)) errors.push(`نوع بلوک غیرمجاز: ${b.type}`);
    if (b.type === "text_template" && !b.template?.trim()) errors.push(`بلوک ${b.id}: template الزامی است.`);
    if (b.type === "table" && (!b.columns || b.columns.length === 0))
      errors.push(`بلوک ${b.id}: columns الزامی است.`);
    if (b.type === "ai_summary_stub" && b.piiPolicy && b.piiPolicy !== "deny")
      errors.push(`بلوک ${b.id}: piiPolicy باید deny باشد.`);
  }
  return errors;
}

export function stringifyDefinition(doc: ReportTemplateDefinition): string {
  return JSON.stringify(doc);
}

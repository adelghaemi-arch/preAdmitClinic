/*
 File: frontend/my/src/features/v2/roster.ts
 Description: Parse the pilot roster template without persistent browser storage
 Parent Dependencies: xlsx, V2 API DTOs
*/
import type { ImportRow } from "./api";

const keys = ["nationalId", "mobile", "firstName", "lastName", "personnelCode", "birthDate", "gender"] as const;
export async function readRoster(file: File): Promise<ImportRow[]> {
  if (file.size > 4 * 1024 * 1024) throw new Error("file_too_large");
  const xlsx = await import("xlsx");
  const workbook = xlsx.read(await file.arrayBuffer(), { type: "array", sheetRows: 1002, cellFormula: false, cellHTML: false });
  const worksheet = workbook.Sheets[workbook.SheetNames[0]];
  if (!worksheet) throw new Error("missing_sheet");
  const rows = xlsx.utils.sheet_to_json<Record<string, unknown>>(worksheet, { raw: false, defval: "" });
  if (rows.length === 0 || rows.length > 1000) throw new Error("invalid_row_count");
  for (const required of keys.slice(0, 4))
    if (!(required in rows[0])) throw new Error("invalid_columns");
  return rows.map(row => {
    const value = (key: typeof keys[number]) => String(row[key] ?? "").trim();
    return { nationalId: value("nationalId"), mobile: value("mobile"), firstName: value("firstName"), lastName: value("lastName"),
      personnelCode: value("personnelCode") || undefined, birthDate: value("birthDate") || undefined, gender: value("gender") || undefined };
  });
}

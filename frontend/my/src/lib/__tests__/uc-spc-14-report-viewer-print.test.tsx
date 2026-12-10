/*
 File: frontend/my/src/lib/__tests__/uc-spc-14-report-viewer-print.test.tsx
 Description: UC-SPC-14 — دکمه چاپ داخل مودال ReportViewer (ضد بن‌بست overlay)
 Parent Dependencies: ReportViewer, @testing-library/react
 */

import { cleanup, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { ReportViewer } from "@/features/report-builder/viewer/ReportViewer";
import { PRINTABLE_REPORT_SHEET_ID } from "@/features/report-builder/print-report-sheet";
import type { ReportRenderModel } from "@/features/report-builder/types";

afterEach(() => cleanup());

const sampleModel: ReportRenderModel = {
  templateId: "t1",
  templateCode: "emr-basic",
  templateTitle: "گزارش پایه",
  patientId: "p1",
  blocks: [{ id: "hdr", type: "text_template", title: "سربرگ", text: "نمونه" }],
  dataSnapshot: {},
  skippedSources: [],
  executedAtUtc: new Date().toISOString(),
};

describe("UC-SPC-14 print UX", () => {
  it("دکمه چاپ داخل مودال و جزیرهٔ printable-report-sheet موجود است", () => {
    render(<ReportViewer model={sampleModel} onClose={() => undefined} />);
    expect(screen.getByRole("button", { name: /چاپ/ })).toBeTruthy();
    expect(document.getElementById(PRINTABLE_REPORT_SHEET_ID)).toBeTruthy();
  });
});

/*
 File: frontend/my/src/lib/__tests__/uc-spc-14-report-viewer-print.test.tsx
 Description: UC-SPC-14 — letterhead سند بالینی، هدر فارسی جدول، stub خارج از چاپ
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
  templateTitle: "گزارش پایه EMR",
  patientId: "p1",
  blocks: [
    { id: "hdr", type: "text_template", title: "سربرگ", text: "وضعیت پیش‌پذیرش: true" },
    {
      id: "ans",
      type: "table",
      title: "پیش‌پذیرش",
      columns: [
        { key: "label", header: "سؤال" },
        { key: "value", header: "مقدار" },
      ],
      rows: [{ label: "حساسیت", value: "ندارد" }],
    },
    {
      id: "ai",
      type: "ai_summary_stub",
      title: "خلاصهٔ هوشمند",
      text: "خلاصهٔ هوشمند",
      status: "disabled_stub",
    },
  ],
  dataSnapshot: {
    profile: {
      fullName: "علی رضایی",
      nationalId: "0012345678",
      age: 42,
      gender: "مرد",
      assignedPathwayTitle: "چکاپ پایه",
    },
  },
  skippedSources: [],
  executedAtUtc: new Date().toISOString(),
};

describe("UC-SPC-14 clinical report UI", () => {
  it("دکمه چاپ و جزیرهٔ printable-report-sheet موجود است", () => {
    render(<ReportViewer model={sampleModel} onClose={() => undefined} />);
    expect(screen.getByRole("button", { name: /چاپ/ })).toBeTruthy();
    expect(document.getElementById(PRINTABLE_REPORT_SHEET_ID)).toBeTruthy();
  });

  it("letterhead هویت بیمار را از dataSnapshot نشان می‌دهد", () => {
    render(<ReportViewer model={sampleModel} onClose={() => undefined} />);
    expect(screen.getByText(/نفس · گزارش بالینی/)).toBeTruthy();
    expect(screen.getByText("علی رضایی")).toBeTruthy();
    expect(screen.getByText("چکاپ پایه")).toBeTruthy();
  });

  it("هدر جدول فارسی از columns است نه کلید خام", () => {
    render(<ReportViewer model={sampleModel} onClose={() => undefined} />);
    expect(screen.getByRole("columnheader", { name: "سؤال" })).toBeTruthy();
    expect(screen.getByRole("columnheader", { name: "مقدار" })).toBeTruthy();
    expect(screen.queryByRole("columnheader", { name: "label" })).toBeNull();
  });

  it("stub هوشمند کلاس no-print دارد", () => {
    const { container } = render(<ReportViewer model={sampleModel} onClose={() => undefined} />);
    const stub = Array.from(container.querySelectorAll(".no-print")).find((el) =>
      el.textContent?.includes("خلاصهٔ هوشمند")
    );
    expect(stub).toBeTruthy();
  });
});

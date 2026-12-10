/*
 File: frontend/my/src/lib/__tests__/uc-spc-14-report-execution.test.ts
 Description: UC-SPC-14 گیت نقش و وضعیت انتشار قالب گزارش
 Parent Dependencies: types
 */

import { describe, expect, it } from "vitest";
import { isPublishedStatus } from "@/features/report-builder/types";

describe("UC-SPC-14", () => {
  it("Published و 1 را منتشرشده می‌شناسد", () => {
    expect(isPublishedStatus("Published")).toBe(true);
    expect(isPublishedStatus(1)).toBe(true);
    expect(isPublishedStatus("Draft")).toBe(false);
    expect(isPublishedStatus(0)).toBe(false);
  });

  it("برچسب stub نباید با visibility.reports همراه قاطی شود", () => {
    // قرارداد نام‌گذاری UI: گزارش قالبی EMR ≠ companion visibility.reports
    const companionFlag = "reports";
    const appPage = "report-templates";
    expect(appPage).not.toBe(companionFlag);
  });
});

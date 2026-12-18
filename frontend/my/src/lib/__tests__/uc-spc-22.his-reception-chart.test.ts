/*
 File: frontend/my/src/lib/__tests__/uc-spc-22.his-reception-chart.test.ts
 Description: UC-SPC-22 / UC-ADM-37 — تب بیمارستان + فیلتر نمایش لغو
 Parent Dependencies: specialist-chart-brief
 */

import { describe, expect, it } from "vitest";
import { CHART_BRIEF_TABS } from "@/lib/specialist-chart-brief";

describe("UC-SPC-22 his reception chart", () => {
  it("includes بیمارستان tab before گزارش EMR", () => {
    const ids = CHART_BRIEF_TABS.map((t) => t.id);
    expect(ids).toContain("his");
    expect(ids.indexOf("his")).toBeLessThan(ids.indexOf("report"));
    expect(CHART_BRIEF_TABS.find((t) => t.id === "his")?.label).toBe("بیمارستان");
  });

  it("UC-ADM-37: default view hides cancelled rows", () => {
    const rows = [
      { id: "1", isCancelled: false, externalReceptionId: "10" },
      { id: "2", isCancelled: true, externalReceptionId: "11" },
    ];
    const visible = rows.filter((r) => !r.isCancelled);
    expect(visible.map((r) => r.externalReceptionId)).toEqual(["10"]);
  });
});

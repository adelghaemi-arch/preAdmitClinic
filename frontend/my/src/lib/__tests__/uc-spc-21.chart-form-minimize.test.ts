/*
 File: frontend/my/src/lib/__tests__/uc-spc-21.chart-form-minimize.test.ts
 Description: یونیت UC-SPC-21 — ماشین حالت پنل فرم روی پرونده و مینیمایز با flush
 Parent Dependencies: lib/clinical-chart-form-session
 */

import { describe, expect, it } from "vitest";
import {
  closeChartForm,
  createIdleChartFormSession,
  expandChartForm,
  minimizeChartForm,
  shouldShowChartFormDock,
  switchChartFormPatient,
} from "@/lib/clinical-chart-form-session";

describe("UC-SPC-21", () => {
  it("idle → expanded با formId و عنوان", () => {
    const idle = createIdleChartFormSession(10);
    const expanded = expandChartForm(idle, "form-guid", "معاینه قلب", 10);
    expect(expanded.mode).toBe("expanded");
    expect(expanded.formId).toBe("form-guid");
    expect(expanded.formTitle).toBe("معاینه قلب");
    expect(shouldShowChartFormDock(expanded)).toBe(false);
  });

  it("مینیمایز فقط پس از flush موفق؛ داک پیدا شود", () => {
    const expanded = expandChartForm(createIdleChartFormSession(1), "f1", "ECG", 1);
    const blocked = minimizeChartForm(expanded, false);
    expect(blocked.mode).toBe("expanded");
    expect(shouldShowChartFormDock(blocked)).toBe(false);

    const ok = minimizeChartForm(expanded, true);
    expect(ok.mode).toBe("minimized");
    expect(shouldShowChartFormDock(ok)).toBe(true);
  });

  it("ادامه از داک → expanded با همان formId", () => {
    const minimized = minimizeChartForm(
      expandChartForm(createIdleChartFormSession(2), "f2", "ویزیت", 2),
      true
    );
    const resumed = expandChartForm(minimized, minimized.formId!, minimized.formTitle, 2);
    expect(resumed.mode).toBe("expanded");
    expect(resumed.formId).toBe("f2");
    expect(shouldShowChartFormDock(resumed)).toBe(false);
  });

  it("بستن پنل → idle و بدون داک", () => {
    const closed = closeChartForm(5);
    expect(closed.mode).toBe("idle");
    expect(closed.formId).toBeNull();
    expect(shouldShowChartFormDock(closed)).toBe(false);
  });

  it("Nx2: تعویض بیمار با dirty و flush ناموفق بلاک می‌شود", () => {
    const session = expandChartForm(createIdleChartFormSession(3), "f3", "فرم", 3);
    const blocked = switchChartFormPatient(session, 99, { dirty: true, flushOk: false });
    expect(blocked.ok).toBe(false);
    expect(blocked.state.patientLocalId).toBe(3);
    expect(blocked.state.mode).toBe("expanded");
  });

  it("تعویض بیمار پس از flush موفق → idle برای بیمار جدید", () => {
    const session = expandChartForm(createIdleChartFormSession(3), "f3", "فرم", 3);
    const next = switchChartFormPatient(session, 99, { dirty: true, flushOk: true });
    expect(next.ok).toBe(true);
    expect(next.state.mode).toBe("idle");
    expect(next.state.patientLocalId).toBe(99);
  });

  it("بدون formId فعال، مینیمایز پس از flush به idle می‌رود نه داک خالی", () => {
    const openQueue = expandChartForm(createIdleChartFormSession(7), "", "انتخاب فرم", 7);
    expect(openQueue.formId).toBeNull();
    const after = minimizeChartForm(openQueue, true);
    expect(after.mode).toBe("idle");
    expect(shouldShowChartFormDock(after)).toBe(false);
  });
});

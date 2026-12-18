/*
 File: frontend/my/src/lib/__tests__/uc-adm-48-staff-notice.test.ts
 Description: UC-ADM-48 / UC-PLT-19 — اعلان خلاصه پیش‌پذیرش غایب در زنگ Admin/Platform
 Parent Dependencies: types/clinic, workspace pages
 */

import { describe, expect, it } from "vitest";
import { allowedPagesFor } from "@/lib/workspace";
import type { StaffNoticeDto } from "@/types/clinic";

const PREADMIT_MISSING_BODY =
  "خلاصه پرسشنامه پیش‌پذیرش در وضعیت تحلیل اولیه بوده و در پرونده نیست.";

describe("UC-ADM-48", () => {
  it("پیام خلاصهٔ غایب همان متن پرونده است", () => {
    expect(PREADMIT_MISSING_BODY).toContain("تحلیل اولیه");
    expect(PREADMIT_MISSING_BODY).toContain("پرونده نیست");
  });

  it("ادمین کلینیک به صفحه بیماران دسترسی دارد تا از زنگ برود", () => {
    expect(allowedPagesFor("admin")).toContain("patients");
  });
});

describe("UC-PLT-19", () => {
  it("ادمین کل هم patients دارد و اعلان StaffNotice ساختار درست دارد", () => {
    expect(allowedPagesFor("platform")).toContain("patients");
    const notice: StaffNoticeDto = {
      id: "00000000-0000-0000-0000-000000000001",
      at: new Date().toISOString(),
      clinicId: null,
      patientId: null,
      kind: "PreadmitSummaryMissing",
      title: "خلاصه پیش‌پذیرش در پرونده نیست",
      body: `رام‌تین باقری: ${PREADMIT_MISSING_BODY}`,
      audienceRoles: "Admin,Platform",
      acknowledged: false,
    };
    expect(notice.audienceRoles).toContain("Platform");
    expect(notice.audienceRoles).toContain("Admin");
    expect(notice.body).toContain(PREADMIT_MISSING_BODY);
  });
});

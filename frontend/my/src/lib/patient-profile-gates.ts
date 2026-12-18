/*
 File: frontend/my/src/lib/patient-profile-gates.ts
 Description: گیت نقش برای ویرایش هویت و سوابق پروفایل بیمار
 Parent Dependencies: types/clinic
 */

import type { WorkspaceRole } from "@/types/clinic";

/**
 * ویرایش هویت / سوابق تغییرات پروفایل — فقط وقتی UI ادمین است و JWT هم Admin/Platform دارد.
 * پزشک (حتی با سوئیچ نمایش) نباید دکمه ببیند.
 */
export function canEditClinicPatientProfile(
  role: WorkspaceRole | string,
  jwtIsAdminOrPlatform = false
): boolean {
  return (role === "admin" || role === "platform") && jwtIsAdminOrPlatform;
}

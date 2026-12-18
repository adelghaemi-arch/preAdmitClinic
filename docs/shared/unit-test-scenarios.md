/*
 File: docs/shared/unit-test-scenarios.md
 Description: کاتالوگ سناریوهای Unit Test (BE/FE) و API smoke هم‌تراز ۵۳ یوزکیس v1
 Parent Dependencies: docs/processes/use-cases, .cursorrules §4.1, pre-release-test-matrix.md
*/

> **مسیر:** [مستندات — ایندکس](../README.md) › [Shared](README.md) › unit-test-scenarios  
> **پدر:** [Shared](README.md)

# کاتالوگ سناریوهای Unit Test — نسخهٔ ۱

این سند **۱:۱** با یوزکیس‌های v1 در [`../processes/use-cases/`](../processes/use-cases/) نگاشت شده است. برای هر `UC-*` مسیر تست بک‌اند (`*Service` + mock repository)، تست فرانت (Vitest / گیت UI) و در صورت نیاز smoke HTTP ثبت می‌شود.

| سند | نقش | مخاطب |
|-----|------|--------|
| [`pre-release-test-matrix.md`](pre-release-test-matrix.md) | QA قبل‌از‌انتشار | اجرای **دستی** Pass/Fail روی env واقعی |
| **این سند** | CI / توسعه | تست **خودکار** Unit (+ smoke محدود Auth) |

**چرخه اجباری:** [`.cursorrules` §4.1](../../.cursorrules) — Create UC → Document UC → Full Tests. جزئیات نام‌گذاری: [`.cursor/rules/testing-unit.mdc`](../../.cursor/rules/testing-unit.mdc).

**وضعیت:** اسکلت و تست‌های خودکار v1 پیاده‌سازی شده‌اند (`dotnet test` روی `Nabz.Infrastructure.Tests` / `Nabz.Api.Tests`؛ `npm run test:run` فرانت). مسیرهای جدول ممکن است چند UC را در یک فایل گروهی پوشش دهند (مثلاً `uc-own.test.ts`).

**ستون‌ها**

| ستون | معنی |
|------|------|
| `UT-BE-*` | شناسه سناریوی Unit سرویس |
| `UT-FE-*` | شناسه سناریوی Unit فرانت |
| `SMK-API-*` | smoke HTTP (`Nabz.Api.Tests`)； `—` اگر غیرضروری |
| سناریوها | مسیر اصلی + جایگزین/استثنا (`Na` / `Nx`) از سند نقش |

**مرجع یوزکیس:** [`00-actors-and-system.md`](../processes/use-cases/00-actors-and-system.md)

---

## ۱ — Owner (سلامتجو)

مرجع: [`01-owner.md`](../processes/use-cases/01-owner.md)

| UC-ID | UT-BE | UT-FE | SMK-API | سناریوها | فایل تست بک (expected) | فایل تست فرانت (expected) |
|-------|-------|-------|---------|----------|------------------------|---------------------------|
| UC-OWN-01 | UT-BE-OWN-01 | UT-FE-OWN-01 | SMK-API-OWN-01 | اصلی؛ **2x** شماره ثبت‌نشده؛ **4x** کد غلط/منقضی؛ UI دمو فقط با FixedOtp (`otp/mode`) | `…/Owner/UcOwn01_AuthOtpTests.cs` | `frontend/my/src/lib/__tests__/uc-own.test.ts` |
| UC-OWN-02 | UT-BE-OWN-02 | UT-FE-OWN-02 | SMK-API-OWN-02 | اصلی (snapshot وضعیت ثبت/پیش‌پذیرش) | `…/Owner/UcOwn02_IntakeSnapshotTests.cs` | `frontend/my/src/lib/__tests__/uc-own.test.ts` |
| UC-OWN-03 | UT-BE-OWN-03 | UT-FE-OWN-03 | — | اصلی؛ **2x** زیر ageMin؛ **2a** بدون draft→prefill (نام/سکونت/تولد/تاهل)؛ hydrate سرور بر prefill؛ draft خالی پروفایل را نپوشاند؛ **3x** غیر-self؛ فیلتر تاهل/سن≥۵۰ | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcOwn03_04_FormResponseTests.cs` (+ ADM-19 evaluator) | `frontend/my/src/lib/__tests__/uc-form-engine.test.ts`؛ `frontend/my/src/lib/__tests__/uc-own-03-hydrate.test.ts` |
| UC-OWN-04 | UT-BE-OWN-04 | UT-FE-OWN-04 | — | اصلی؛ **3x** شکست اعتبارسنجی؛ مهر سروری `formDate` + نادیده گرفتن مقدار کلاینت | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcOwn03_04_FormResponseTests.cs` | `frontend/my/src/lib/__tests__/uc-form-engine.test.ts`؛ `frontend/my/src/lib/__tests__/uc-own.test.ts` |
| UC-OWN-05 | UT-BE-OWN-05 | UT-FE-OWN-05 | — | اصلی؛ گالری بدون capture + زوم/layout؛ **2a** هم‌زمان ضدتقلب (UC-OWN-09)؛ hydrate قبل از photo gate؛ حفظ adjust با تغییر fraudWatch | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcOwn05_PatientPhotoTests.cs` | `frontend/my/src/lib/__tests__/uc-own-05-portrait-gallery.test.tsx`؛ `frontend/my/src/lib/__tests__/uc-own-05-photo-gate-hydrate.test.tsx` |
| UC-OWN-06 | UT-BE-OWN-06 | UT-FE-OWN-06 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcOwn06_IntakeDocGroupTests.cs` | `frontend/my/src/lib/__tests__/uc-own.test.ts` |
| UC-OWN-07 | UT-BE-OWN-07 | UT-FE-OWN-07 | — | اصلی؛ **1x** سقف فایل | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcOwn07_IntakeDocFilesTests.cs` | `frontend/my/src/lib/__tests__/uc-own.test.ts` |
| UC-OWN-08 | UT-BE-OWN-08 | UT-FE-OWN-08 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcOwn08_RemoveIntakeDocTests.cs` | `frontend/my/src/lib/__tests__/uc-own.test.ts` |
| UC-OWN-09 | UT-BE-OWN-09 | UT-FE-OWN-09 | SMK-API-OWN-09 | اصلی + پوشش NBZ1 / blob الزامی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcOwn05_11_EvidenceAndSessionTests.cs` · `Security/FraudFrameWireCodecTests.cs` | `frontend/my/src/lib/__tests__/uc-own-09-fraud-wire.test.ts` |
| UC-OWN-10 | UT-BE-OWN-10 | UT-FE-OWN-10 | — | اصلی RecordGps؛ آستانه/دو تریگر/idempotent در FE | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcOwn05_11_EvidenceAndSessionTests.cs` (`UC_OWN_10_*`) | `frontend/my/src/lib/__tests__/owner-gps-watch.test.ts` |
| UC-OWN-11 | UT-BE-OWN-11 | UT-FE-OWN-11 | — | اصلی (revoke خود / سایر نشست‌ها) | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Owner/UcOwn11_RevokeSessionTests.cs` | `frontend/my/src/lib/__tests__/uc-own.test.ts` |
| UC-OWN-14 | UT-BE-OWN-14 | UT-FE-OWN-14 | — | itinerary در snapshot؛ confirm خارج از ترتیب؛ idempotent؛ **Na1** پیش‌پذیرش ناقص | `…/Owner/UcOwn14_PathwayItineraryTests.cs` | `frontend/my/src/lib/__tests__/uc-own-14.pathway-itinerary.test.ts` |

**Smoke مشترک Owner/SUP:** `backend/tests/Nabz.Api.Tests/Smoke/AuthOtpSmokeTests.cs` (MSSQL لوکال + Migrate + FixedOtp؛ بدون SMS)

---

## ۲ — Specialist (پزشک) — ۶ UC

مرجع: [`02-specialist.md`](../processes/use-cases/02-specialist.md)

| UC-ID | UT-BE | UT-FE | SMK-API | سناریوها | فایل تست بک (expected) | فایل تست فرانت (expected) |
|-------|-------|-------|---------|----------|------------------------|---------------------------|
| UC-SPC-01 | UT-BE-SPC-01 | UT-FE-SPC-01 | — | اصلی؛ **2a** فهرست خالی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc01_06_PatientChartTests.cs` | `frontend/my/src/lib/__tests__/uc-spc.test.ts` + `uc-spc-directory-chart.test.ts` |
| UC-SPC-02 | UT-BE-SPC-02 | UT-FE-SPC-02 | — | اصلی؛ موبایل/کدملی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc01_06_PatientChartTests.cs` | `frontend/my/src/lib/__tests__/uc-spc-directory-chart.test.ts` |
| UC-SPC-03 | UT-BE-SPC-03 | UT-FE-SPC-03 | — | اصلی؛ **2a** عدم یافت با کد ملی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc01_06_PatientChartTests.cs` | `frontend/my/src/lib/__tests__/uc-spc.test.ts` |
| UC-SPC-04 | UT-BE-SPC-04 | UT-FE-SPC-04 | — | اصلی + نگاه سریع تب‌ها؛ **Na3** بدون ویرایش هویت برای پزشک | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc01_06_PatientChartTests.cs` | `frontend/my/src/lib/__tests__/uc-spc-directory-chart.test.ts`؛ `uc-spc-04.chart-brief-density.test.ts`؛ `uc-spc-04.no-profile-edit.test.ts` |
| UC-SPC-05 | UT-BE-SPC-05 | UT-FE-SPC-05 | — | اصلی؛ **2a** draft پنهان؛ اولویت flags | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc01_06_PatientChartTests.cs` | `frontend/my/src/lib/__tests__/uc-spc-directory-chart.test.ts` |
| UC-SPC-06 | UT-BE-SPC-06 | UT-FE-SPC-06 | — | اصلی؛ **2a** بدون مدرک/عکس | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Specialist/UcSpc01_06_PatientChartTests.cs` | `frontend/my/src/lib/__tests__/uc-spc-directory-chart.test.ts` |
| UC-SPC-07…13 | UT-BE-SPC-07…13 | UT-FE-SPC-09/11/12 | SMK-API-SPC-07 Forbid؛ SMK-API-ADM-27 | ۷/۸ بازنشسته (Forbid)؛ ۹…۱۳ تکمیل؛ ADM-27 طراحی کلینیک | `…/Specialist/UcSpc07_13_ClinicalFormsTests.cs` | `frontend/my/src/lib/__tests__/uc-spc-clinical-forms.test.ts` |
| UC-SPC-10 (submit gate) | — | UT-FE-SPC-10-submit | — | validate قبل از Submitted؛ پیام API ۴۰۰ | — | `uc-spc-10.clinical-submit-validate.test.ts` |
| UC-SPC-15…17 | UT-BE-SPC-15/16 | UT-FE-SPC-17 | SMK-API-SPC-16 | chart summaries؛ close visit؛ nav clinical-forms | `…/Specialist/UcSpc15_17_ClinicalUnifyTests.cs` | `frontend/my/src/lib/__tests__/uc-spc.test.ts` |
| UC-SPC-18 / UC-ADM-30 | UT-BE-SPC-18 | UT-FE-SPC-18 | — | seed ویزیت Clinical؛ resolve آرایه CodingJson؛ visibility جنس | `…/Specialist/UcSpc18_VisitClinicalCatalogTests.cs` | `frontend/my/src/lib/__tests__/uc-spc-18.visit-clinical-catalog.test.ts` |
| UC-SPC-19/20 · UC-ADM-31 | UT-BE-SPC-19/20 | UT-FE-SPC-20 | — | override IncludeAudienceHidden؛ صف specialtyMatch؛ تگ seed | `…/Specialist/UcSpc19_20_OverrideAndSpecialtyTests.cs` | `frontend/my/src/lib/__tests__/uc-spc-19-20.clinical-ux.test.ts` |
| UC-SPC-21 | — | UT-FE-SPC-21 | — | idle/expanded/minimized؛ flush قبل از minimize؛ شکست flush → عدم collapse؛ داک؛ تعویض بیمار | — (draft سرور همان UC-SPC-10) | `frontend/my/src/lib/__tests__/uc-spc-21.chart-form-minimize.test.ts` |
| UC-SPC-22 | UT-BE-SPC-22 | UT-FE-SPC-22 | SMK-API-SPC-22 | ListByPatient per Person؛ Na بدون بیمار؛ فیلتر لغو؛ تب بیمارستان | `…/Specialist/UcSpc22_HisReceptionChartTests.cs` · `…/Smoke/HisReceptionSmokeTests.cs` | `frontend/my/src/lib/__tests__/uc-spc-22.his-reception-chart.test.ts` |
| UC-SPC-23 | UT-BE-SPC-23 | UT-FE-SPC-23 | SMK-API-SPC-23 | attach/detach روی visit باز؛ بسته → خطا؛ Owner 403 | `…/Specialist/UcSpc23_AttachHisReceptionTests.cs` · `…/Smoke/HisWave5SmokeTests.cs` | `uc-spc-23.attach-his-reception.test.ts` |
| UC-ADM-32/33/34/35 | UT-BE-ADM-32 | UT-FE-ADM-32 | SMK-API-ADM-35 | کاتالوگ بیمه؛ mapper ویو+نرمال؛ staging؛ reconciliation چهارسطل؛ Enrich-only (بدون ساخت عضو؛ Source حفظ)؛ Na2 inactive؛ import Source=excel | `…/Admin/UcAdm32_34_HisInsuranceTests.cs` · `UcAdm32_HisViewMapperAndNormTests.cs` · `…/Smoke/HisReconciliationSmokeTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-32.his-insurance.test.ts` |
| UC-ADM-36 | UT-BE-ADM-36 | UT-FE-ADM-36 | SMK-API-ADM-36 | HisReception multi-visit؛ سقف؛ بدون ساخت عضو؛ لیست بدون لغو | `…/Admin/UcAdm36_HisReceptionTests.cs` · `…/Smoke/HisReceptionSmokeTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-36.his-reception.test.ts` |
| UC-ADM-37 | UT-BE-ADM-37 | UT-FE-ADM-37 | SMK-API-ADM-37 | همان ListByPatient برای Admin؛ Owner 403 | هم‌مسیر SPC-22 | `uc-spc-22.his-reception-chart.test.ts` |
| UC-ADM-38 | UT-BE-ADM-38 | UT-FE-ADM-38 | SMK-API-ADM-38 | sync کاتالوگ per kind؛ Owner 403 | `…/Admin/UcAdm38_39_HisCatalogAndResultsTests.cs` · `HisWave5SmokeTests.cs` | `uc-adm-38-39.his-catalog.test.ts` |
| UC-ADM-39 | UT-BE-ADM-39 | UT-FE-ADM-39 | SMK-API-ADM-39 | seed results + Warning؛ list per patient receptions | همان ADM-38/39 · `HisWave5SmokeTests.cs` | `uc-adm-38-39.his-catalog.test.ts` |
| UC-ADM-40/41 | UT-BE-ADM-40/41 | UT-FE-ADM-40 | SMK-API-ADM-40 | سقف+پین+auto؛ سطح V2 schedule | `UcAdm40_41_ContractScheduleTests.cs` · `HisWave6SmokeTests.cs` | `uc-adm-40-41.day-bridge.test.ts` |
| UC-OWN-15/SPC-24 | UT-BE-day | UT-FE-OWN-15/SPC-24 | SMK-W7 | چک‌این/فراخوان روز + Guid | `Wave7DayBridgeSmokeTests.cs` | `uc-own-15…` · `uc-spc-24…` |
| UC-OWN-16 | — | UT-FE-OWN-16 | — | رضایت fraud | — | `uc-own-16.fraud-consent.test.ts` |
| UC-SPC-25 | — | UT-FE-SPC-25 | — | خلاصه ریسک | — | `uc-spc-25.risk-brief.test.ts` |
| UC-SPC-26 | — | UT-FE-SPC-26 | — | toggle select/yn؛ حافظهٔ محلی متن؛ conceptKey | — | `uc-spc-26.clinical-field-ux.test.ts` |
| UC-SPC-27 | — | UT-FE-SPC-27 | — | wizard/flat pref؛ clamp؛ filter بخش خالی | — | `uc-spc-27.clinical-form-view-mode.test.ts` |
| UC-ADM-43 | UT-BE-funnel | UT-FE-ADM-43 | — | KPI تأخیر قیف | `ContractService.GetFunnelStats` | `uc-adm-43.funnel-kpi.test.ts` |
| UC-ADM-44 | UT-BE-PACS | UT-FE-ADM-44 | SMK-PACS | اسکلت PACS خالی | `PacsStudyService` | `uc-adm-44.pacs-skeleton.test.ts` |
| UC-CMP-01 | — | UT-FE-CMP-01 | — | Companion Lite + نوتیف | — | `uc-cmp-01.companion-lite.test.ts` |
| UC-RCP-03/05/07 | UT-BE-RCP-03/05/07 | UT-FE-RCP-W8 | SMK-API-W8-OPS | checkin-new + reorder + assign؛ Owner 403؛ فلگ writable | `UcRcp03_05_07_OpsWritableTests.cs` · `Wave8OpsWritableSmokeTests.cs` | `uc-rcp-03-05-07.ops-writable.test.ts` |
| UC-CMP-02/07 · OWN-17 | UT-BE-CMP-02/07 | UT-FE-CMP-02/07 | SMK-API-W9-CMP | لینک QR؛ manage check-in؛ follow رد | `UcCmp02_07_CompanionOpsTests.cs` · `Wave9CompanionOpsSmokeTests.cs` | `uc-cmp-02-07.companion-ops.test.ts` |
| UC-ADM-42 / OWN-15 / SPC-24 | UT-BE-DAY | — | SMK-API-SPC-24 | ensure/check-in/call | `UcSpc24_Own15_DayOfVisitTests.cs` | — |
| UC-SPC-14 (clinical src) | UT-BE-SPC-14-clin | UT-FE-SPC-14-src | SMK-API-SPC-14 | clinical_form_responses + Admin skip + empty visit | `…/Specialist/UcSpc14_ReportExecutionTests.cs` | `frontend/my/src/features/report-builder` / `uc-spc.test.ts` |
| UC-SPC-14 | UT-BE-SPC-14 | UT-FE-SPC-14 | SMK-API-SPC-14 | اجرای گزارش قالبی؛ Draft رد؛ Admin skip؛ stub؛ چاپ در مودال؛ **columns** روی table؛ letterhead FE | `…/Specialist/UcSpc14_ReportExecutionTests.cs` · `…/Smoke/ReportExecutionSmokeTests.cs` | `frontend/my/src/lib/__tests__/uc-spc-14-report-execution.test.ts`؛ `uc-spc-14-report-viewer-print.test.tsx` |
| UC-ADM-27 | UT-BE-ADM-27 | — | — | فرم بالینی کلینیک؛ Specialist نمی‌تواند mutate کند | همان `UcSpc07_13_ClinicalFormsTests.cs` | — |
| UC-ADM-28 | UT-BE-ADM-28 | UT-FE-ADM-28 | — | upsert Draft + رد منبع غیرمجاز + قفل Published | `…/Admin/UcAdm28_29_ReportTemplatesTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-28-report-templates.test.ts` |
| UC-ADM-29 | UT-BE-ADM-29 | — | — | publish + audit | همان `UcAdm28_29_ReportTemplatesTests.cs` | — |

---

## ۳ — Admin (ادمین کلینیک)

مرجع: [`03-admin.md`](../processes/use-cases/03-admin.md)

| UC-ID | UT-BE | UT-FE | SMK-API | سناریوها | فایل تست بک (expected) | فایل تست فرانت (expected) |
|-------|-------|-------|---------|----------|------------------------|---------------------------|
| UC-ADM-01 | UT-BE-ADM-01 | UT-FE-ADM-01 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm01_CreateContractTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-22 | UT-BE-ADM-22 | UT-FE-ADM-22 | — | اصلی؛ **1x** عنوان کوتاه؛ **2x** قرارداد ناموجود؛ آپلود لوگوی شریک + رد MIME | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm01_08_ContractTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-22.update-contract.test.ts` |
| UC-ADM-24 | UT-BE-ADM-24 | UT-FE-ADM-24 | — | Active↔Inactive؛ فعال از Draft؛ **1x** ناموجود؛ **2x** وضعیت غیرمجاز؛ فیلتر لیست FE | `…/Admin/UcAdm24_SetContractStatusTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-24.contract-status.test.ts` |
| UC-ADM-25 | UT-BE-ADM-25 | UT-FE-ADM-25 | — | ایجاد/ویرایش/غیرفعال؛ sync عنوان مسیر؛ **1x** کد تکراری/عنوان خالی؛ **2x** کلینیک دیگر؛ ناوبری rooms + فیلتر فعال FE | `…/Admin/UcAdm25_ClinicStationCatalogTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-25.clinic-stations.test.ts` |
| UC-ADM-26 | UT-BE-ADM-26 | UT-FE-ADM-26 | — | submitted-form + PDF با fake Chromium؛ HTML بدون همکار سازمانی؛ **1x/2x/3x**؛ گیت دکمه FE؛ brand | `…/Admin/UcAdm26_MemberSubmittedFormTests.cs` + `UcAdm26_IntakePdfChromiumTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-26.intake-pdf.test.ts` |
| UC-ADM-02 | UT-BE-ADM-02 | UT-FE-ADM-02 | — | اصلی؛ **1x** بدون کدملی؛ **1x** کدملی نامعتبر | `…/Admin/UcAdm01_08_ContractTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-03 | UT-BE-ADM-03 | UT-FE-ADM-03 | — | اصلی؛ **2x** خطای منبع sync | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm03_ContractApiSyncTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-04 | UT-BE-ADM-04 | UT-FE-ADM-04 | — | اصلی؛ **2a** تکراری؛ نام پدر/بازدید؛ گروه=کد مسیر؛ مپ هدر FE | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm01_08_ContractTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-04.excel-header-map.test.ts` |
| UC-ADM-04b | UT-BE-ADM-04b | UT-FE-ADM-04b | — | حذف قبل از پیش‌پذیرش؛ **2y** رد پس از لینک/پذیرش؛ خروجی گزارش `.xlsx` + تاریخ شمسی + کدملی/موبایل متن | `…/Admin/UcAdm01_08_ContractTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-04b.member-delete-guard.test.ts` · `uc-adm-04b.contract-report-excel.test.ts` |
| UC-ADM-05 | UT-BE-ADM-05 | UT-FE-ADM-05 | — | اصلی؛ اولویت؛ پیش‌فرض؛ override matched؛ recheck preview/apply؛ reorder FE | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm01_08_ContractTests.cs` (مسیر سلامتی) | `frontend/my/src/lib/__tests__/uc-adm-05.pathway-buckets.test.ts` |
| UC-ADM-05b | UT-BE-ADM-05b | UT-FE-ADM-05b | — | کتابخانه مسیر؛ attach/stats/delete گارد | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm05b_PathwayLibraryRuleTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-06 | UT-BE-ADM-06 | UT-FE-ADM-06 | — | اصلی (دعوت گروهی؛ FixedOtp بدون SMS) | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm06_BulkInviteSmsTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-07 | UT-BE-ADM-07 | UT-FE-ADM-07 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm07_OnboardingFunnelTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-08 | UT-BE-ADM-08 | UT-FE-ADM-08 | — | اصلی؛ **2x** داده عضو ناقص | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm08_AdmitMemberTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-09 | UT-BE-ADM-09 | UT-FE-ADM-09 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm09_UpsertFormTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-10 | UT-BE-ADM-10 | UT-FE-ADM-10 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm10_PublishFormTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-11 | UT-BE-ADM-11 | UT-FE-ADM-11 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm11_ReorderFormItemsTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-12 | UT-BE-ADM-12 | UT-FE-ADM-12 | — | اصلی؛ draft→FormDraft؛ submit→FormSubmitted | `…/Admin/UcAdm12_14_MonitorAndResetTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts`؛ `uc-adm-12-form-progress.test.ts` |
| UC-ADM-13 | UT-BE-ADM-13 | UT-FE-ADM-13 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm13_ChartStatusTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-14 | UT-BE-ADM-14 | UT-FE-ADM-14 | — | اصلی (ریست فکتوری سرور؛ قفل prod؛ نه ریست مرورگر) | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm14_ResetMockDataTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-15 | UT-BE-ADM-15 | UT-FE-ADM-15 | — | اصلی؛ **2x** پنهان‌سازی کاربر platform | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm15_ListClinicUsersTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-16 | UT-BE-ADM-16 | UT-FE-ADM-16 | — | اصلی؛ **1x** انتصاب platform رد؛ **1y** ویرایش platform یافت‌نشد؛ Admin بدون سوئیچ به هیچ نقش دیگر (فقط Platform سوئیچ دارد) | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm16_UpsertClinicUserTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` · `uc-role-switch.test.ts` |
| UC-ADM-17 | UT-BE-ADM-17 | UT-FE-ADM-17 | — | اصلی؛ **1x** هدف platform | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm17_SetUserActiveTests.cs` | `frontend/my/src/lib/__tests__/uc-adm.test.ts` |
| UC-ADM-18 | UT-BE-ADM-18 | UT-FE-ADM-18 | SMK-API-ADM-18 | اصلی round-trip؛ **1x** بسته خالی؛ **3x** gender نامعتبر | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm18_FormPackageIoTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-18.form-package.test.ts` |
| UC-ADM-19 | UT-BE-ADM-19 | UT-FE-ADM-19 | — | اصلی import کاتالوگ CA؛ evaluator gender همه / marital / age | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Admin/UcAdm19_FormMatrixCatalogTests.cs` | `frontend/my/src/lib/__tests__/uc-form-engine.test.ts` |
| UC-ADM-21 | UT-BE-ADM-21 | UT-FE-ADM-21 | — | ماسک secret؛ اعتبارسنجی طوبی؛ SOAP resolve؛ UserInfo حساب؛ آپلود لوگو؛ merge خطوط | `…/Admin/UcAdm21_ClinicSmsSettingsTests.cs` | `uc-adm-21.touba-account.test.ts` |
| UC-ADM-23 | UT-BE-ADM-23 | UT-FE-ADM-23 | — | AppTemplate/Direct/ProviderTemplate؛ تست با None+`provider`؛ **1x** بدون Provider؛ **3x** mismatch حالت؛ **7x** مغایرت provider | `…/Admin/UcAdm23_ClinicSmsTestTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-23.sms-test-gates.test.ts` |

---

## ۴ — Supervisor (ناظر سازمان) — ۵ UC

مرجع: [`04-supervisor.md`](../processes/use-cases/04-supervisor.md)

| UC-ID | UT-BE | UT-FE | SMK-API | سناریوها | فایل تست بک (expected) | فایل تست فرانت (expected) |
|-------|-------|-------|---------|----------|------------------------|---------------------------|
| UC-SUP-01 | UT-BE-SUP-01 | UT-FE-SUP-01 | SMK-API-SUP-01 | اصلی؛ **1x** شماره غیرناظر | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Supervisor/UcSup01_AuthOtpTests.cs` | `frontend/my/src/lib/__tests__/uc-sup.test.ts` |
| UC-SUP-02 | UT-BE-SUP-02 | UT-FE-SUP-02 | — | اصلی؛ **2x** اکشن کلینیکی ممنوع | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Supervisor/UcSup02_MonitorDashboardTests.cs` | `frontend/my/src/lib/__tests__/uc-sup.test.ts` |
| UC-SUP-03 | UT-BE-SUP-03 | UT-FE-SUP-03 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Supervisor/UcSup03_MemberRosterTests.cs` | `frontend/my/src/lib/__tests__/uc-sup.test.ts` |
| UC-SUP-04 | UT-BE-SUP-04 | UT-FE-SUP-04 | — | اصلی؛ **2x** قرارداد دیگر → 403 | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Supervisor/UcSup04_BulkReminderSmsTests.cs` | `frontend/my/src/lib/__tests__/uc-sup.test.ts` |
| UC-SUP-05 | UT-BE-SUP-05 | UT-FE-SUP-05 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Supervisor/UcSup05_SignOutTests.cs` | `frontend/my/src/lib/__tests__/uc-sup.test.ts` |

---

## ۵ — Platform (ادمین کل) — ۱۵ UC

مرجع: [`05-platform.md`](../processes/use-cases/05-platform.md)

ورود OTP ادمین کل (`09133752696`) در UC-PLT-15 و smoke مشترک پوشش داده می‌شود؛ ردیف‌های زیر با auth/نشست مرتبط `SMK-API` دارند.

| UC-ID | UT-BE | UT-FE | SMK-API | سناریوها | فایل تست بک (expected) | فایل تست فرانت (expected) |
|-------|-------|-------|---------|----------|------------------------|---------------------------|
| UC-PLT-01 | UT-BE-PLT-01 | UT-FE-PLT-01 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt01_ClinicStatusTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-02 | UT-BE-PLT-02 | UT-FE-PLT-02 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt02_PlatformSettingsTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-03 | UT-BE-PLT-03 | UT-FE-PLT-03 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt03_OsmLocalTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-04 | UT-BE-PLT-04 | UT-FE-PLT-04 | SMK-API-PLT-04 | اصلی؛ **1x** نقش نامعتبر؛ سوئیچ workspace به admin برای Platform مجاز | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt04_UpsertUserTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` · `uc-role-switch.test.ts` |
| UC-PLT-05 | UT-BE-PLT-05 | UT-FE-PLT-05 | SMK-API-PLT-05 | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt05_SetUserActiveTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-06 | UT-BE-PLT-06 | UT-FE-PLT-06 | SMK-API-PLT-06 | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt06_ResetUserAccessTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-07 | UT-BE-PLT-07 | UT-FE-PLT-07 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt07_ReviewFraudSessionTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-08 | UT-BE-PLT-08 | UT-FE-PLT-08 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt08_ReviewMultiSessionTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-09 | UT-BE-PLT-09 | UT-FE-PLT-09 | — | اصلی؛ **2a** GPS ثبت‌نشده | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt09_GpsEvidenceTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-10 | UT-BE-PLT-10 | UT-FE-PLT-10 | SMK-API-PLT-10 | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt10_RevokeSessionsTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-11 | UT-BE-PLT-11 | UT-FE-PLT-11 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt11_AuditTrailTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-12 | UT-BE-PLT-12 | UT-FE-PLT-12 | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt12_TechHealthTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-13 | UT-BE-PLT-13 | — | — | اصلی | `backend/tests/Nabz.Infrastructure.Tests/UseCases/Platform/UcPlt13_FactoryResetTests.cs` | — |
| UC-PLT-14 | UT-BE-PLT-14 | UT-FE-PLT-14 | — | خزانه فایل | `…/Platform/UcPlt14_FileVaultTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-15 | UT-BE-PLT-15 | UT-FE-PLT-15 | SMK-API-PLT-15 | FixedOtp+1؛ **3a** پایه خام رد؛ اولویت روی Patient هم‌شماره | `…/Platform/UcPlt15_PlatformAuthOtpTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-16 | UT-BE-PLT-16 | UT-FE-PLT-16 | — | قالب پیامک گروهی | `…/Platform/` (در صورت وجود) | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-PLT-17 | UT-BE-PLT-17 | UT-FE-PLT-17 | SMK-API-PLT-17 | soft ۴۲۹؛ hard تعلیق+SMS؛ Platform معاف؛ FixedOtp بدون SMS؛ burst مشروع بدون hard | `…/Platform/UcPlt17_ApiAbuseGuardTests.cs` | `frontend/my/src/lib/__tests__/uc-plt.test.ts` |
| UC-ADM-48 / UC-PLT-19 | UT-BE-ADM-48 | UT-FE-ADM-48 | — | IntakeCompleted بدون Submitted → StaffNotice؛ idempotent؛ list/ack Admin+Platform | `…/Admin/UcAdm48_StaffNoticePreadmitMissingTests.cs` | `frontend/my/src/lib/__tests__/uc-adm-48-staff-notice.test.ts` |
| UC-PLT-18 | UT-BE-PLT-18 | UT-FE-PLT-18 | — | clamp گام‌ها؛ Persist fontScale در UiPrefsJson | `…/Platform/UcPlt18_UiPrefsTests.cs` | `frontend/my/src/lib/__tests__/uc-plt-18-ui-prefs.test.ts` |

**Smoke مشترک Platform:** `backend/tests/Nabz.Api.Tests/Smoke/AuthOtpSmokeTests.cs` — `PlatformAdmin_Login_HasPlatformRole` (ورود `09133752696` با FixedOtp+1 + `GET /api/auth/me`؛ هم‌تراز TC-AUTH-06 / UC-PLT-15)

---

## خلاصه پوشش

| نقش | تعداد UC | SMK-API |
|-----|----------|---------|
| Owner | 11 | UC-OWN-01، UC-OWN-02 |
| Specialist | 6 | — |
| Admin | 19 | — |
| Supervisor | 5 | UC-SUP-01 |
| Platform | 15 | UC-PLT-04، 05، 06، 10، 15 (`AuthOtpSmokeTests`) |
| **جمع** | **56** | |

---

**مرتبط:** [ماتریس تست دستی](pre-release-test-matrix.md) · [process-changelog](process-changelog.md) · [فرایندها](../processes/README.md) · **[مستندات — ایندکس](../README.md)**
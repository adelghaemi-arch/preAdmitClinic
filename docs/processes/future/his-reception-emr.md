/*
 File: docs/processes/future/his-reception-emr.md
 Description: چشم‌انداز آینده — HisReception بیمارستان و گزارش در پرونده الکترونیک
 Parent Dependencies: docs/processes/future/README.md, docs/shared/integration-his-view-reality-map.md
*/

> **مسیر:** [مستندات — ایندکس](../../README.md) › [فرایندها](../README.md) › [future](README.md) › his-reception-emr  
> **پیش‌خوان:** [تحلیل ویوهای HIS](../../shared/integration-his-view-reality-map.md)

# آینده — HisReception و گزارش در EMR

**وضعیت:** ذخیره/همگام `HisReception` (UC-ADM-36)، نمایش پرونده (UC-SPC-22/ADM-37)، لینک اختیاری جلسه (UC-SPC-23)، و اسکلت نتیجهٔ seed (UC-ADM-39) در v1 هستند. این صفحه فقط چشم‌انداز **فید زندهٔ نتیجه / EMR غنی** است تا ویوی انجام‌شده برسد.

## جداسازی نام‌ها

| مفهوم | معنی |
|-------|------|
| **HisReception** | پذیرش/مراجعه در HIS؛ کلید پایدار پیشنهادی: `ReceptionId` از `usp_nafas_patients_by_insurance` |
| **ClinicalVisit** | ظرف جلسهٔ فرم بالینی پزشک داخل نفس (دامنهٔ فعلی) |
| **پذیرش صف V2** | روزمراجعه عملیاتی کلینیک ([README همین پوشه](README.md)) |

این سه تا یکی نیستند؛ لینک اختیاری `ExternalHisReceptionId` روی ClinicalVisit با [UC-SPC-23](../use-cases/02-specialist.md) پیاده شد — نه یکی‌کردن با صف V2.

## رفتار مورد انتظار

1. یک بیمار (پس از تطبیق کدملی با رستر فایل‌اول) می‌تواند **چند HisReception** داشته باشد.
2. هر مراجعه ممکن است **صفر یا چند گزارش نتیجه** داشته باشد.
3. گزارش می‌تواند per مراجعه باشد، یا per حوزه/کلینیک رفته‌شده داخل همان مراجعه (مثلاً متناظر `ParaclinicChild` / خدمت انجام‌شده).
4. تا فید انجام‌شده (`orders_performed` یا معادل) یا مسیر PACS نرسد، پر کردن خودکار نتیجهٔ بیمارستانی در پرونده ممکن نیست.

## پیش‌نیاز داده

- لایهٔ PersonMatch (کدملی) جدا از لایهٔ HisReception — جزئیات در [reality-map](../../shared/integration-his-view-reality-map.md).
- اتصال و sync زنده خارج از این سند آینده است.

/*
 File: docs/processes/use-cases/07-companion.md
 Description: UC-CMP-02/07 (+ OWN-17) — لینک همراه و اعلام حضور موج ۹
 Parent Dependencies: docs/README.md, CompanionLinksController, DayOfVisitService
*/

> **مسیر:** [مستندات — ایندکس](../../README.md) › [فرایندها](../README.md) › همراه  
> **پدر:** [فرایندها](../README.md)

# یوزکیس‌های همراه (موج ۹ — Companion Ops)

فلگ: `COMPANION_FEATURE_ENABLED`. JWT نقش جداگانهٔ Companion نیست؛ همراه با حساب Owner لینک می‌سازد. بدون SMS آزاد.

باقیمانده (CMP-08…11، visibility CRUD سرور): [`../future/use-cases/02-companion.md`](../future/use-cases/02-companion.md).

## فهرست

| شناسه | نام | اکشن فنی |
|-------|-----|----------|
| UC-OWN-17 | اتصال پرونده خود با QR (لینک self) | `POST /api/companion-links` · `LINK_COMPANION` |
| UC-CMP-02 | فهرست و اتصال پرونده لینک‌شده | `GET/POST /api/companion-links` · `LINK_COMPANION` |
| UC-CMP-07 | اعلام حضور به‌جای سلامتجو | `POST /api/day-visits/stations/{id}/check-in` · `PATIENT_STATION_CHECKIN` |

---

### UC-OWN-17 — اتصال پرونده خود (QR + کدملی)

- **بازیگر اصلی:** سلامتجو (Owner)
- **هدف:** ثبت لینک `relationship=self` برای حساب خود
- **پیش‌شرط:** `QrToken` و کدملی منطبق با Person پرونده
- **پس‌شرط:** لینک با `permission=manage`
- **اکشن فنی:** `POST /api/companion-links`

#### سناریوهای استثنا
- **Nx1.** QR/کدملی نامطابق → BadRequest
- **Nx2.** self برای شخص دیگر → رد

---

### UC-CMP-02 — فهرست و اتصال پرونده لینک‌شده

- **بازیگر اصلی:** همراه
- **هدف:** دیدن و ساخت لینک غیر-self
- **پیش‌شرط:** QR پذیرش + کدملی ۱۰ رقمی
- **پس‌شرط:** ردیف در `GET /api/companion-links/mine`
- **اکشن فنی:** `GET/POST /api/companion-links` · `DELETE …/patients/{id}`

#### سناریوی اصلی
1. همراه QR و کدملی را وارد می‌کند.
2. سیستم پرونده را پیدا و لینک را ذخیره می‌کند.
3. UI فهرست و stub بیمار را hydrate می‌کند.

#### سناریوهای استثنا
- **Nx1.** لینک تکراری → BadRequest
- **Nx2.** relationship=self برای غیرمالک هویت → رد

---

### UC-CMP-07 — اعلام حضور به‌جای سلامتجو

- **بازیگر اصلی:** همراه با `permission=manage` (یا خود Owner)
- **هدف:** `checked_in` روی ایستگاه `waiting`/`pending`
- **پیش‌شرط:** لینک manage یا OwnerUserId؛ Guid ایستگاه
- **پس‌شرط:** وضعیت `checked_in`
- **اکشن فنی:** `POST /api/day-visits/stations/{stationId}/check-in`

#### سناریوهای استثنا
- **Nx1.** فقط follow → «دسترسی شما فقط پیگیری است»
- **Nx2.** stationId عددی بدون Guid → خطای فرانت

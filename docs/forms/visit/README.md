/*
 File: docs/forms/visit/README.md
 Description: پروتوتایپ HTML ویزیت/پاراکلینیک عدل — مرجع نویسنده برای کاتالوگ Clinical
 Parent Dependencies: clinical-form-catalog.seed.json, scripts/build_clinical_visit_catalog.py
*/

> **مسیر:** [مستندات — ایندکس](../../README.md) › forms/visit

# فرم‌های ویزیت (پروتوتایپ عدل)

فایل‌های HTML این پوشه **runtime نیستند**. منبع حقیقت اجرایی:

| فرم | کد Clinical | HTML مرجع |
|-----|-------------|-----------|
| پرونده جامع سلامت و معاینه | `visit_health_v1` | `Adl-Health-Form.html` |
| نوار قلب ۱۲‌اشتقاقی | `visit_ecg_v1` | `Adl-ECG.html` |
| تست ورزش | `visit_exercise_v1` | `Adl-Exercise.html` |
| اکو TTE | `visit_echo_v1` | `Adl-Echo.html` |

بازتولید seed:

```bash
python scripts/build_clinical_visit_catalog.py
```

خروجی: `frontend/my/src/lib/clinical-form-catalog.seed.json` و `backend/src/Nabz.Api/SeedData/clinical-form-catalog.seed.json` (seed استارت API با `Kind=Clinical`).

فاز ۲: override عمدی (UC-SPC-19) و رتبه‌بندی نرم تخصص→فرم (UC-SPC-20؛ تگ‌های `gp`/`cardio` در seed). فیلتر سخت تخصص هنوز خارج از دامنه است.

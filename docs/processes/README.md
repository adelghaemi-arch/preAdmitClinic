> **مسیر:** [مستندات — ایندکس](../README.md) › فرایندها  
> **پدر:** [مستندات — ایندکس](../README.md)

# فرایندهای کاری — نسخهٔ ۱

دامنهٔ این پوشه فقط **نسخهٔ اول** است: ثبت بیمار در سیستم و قرارداد، پیش‌پذیرش، مشاهده پیش‌پذیرش توسط پزشک، مانیتورینگ ادمین کلینیک و ناظر سازمان، و کنترل کامل ادمین کل (شامل GPS و عکس).

مفاهیم صف اتاق، نوبت، ایستگاه، پذیرش عملیاتی، پاراکلینیک و همراه در [`future/`](future/README.md) برای فازهای بعدی نگه داشته شده‌اند.

## جریان خلاصه v1

```mermaid
flowchart LR
  register[RegisterInSystemAndContract]
  preadmit[OwnerPreAdmit]
  doctor[DoctorViewsIntake]
  monitor[AdminAndSupervisorMonitor]
  platform[PlatformControlsEvidence]
  register --> preadmit --> doctor
  register --> monitor
  preadmit --> platform
```

## نقش‌های نسخهٔ ۱

| نقش | شناسه | فایل یوزکیس |
|-----|--------|-------------|
| بازیگران و مرز سیستم | — | [use-cases/00-actors-and-system.md](use-cases/00-actors-and-system.md) |
| سلامتجو | `owner` | [use-cases/01-owner.md](use-cases/01-owner.md) |
| پزشک متخصص | `specialist` | [use-cases/02-specialist.md](use-cases/02-specialist.md) |
| ادمین کلینیک / بیمارستان | `admin` | [use-cases/03-admin.md](use-cases/03-admin.md) |
| ناظر / نماینده سازمان | `supervisor` | [use-cases/04-supervisor.md](use-cases/04-supervisor.md) |
| ادمین کل | `platform` | [use-cases/05-platform.md](use-cases/05-platform.md) |
| پذیرش روز (موج ۸ Block 1) | UI `reception` · JWT Admin/Platform | [use-cases/06-reception.md](use-cases/06-reception.md) |
| همراه (موج ۹) | UI `patient` · JWT Owner + CompanionLink | [use-cases/07-companion.md](use-cases/07-companion.md) |

## دیاگرام‌های فعالیت v1

| فرایند | فایل |
|--------|------|
| ثبت تا تکمیل پیش‌پذیرش | [activity-diagrams/01-register-to-preadmit.md](activity-diagrams/01-register-to-preadmit.md) |
| پزشک مرور پیش‌پذیرش | [activity-diagrams/02-doctor-reviews-intake.md](activity-diagrams/02-doctor-reviews-intake.md) |
| مانیتور ادمین و ناظر | [activity-diagrams/03-admin-supervisor-monitor.md](activity-diagrams/03-admin-supervisor-monitor.md) |
| شواهد GPS/عکس در پلتفرم | [activity-diagrams/04-platform-fraud-evidence.md](activity-diagrams/04-platform-fraud-evidence.md) |

## دروازهٔ تست قبل‌از‌انتشار

ماتریس اجرایی QA (Pass/Fail روی UCهای v1 + deploy smoke): [`../shared/pre-release-test-matrix.md`](../shared/pre-release-test-matrix.md).

## خارج از دامنه v1

صف اتاق چنداتاقه، پاراکلینیک عملیاتی، closeout روز، JWT نقش Reception جدا، همراه کامل — رجوع به [`future/README.md`](future/README.md).  
پذیرش روز نوشتنی (checkin / reorder مسیر / assign مطب): [`use-cases/06-reception.md`](use-cases/06-reception.md).  
چشم‌انداز پذیرش HIS / گزارش EMR: [`future/his-reception-emr.md`](future/his-reception-emr.md).

کاتالوگ بخش‌های عملیاتی آماده‌به‌کار: [`../shared/operational-ready-modules.md`](../shared/operational-ready-modules.md).  
تجمیع استراتژیک (فعلی + آینده + پیشنهاد): [`../shared/platform-strategic-plan.md`](../shared/platform-strategic-plan.md).  
تحلیل ویوهای واقعی HIS (داخلی؛ فایل‌اول+کدملی): [`../shared/integration-his-view-reality-map.md`](../shared/integration-his-view-reality-map.md).

## پیاده‌سازی بک‌اند (وضعیت)

اسکلت `backend/` (پروژه‌های `Nabz.*`) و دیتابیس لوکال `NabzClinic` برای دامنهٔ v1 آماده است: Auth/OTP، قرارداد، بیمار، فرم، شواهد، پلتفرم. فرانت دامنهٔ v1 به API وصل است؛ لایهٔ mock فقط مسیر legacy QR/کیوسک (`/patient?token=`) باقی مانده است.

# فازهای بعدی — خارج از نسخهٔ ۱

محتوای این پوشه برای نسخه‌های بعدی محصول نگه داشته شده و **جزو دامنهٔ v1 نیست**.

## خارج از v1

- صف اتاق، نوبت کلینیک، زمان مراجعه
- ایستگاه‌های مسیر، اعلام حضور، فراخوان پزشک، اتمام ویزیت صف‌محور
- کارشناس پاراکلینیک و آپلود نتیجه تشخیصی
- نقش پذیرش عملیاتی
- همراه سلامتجو و لینک دسترسی

## چشم‌انداز قفل‌شده — روزمراجعه / پذیرش (V2)

پذیرش حضور بیمار را **درک و تأیید** می‌کند؛ کلینیک پس از پذیرش، **مرکز هدایت و کنترل** بیماران پذیرش‌شده است. دکمه‌های لحظه‌ای اقدام پس از حدود **۳ ثانیه** از UI حذف می‌شوند (transient confirm). با تأیید پذیرش یا پزشک (یا نقش مجاز مسیر)، بیمار به **مسیر بعدی** هدایت می‌شود — نه با نگه‌داشتن دکمهٔ دائمی فراخوان/اتمام. جزئیات UC: [`use-cases/03-reception.md`](use-cases/03-reception.md) و [`activity-diagrams/02-queue-presence-visit.md`](activity-diagrams/02-queue-presence-visit.md).

## فایل‌ها

### یوزکیس

| فایل | موضوع |
|------|--------|
| [use-cases/02-companion.md](use-cases/02-companion.md) | همراه سلامتجو |
| [use-cases/03-reception.md](use-cases/03-reception.md) | پذیرش و هماهنگی / صف |
| [use-cases/05-paraclinic.md](use-cases/05-paraclinic.md) | پاراکلینیک |

### دیاگرام فعالیت

| فایل | موضوع |
|------|--------|
| [activity-diagrams/02-queue-presence-visit.md](activity-diagrams/02-queue-presence-visit.md) | صف، حضور، ویزیت |
| [activity-diagrams/03-paraclinic-cycle.md](activity-diagrams/03-paraclinic-cycle.md) | چرخه پاراکلینیک |
| [activity-diagrams/04-visit-completion-and-report.md](activity-diagrams/04-visit-completion-and-report.md) | اتمام مراجعه صف‌محور |
| [activity-diagrams/06-companion-access.md](activity-diagrams/06-companion-access.md) | دسترسی همراه |
| [activity-diagrams/05-corporate-contract-funnel.md](activity-diagrams/05-corporate-contract-funnel.md) | قیف قرارداد با زمان‌بندی سقفی نوبت (فراتر از مانیتور v1) |

مستندات نسخهٔ ۱: [`../README.md`](../README.md)

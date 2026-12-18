/*
 File: docs/shared/CHANGELOG.md
 Description: تغییرات نگارش اسناد فرایند (تاریخ شمسی)
 Parent Dependencies: docs/shared/process-changelog.md, docs/README.md
*/

> **مسیر:** [مستندات — ایندکس](../README.md) › [Shared](README.md) › CHANGELOG نگارشی  
> **پدر:** [Shared](README.md)

# Changelog نگارش اسناد

## ۱۴۰۵/۰۹/۲۵ — موج ۹ همراه (اسناد)

- [`../processes/use-cases/07-companion.md`](../processes/use-cases/07-companion.md)؛ به‌روزرسانی future companion.

## ۱۴۰۵/۰۹/۲۵ — موج ۸ پذیرش روز (اسناد)

- افزودن [`../processes/use-cases/06-reception.md`](../processes/use-cases/06-reception.md)؛ به‌روزرسانی future reception و actors؛ ردیف ماتریس/کاتالوگ Unit.

## ۱۴۰۵/۰۹/۲۵ — موج ۶ سخت‌سازی HIS + پل روزمراجعه

- UC-ADM-40…42 · OWN-15 · SPC-24؛ reality-map §۵/§۷؛ درخواست ستون ReceptionId برای orders_performed.

## ۱۴۰۵/۰۹/۲۵ — موج ۵ بستن بستهٔ HIS v1

- UC-ADM-38/39 · UC-SPC-23 + reality-map + ماتریس TC/SMK؛ یادآوری غایب بودن ویو نتیجه.

## ۱۴۰۵/۰۹/۲۵ — موج ۴ تاریخچه HisReception روی پرونده

- UC-SPC-22 / UC-ADM-37 + ماتریس TC/SMK؛ تب بیمارستان و API پرونده.

## ۱۴۰۵/۰۹/۲۵ — موج ۳ HisReception (اسناد همراه کد)

- UC-ADM-36 + reality-map / future EMR تفکیک؛ ماتریس TC-ADM-36 و SMK-API-ADM-36.

## ۱۴۰۵/۰۹/۲۵ — موج ۲ reconciliation / Enrich (اسناد همراه کد)

- UC-ADM-35 بازنویسی Enrich-only + چهارسطل؛ reality-map / glossary / unit-test-scenarios / process-changelog هم‌تراز کد.
- remediation بازبینی: پاورقی `Source=his` کهنه؛ ماتریس TC-ADM-32…35؛ SMK-API-ADM-35.

## ۱۴۰۵/۰۹/۲۵ — موج ۱ HIS فقط‌خواندنی (اسناد همراه کد)

- reality-map / UC-ADM-32·33 / process-changelog / server-deploy: منبع SQL در برابر seed، ExternalId مرکب، بنر Apply.

## ۱۴۰۵/۰۹/۲۴ — سند reality-map ویوهای HIS + هم‌ترازی ارجاع‌ها

- سند جدید [`integration-his-view-reality-map.md`](integration-his-view-reality-map.md) و [`future/his-reception-emr.md`](../processes/future/his-reception-emr.md).
- جدول وضعیت تحویل و اصلاح §۱ بیماران در [`integration-data-request-his-pacs.md`](integration-data-request-his-pacs.md) (پذیرش در برابر بیمار پایدار؛ حذف جملهٔ کهنهٔ «اعمال به رستر از HIS»).
- پیوست glossary 2.2، یادداشت UC-ADM-03/04/33/35، ایندکس‌ها، بدهی تست ADM-32…35.
- تصمیم فرایندی در [`process-changelog.md`](process-changelog.md) همان تاریخ.
- > **بازنویسی موج ۲:** بدهی تست ADM-32…35 در Unit بسته شد؛ Apply=Enrich-only.

## ۱۴۰۵/۰۹/۱۹ — بازنویسی مخاطب‌محور اسناد یکپارچه‌سازی HIS/PACS

- سه سند `integration-*` طوری بازنویسی شد که برای تیم بیمارستان خوانا باشد: هر موضوع فقط هدف، فیلتر ارسالی ما، خروجی درخواستی.
- حذف شلوغی نگاشت داخلی نبض / ماتریس تداخل از متن تحویلی به طرف مقابل.
- اسناد تحویلی به بیمارستان فقط به زبان خودشان (بیمه سازمانی، پذیرش، ویزیت، …)؛ نگاشت/مغایرت‌گیری فقط در پیوست داخلی تیم نبض — بدون آموزش اصطلاحات نبض به HIS.
- ترتیب فید: اول فهرست بیمه‌ها، بعد بیماران با فیلتر کد بیمه.

## ۱۴۰۵/۰۹/۰۷ — هم‌ترازی ارجاع‌ها با ساختار `frontend/my` + `frontend/news`

پس از انتقال اپ کلینیک به `frontend/my`، ارجاع‌های کهنه به `frontend/` یک‌جا اصلاح شد:

- **دیپلوی:** `server/sync-deploy.bat` اکنون از `frontend\my` بیلد و به `server/my/dist` منتقل می‌کند؛ انتشار news هم مسیر ایستای `frontend/news` را mirror می‌کند (با `/XF` برای `serve.mjs`، `check.mjs`، `README.md`) و `mirror_dir` آرگومان سوم استثنا را می‌پذیرد. توضیح منبع env در [`write-deploy-files.ps1`](../../server/_templates/write-deploy-files.ps1) و [`_run-frontend-tests.ps1`](../../server/_run-frontend-tests.ps1) هم به‌روز شد.
- **راهنمای پوشه‌ها:** [`frontend/README.md`](../../frontend/README.md) بازنویسی شد (جدول اپ → آرتیفکت دیپلوی)؛ درخت [`README.md`](../../README.md) ریشه و ردیف منابع [`docs/README.md`](../README.md) اصلاح شد.
- **سند نقش/تست:** ۶۸ مسیر تست در [`unit-test-scenarios.md`](unit-test-scenarios.md) به `frontend/my/src/...` منتقل و یک نام فایل تست نادرست (`uc-sup-01.auth-otp.test.ts`) به فایل واقعی (`uc-sup.test.ts`) اصلاح شد.
- **هدر فایل‌ها:** خط `File:` در ۱۲۷ فایل `frontend/my` به مسیر جدید به‌روز شد (فقط هدر؛ کد تغییر نکرد).
- **تأیید:** `npm ci` + `npm run build` + `npm run test:run` روی `frontend/my` موفق (۲۰۹ تست، ۳۷ فایل) و بازبینی news سالم.

## ۱۴۰۵/۰۹/۰۶ — آماده‌سازی news برای تغییرات بعدی

- محتوای `frontend/news` از یک `content.json` به نه فایل موضوعی در `content/` تفکیک شد (site، home، hospitals، partners، news، voices، faq، about، contact) تا هر ویرایش دامنهٔ اثر کوچکی داشته باشد.
- `serve.mjs` بازنویسی شد: ری‌لود زنده با SSE، بازبینی خودکار JSON و کلیدهای حیاتی، و اندپوینت `/__dev/check`.
- ابزار تازهٔ `check.mjs` برای بازبینی پیش از کامیت (JSON، کلیدهای الزامی، شناسهٔ تکراری، وجود تصاویر، پوستهٔ صفحه‌ها، ارقام فارسی).
- `app.js`: بارگذاری موازی و ادغام محتوا، اعتبارسنجی با گزارش گویا، صفحهٔ خطای راهنما، و رندر مجدد بدون از دست رفتن اسکرول.
- راهنمای «تغییر بعدی: کجا را دست بزنم؟» در [`frontend/news/README.md`](../../frontend/news/README.md).

## ۱۴۰۵/۰۹/۰۵ — نمونهٔ طراحی ویترین عمومی (news)

- نمونهٔ سایت معرفی و اتاق خبر در [`frontend/news`](../../frontend/news): ۹ صفحه (خانه، بیمارستان/کلینیک، بیماران، مشارکت و دیوار شیشه‌ای، اتاق خبر، مقاله، روایت‌ها، درباره، تماس) با محتوای فارسی در `content.json` و راهنمای اجرا در [`frontend/news/README.md`](../../frontend/news/README.md).
- سند [`docs/news/README.md`](../news/README.md) از «اسکلت» به وضعیت نمونهٔ طراحی + تصمیم‌های محتوایی به‌روز شد.
- قواعد محتوایی ثبت شد: اعداد و روایت‌های نمونه برچسب‌دار، مرز «جایگزین HIS نیستیم»، و فرم‌های نمایشی تا اتصال API.

## ۱۴۰۵/۰۹/۰۱ — کاتالوگ بخش‌های عملیاتی آماده

- سند [`operational-ready-modules.md`](operational-ready-modules.md): فهرست یک‌جأ بخش‌های پیاده‌سازی‌شده و آماده‌به‌کار v1 به‌تفکیک نقش، صفحه UI، و UC؛ مرز خارج از دامنه و نقاط ورود.
- ردیف در [`docs/README.md`](../README.md) و [`shared/README.md`](README.md).

## ۱۴۰۵/۰۸/۳۰ — برنامه استراتژیک پلتفرم پیش‌پذیرش

- سند تجمیعی [`platform-strategic-plan.md`](platform-strategic-plan.md): فیچر/فرایند v1، نقشهٔ راه `processes/future`، پیشنهادهای محصولی (بالینی، B2B، ضدتقلب، روز خدمت، کانال، داده، انطباق)، فازبندی و تصمیم‌های باز.
- ردیف در [`docs/README.md`](../README.md) و [`shared/README.md`](README.md).

## ۱۴۰۵/۰۸/۲۸ — ایندکس docs و دیپلوی سرور

- [`docs/README.md`](../README.md) با عنوان **مستندات — ایندکس** و پوشه‌های موضوعی اضافه شد.
- سند عملیاتی [`server-deploy.md`](server-deploy.md) و ایندکس [`shared/README.md`](README.md) اضافه شدند.

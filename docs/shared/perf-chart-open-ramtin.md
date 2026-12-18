# پروفایل عملکرد «باز کردن پرونده» — رامتین باقری

تاریخ اندازه‌گیری: ۱۴۰۴/۰۹/۲۷ (2026-12-17)  
محیط: API محلی `http://127.0.0.1:5400` · نقش پزشک `09120000003` (کامران / gp) · Debug

## بیمار هدف

| فیلد | مقدار |
|------|--------|
| نام | رامتین باقری |
| PatientId | `e3b2a03b-556c-471b-ae79-514e0a7bc4a1` |
| فرم پیش‌پذیرش | `3b986ba5-375f-4622-8e58-a14136f46edc` · Submitted |
| فرم بالینی روی visit | `visit_health_v1` · **۴۲۸ Item** · ۲۴ Section |

## دیتابیس و پینگ

| مورد | مقدار |
|------|--------|
| Connection string | `Server=localhost;Database=NabzClinic;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=True;` |
| Instance | `MSSQLSERVER` → `MSSQL17.MSSQLSERVER` (SQL Server 17) |
| `@@SERVERNAME` | `DESKTOP-506GDQ6` |
| فایل داده | `C:\SQL\Data\NabzClinic.mdf` |
| حجم داده | **۴** بیمار · **۴** ردیف `SpecialistChartReadModels` · **۷** FormDefinition · **۷۳۴** FormItem |
| TCP 1433 | `Test-NetConnection` = False (احتمالاً Named Pipes / Shared Memory؛ `sqlcmd` وصل می‌شود) |
| ICMP ping localhost | موفق |
| `sqlcmd … SELECT 1` (۵ نمونه) | ۳۴۷، ۳۰۹، ۲۰۶، ۱۸۲، ۲۲۱ ms · **میانگین ~۲۵۳ ms** (شامل استارت پروسه sqlcmd؛ پینگ واقعی کانکشن API کوتاه‌تر است) |

نتیجه: گلوگاه شبکه/فاصله DB نیست — DB روی همان ماشین است و دیتاست خیلی کوچک است.

## توالی UI بعد از کلیک «باز کردن پرونده»

```mermaid
sequenceDiagram
  participant UI as SpecialistProfile
  participant API as Nabz.Api
  participant SQL as NabzClinic
  UI->>UI: stub محلی + لودینگ shell
  UI->>API: GET /api/patients/{id}/chart
  Note over API,SQL: cache hit یا build ترتیبی + چند کوئری
  API-->>UI: shell ~1.4KB
  UI->>UI: chartShellReady=true
  par پس‌زمینه
    UI->>API: GET /forms/responses?mode=flags
    API-->>UI: flags
    UI->>API: GET /forms/responses (full)
    API-->>UI: full answers
    UI->>API: GET /clinical-summaries
    Note over API,SQL: فلت ClinicalChartSummaryReadModels (miss→projector)
    API-->>UI: summaries ~1KB
  end
```

### APIهای واقعی (به ترتیب حس کاربر)

1. **مسدودکنندهٔ لودینگ visible:** `GET /api/patients/{id}/chart`
2. **موازی بعد از shell:**
   - `GET /api/forms/responses?patientId&formId&mode=flags` سپس (زنجیره) full بدون `mode`
   - `GET /api/patients/{id}/clinical-summaries`

stub فقط state محلی است؛ HTTP نیست.

## زمان‌سنجی اندازه‌گیری‌شده (رامتین)

| فراخوانی | زمان | حجم پاسخ | توضیح |
|----------|------|----------|--------|
| `GET /chart` #1 | **400 ms** | 1387 B | با read-model پر؛ هنوز StaffNotice/deserialize |
| `GET /chart` #2 | **248 ms** | 1387 B | cache JSON همان ردیف |
| `GET /clinical-summaries` #1 | **17492 ms** | 1011 B | فاجعه |
| `GET /clinical-summaries` #2 | **17691 ms** | 1011 B | تکرار — نه cold JIT |
| `GET /clinical-summaries` #3 | **17189 ms** | 1011 B | پایدار ~۱۷ s |
| `GET /forms/responses?mode=flags` | **489 ms** | 712 B | قابل قبول‌تر |
| `GET /forms/responses` full | **373 ms** | 8778 B | سنگین‌تر از flags |

اندازه‌گیری قبلی همان روز: chart 350→93 ms، clinical **13155 ms**، flags 274، full 124 — همان الگوی clinical کند.

### حس کاربر تقریبی

- تا پایان لودینگ shell: **~۰٫۲۵–۰٫۴ s** (اگر فقط chart)
- تا تکمیل پس‌زمینه با clinical: **+~۱۷ s** (UI ممکن است بدون فرم بالینی بماند یا دیر پر شود)
- جمع حس «کندی پرونده» ≈ **۱۷+ ثانیه** با وجود ۴ بیمار

## کوئری‌های تقریبی سمت سرور

### `GET /chart` (cache hit)

1. `Patients` (+ Person) by Id  
2. `SpecialistChartReadModels` by PatientId  
3. (اختیاری) StaffNotice ensure — برای رامتین با Submitted معمولاً no-op سریع  

### `GET /chart` (miss / rebuild)

ترتیبی در `BuildAndPersistChartShellAsync`:

1. Patient  
2. `ListChannelForms` پیش‌پذیرش Active  
3. `GetResponse` / `GetLatestSubmittedPreadmit` (تا ۲–۳ کوئری)  
4. StaffNotice ensure  
5. Document group summaries  
6. Latest portrait  
7. Open clinical visit  
8. Upsert read-model + SaveChanges  

### `GET /clinical-summaries` — ریشهٔ اصلی کندی (قبل از فلت)

```text
GetById(patient)
→ GetOpenVisit
→ ListVisitResponsesAsync(visitId)
   FormResponses
     .Include(Answers)
     .Include(Form).ThenInclude(Items)   // visit_health_v1 = 428 item
     .Include(Form).ThenInclude(Sections) // 24 section
→ BuildClinicalChartSummary (CPU روی کل کاتالوگ)
```

پاسخ نهایی فقط ~۱ KB است، ولی EF بدون `AsSplitQuery` احتمال **حاصل‌ضرب دکارتی** Answers × Items × Sections را روی SQL می‌آورد. با ۴۲۸ آیتم این برای یک visit هم ~۱۷ s می‌شد — مستقل از تعداد کل بیماران.

### بعد از `ClinicalChartSummaryReadModel` (پیاده‌سازی‌شده)

```text
GetById → GetOpenVisit
→ ListVisitResponseStamps (بدون Include سنگین)
→ ListClinicalSummaryReadModelsByVisit
→ hit: Deserialize SummaryJson
→ miss/stale: GetResponseWithChartStructure (AsSplitQuery) + Upsert فلت
```

Hangfire: بعد از `SaveResponse` / Publish ساختار / catch-up هر ۵ دقیقه (`clinical-summary-read-model-catchup`).  
هدف روی cache hit: &lt; 200 ms. اولین miss بعد از migrate هنوز می‌تواند سنگین باشد تا projector/catch-up گرم کند.

## چرا با دیتای کم هم کندیم؟

- تعداد بیمار مهم نیست؛ **اندازهٔ تعریف فرم بالینی** (`visit_health_v1`) مهم است.  
- هر باز کردن، کل Items/Sections فرم را برای ساخت خلاصه می‌کشد.  
- FE بعد از shell، clinical را موازی می‌گیرد؛ ولی ۱۷ s همچنان تجربه را خراب می‌کند.  
- chart cache کمک می‌کند (~۲۵۰ ms) اما مسیر بحرانی clinical را پوشش نمی‌دهد.

## راهکارها

1. **انجام‌شده — جدول فلت `ClinicalChartSummaryReadModels`**  
   - GET از JSON آماده؛ Include دکارتی فقط در projector/Hangfire.  
   - بعد از restart API (`MigrateAsync`) و یک‌بار warm، clinical باید در حد دهها/صد ms باشد.

2. **کاهش کار chart روی cache hit**  
   - StaffNotice را از مسیر hit داغ حذف یا async/Hangfire کن.  
   - هدف chart hit: &lt; ۵۰ ms روی localhost.

3. **FE**  
   - لودینگ shell فقط به chart وابسته بماند (الان همین است).  
   - full answers را تا باز شدن آکاردئون پیش‌پذیرش به تعویق بینداز (flags برای ریسک کافی است).

4. **ایندکس / DB**  
   - با دیتای کم اولویت نیست؛ فلت روی `VisitId` / `ResponseId` ایندکس دارد.

## جمع‌بندی یک خطی

کندی باز کردن پروندهٔ رامتین عمدتاً از **`GET …/clinical-summaries` (~۱۷ s)** با Include کاتالوگ `visit_health_v1` بود؛ با فلت read-model مسیر خواندن عادی از JSON است و کار سنگین به projector/Hangfire منتقل شد. Shell chart با cache حدود ۲۵۰–۴۰۰ ms است.

## بازتولید سریع

```powershell
# بعد از login specialist روی :5400
$patientId='e3b2a03b-556c-471b-ae79-514e0a7bc4a1'
Measure-Command { Invoke-WebRequest "$base/api/patients/$patientId/chart" -Headers $h }
Measure-Command { Invoke-WebRequest "$base/api/patients/$patientId/clinical-summaries" -Headers $h }
```

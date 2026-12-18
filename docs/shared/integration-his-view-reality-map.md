/*
 File: docs/shared/integration-his-view-reality-map.md
 Description: تحلیل واقعی ویوهای usp_nafas_* بیمارستان؛ مپینگ ستون‌ها؛ فایل‌اول+کدملی؛ HisReception؛ قواعد اسکریپت
 Parent Dependencies: docs/README.md, integration-id-map-and-glossary.md, integration-data-request-his-pacs.md
*/

> **مسیر:** [مستندات — ایندکس](../README.md) › [Shared](README.md) › integration-his-view-reality-map  
> **پیش‌خوان:** [راهنمای کوتاه](integration-id-map-and-glossary.md) · [درخواست خروجی‌ها](integration-data-request-his-pacs.md)  
> **مخاطب:** فقط تیم نفس (به بیمارستان داده نشود)

# تحلیل واقعی ویوهای HIS (`usp_nafas_*`)

تاریخ برداشت نمونه از `Tdp` (MSSQL بیمارستان): ۱۴۰۵/۰۹/۲۴.  
۹ آبجکت موجود همه **VIEW** هستند (نه SP).

## ۱) تصمیم محصول قفل‌شده

| موضوع | تصمیم |
|-------|--------|
| منبع حقیقت رستر | فایل اکسل ([UC-ADM-04](../processes/use-cases/03-admin.md)) → `ContractMember` / `Person` |
| نقش HIS برای بیمار | تطبیق و reconciliation با **کدملی**؛ نه ساخت اولیهٔ رستر |
| پنل اصلاح | سطل‌های تطبیق دو‌طرفه؛ اصلاح سمت نفس یا درخواست اصلاح بیمارستان |
| دانهٔ پذیرش بیمارستان | `ReceptionId` = **HisReception** (مراجعه) |
| نام‌گذاری | HisReception ≠ `ClinicalVisit` نفس ≠ پذیرش صف V2 در `docs/processes/future/` |
| تاریخ برنامه‌ای اکسل | `ScheduledVisitDate` ≠ `ReceptionDate` HIS — غنی‌سازی خودکار یکی با دیگری ممنوع مگر UC جدا |
| اسکریپت | ارقام/حروف فارسی‌عربی هرگز کلید مپینگ را نشکنند (بخش ۷) |

```mermaid
flowchart LR
  fileExcel[Excel_UC_ADM_04] --> roster[ContractMember_Person]
  hisVisits[usp_nafas_patients_by_insurance] --> matchNid[Match_by_NationalNo]
  roster --> matchNid
  matchNid --> matched[Matched_plus_Discrepancy]
  matchNid --> unmatchedHis[In_HIS_not_in_roster]
  matchNid --> unmatchedNabz[In_roster_not_in_HIS]
  matchNid --> invalidNid[Invalid_or_empty_NID]
  matched --> panel[Reconciliation_panel]
  unmatchedHis --> panel
  unmatchedNabz --> panel
  invalidNid --> panel
  hisVisits -.-> futureReception[Future_HisReception_EMR]
```

## ۲) موجودی ویوها (شمارش نمونه)

| ویو | ≈ردیف | نقش واقعی |
|-----|-------|-----------|
| `usp_nafas_insurances` | ۷۶ | کاتالوگ بیمه |
| `usp_nafas_patients_by_insurance` | ~۲۳۴k پذیرش / ~۸۵k کدملی متمایز | **مراجعه/پذیرش** نه بیمار پایدار |
| `usp_nafas_doctor_Specialties` | ۱۲ | درجه/مقطع (متخصص، فوق‌تخصص، …) — نه تخصص بالینی |
| `usp_nafas_doctors` | ۹۱۸ | پزشک |
| `usp_nafas_service_groups` | ۱۴۳ | عمدتاً گروه آزمایش انگلیسی |
| `usp_nafas_services` | ~۵۹۱۵ | خدمت/تست |
| `usp_nafas_ParaclinicChild` | ۱۰ | حوزه/محل (آزمایشگاه، کلینیک، اورژانس، تصویربرداری، …) |
| `usp_nafas_drug_groups` | ۸ | گروه دارو/ملزومات |
| `usp_nafas_drugs` | ~۴۶۱۰ | دارو/ملزومات |

ویو/خروجی درخواستی ولی غایب: `clinic_types`, `departments`, `lab_groups`/`lab_tests` جدا، `imaging_types`, `orders_performed`.  
بدون `orders_performed` (یا معادل) پر کردن خودکار «گزارش نتیجهٔ مراجعه» از HIS ممکن نیست؛ مسیر تصویر: [فقط PACS](integration-data-request-pacs-only.md).

**بیمه‌های شرکتی مفید برای قرارداد (نمونه):** بانک‌ها ۱۲۳–۱۳۳، چکاپ همراه اول ۱۶۸، بانک توسعه صادرات ۱۷۰، توسعه تعاون ۱۷۶/۱۷۷. بیمهٔ پرترافیک «آزاد» (۱۰۱) برای sync خام رستر شرکتی مناسب نیست.

## ۳) ماتریس ستون → مفهوم نفس

### ۳.۱ `usp_nafas_insurances`

| ستون HIS | مفهوم نفس | یادداشت |
|----------|-----------|---------|
| `InsuranceCode` | `HisInsurance.ExternalId` (+ می‌تواند Code نمایشی هم باشد) | ExternalId جدا در ویو نیست |
| `InsuranceName` | `Title` | |
| `ISDisabled` | `IsActive = !ISDisabled` | |

### ۳.۲ `usp_nafas_patients_by_insurance` (دانه = مراجعه)

| ستون HIS | مفهوم نفس | یادداشت |
|----------|-----------|---------|
| `ReceptionId` | **HisReception.ExternalId** (آینده) | یکتا per پذیرش؛ نه شناسه پایدار بیمار |
| `Insurancecode` | فیلتر = `HisInsuranceExternalId` قرارداد | scope تطبیق |
| `ISCancel` | غیرفعال/لغو مراجعه | برای match ترجیح غیرلغو |
| `FirstName` / `LastName` | هویت؛ discrepancy با Person | |
| `NationalNo` | کلید تطبیق با `Person.NationalId` | پس از نرمال؛ خالی/`0`/`-` → سطل invalid |
| `MobileNumber` | موبایل خام؛ discrepancy | اختیاری |
| `Sex` (bit) | جنسیت خام → مپ `gender` | `0`=زن، `1`=مرد (نمونه تأییدشد) |
| `BirthDate` | تولد شمسی خام | کیفیت مشکوک در بعضی ردیف‌ها (شباهت به تاریخ پذیرش) |
| `BirthDateMiladi` | تولد میلادی | ترجیح ذخیره اگر معتبر |
| `FatherName` | نام پدر | |
| `ReceptionDate` | تاریخ پذیرش HIS (**`nvarchar` شمسی `yyyy/MM/dd` صفرپر**؛ تأیید زنده ۱۴۰۵/۰۹/۲۵ روی پورت ۲۲۱۰۲) | ≠ `ScheduledVisitDate` اکسل؛ فیلتر/پارس sync با رشتهٔ جلالی — نه `SqlDbType.Date` |

**غایب نسبت به درخواست سند:** تاهل، رده شغلی، واحد سازمانی، کد پرسنلی، شناسه پایدار بیمار جدا از پذیرش.

### ۳.۳ `usp_nafas_doctor_Specialties`

| ستون | مفهوم واقعی | هشدار |
|------|-------------|--------|
| `BeneficiarySpecialId` | ExternalId درجه/مقطع | به تخصص ایستگاه/پزشک نفس map نشود |
| `BeneficiarySpecialName` | عنوان (متخصص، فوق‌تخصص، عمومی، …) | سند درخواست «زنان و زایمان» می‌خواست |

### ۳.۴ `usp_nafas_doctors`

| ستون | مفهوم نفس |
|------|-----------|
| `beneficiarycode` | ExternalId پزشک |
| `FirstName` / `LastName` / `BeneficiaryName` | نام |
| `PostNo` | کد نظام/اختصاصی اختیاری |
| `ISDisabled` | `IsActive = !ISDisabled` |
| `NationalNumber` | کدملی پزشک اختیاری |
| `BeneficiarySpecialId` | FK به درجه (نه تخصص بالینی) |

### ۳.۵ `usp_nafas_service_groups` / `usp_nafas_services` / `usp_nafas_ParaclinicChild`

| ویو | ستون کلیدی | معنی واقعی |
|-----|------------|------------|
| service_groups | `SectionID` / `SectionName` | گروه آزمایش (Hematology, Biochemistry, …) — نه «ویزیت/جراحی» |
| services | `ServiceID`, `ServiceName`, `ServiceCode`, `ISDisabled`, `SectionID`, `ParaclinicChildID` | خدمت/تست |
| ParaclinicChild | `paraclinicchildid` / `paraclinicchildname` | حوزه/محل؛ نامزد نزدیک به «بخش» سند — نه لزوماً `ClinicStation` مسیر |

### ۳.۶ دارو

| ویو | ستون‌ها | معنی |
|-----|---------|------|
| drug_groups | `MainGroupID`, `MainGroupEnglishName`, `StoreID` | گروه (اغلب انگلیسی) |
| drugs | `DrugDefinitionId`, نام EN/FA، `DrugDefinitionCode`, `IsDisableDrug`, `MainGroupId`, `KindPersianName` | دارو/ملزومات؛ شکل در Kind |

## ۴) Reconciliation کدملی — چهار سطل

Scope: قرارداد لینک‌شده به یک `HisInsuranceExternalId` + اعضای رستر همان قرارداد + ردیف‌های HIS همان بیمه (پس از نرمال کدملی).

| سطل | معنی | اقدام پنل |
|-----|------|-----------|
| Matched (+ discrepancy) | کدملی در هر دو؛ فیلدها ممکن است فرق کنند | اصلاح نفس یا علامت برای بیمارستان |
| فقط HIS | پذیرش/کدملی در HIS هست، در رستر فایل نیست | افزودن به فایل/رستر یا رد آگاهانه |
| فقط نفس (RosterOnly) | در اکسل هست، در HIS همان بیمه دیده نشد | اصلاح کدملی نفس یا پیگیری بیمارستان |
| Invalid NID | خالی / `0` / `-` / checksum نامعتبر پس از نرمال | غیرقابل تطبیق تا اصلاح منبع |

**وضعیت موج ۱+۲ (۱۴۰۵/۰۹/۲۵):**

- منبع: اگر `ConnectionStrings:HisHospital` پر باشد → `SqlHisInsuranceSource` فقط `SELECT`؛ وگرنه seed. **هیچ نوشتنی روی Tdp.**
- staging از SQL: `ExternalId = {InsuranceCode}:{NationalId}`؛ dedupe با max `ReceptionId`.
- نرمال اسکریپت روی کلید مپ و NID؛ gender `0`→زن / `1`→مرد.
- reconciliation: `GET …/his-reconciliation` چهار سطل؛ Apply = Enrich-only روی عضو موجود؛ `Source` حفظ؛ UI چهار تب + CTA.

**وضعیت موج ۳ (۱۴۰۵/۰۹/۲۵):** entity `HisReception` + UC-ADM-36 sync/list با بازهٔ تاریخ و سقف ردیف؛ EMR همچنان future. **اصلاح پروب زنده:** `ReceptionDate` nvarchar شمسی؛ فیلتر/پارس جلالی در `SqlHisInsuranceSource` / `ShamsiCalendarDate`.

**وضعیت موج ۴ (۱۴۰۵/۰۹/۲۵):** نمایش فقط‌خواندنی روی پرونده — `GET /api/patients/{id}/his-receptions` (UC-SPC-22 / UC-ADM-37)؛ تب «بیمارستان» پزشک + مودال عضو ادمین.

**وضعیت موج ۵ (۱۴۰۵/۰۹/۲۵):** کاتالوگ `HisCatalogItem` (UC-ADM-38)؛ لینک اختیاری `ClinicalVisit`↔`ReceptionId` (UC-SPC-23)؛ اسکلت `HisReceptionResult` (UC-ADM-39) با seed و SQL خالی‌امن تا `usp_nafas_orders_performed` غایب است — بدون ادعای فید زنده.

**وضعیت موج ۶ (۱۴۰۵/۰۹/۲۵):** سخت‌سازی §۵/§۷؛ mapper نتیجه آماده؛ ویو `orders_performed` هنوز غایب → خالی+Warning؛ پل روزمراجعه (سقف/پین/چک‌این/فراخوان تک‌اتاق) جدا از HIS.

**جدا از HIS:** [UC-ADM-03](../processes/use-cases/03-admin.md) مسیر API اعضا جدا از فایل‌اول/HIS است.

## ۵) دو لایه (PersonMatch ≠ HisReception) — پیاده‌شده

جداسازی در کد زنده است (موج ۲–۳؛ تأیید موج ۶):

1. **PersonMatch / reconciliation** — `HisPatientStaging` با `ExternalId = {Insurance}:{NationalId}`؛ کلید کدملی نرمال؛ scope قرارداد+بیمه  
2. **HisReception** — کلید `ReceptionId`؛ پس از match به Person وصل؛ چند مراجعه per بیمار

Sync خام همهٔ ~۲۳۴k ردیف بدون فیلتر بیمه/بازه ممنوع از نظر عملیاتی.

## ۶) EMR و گزارش نتیجه

- گزارش‌های فعلی نفس (UC-SPC-14، intake، clinical forms) از دادهٔ داخلی‌اند.
- چشم‌انداز: چند HisReception؛ هر کدام صفر یا چند گزارش؛ گزارش می‌تواند per حوزه (`ParaclinicChild` / کلینیک رفته‌شده) باشد.
- تا فید انجام‌شده (`orders_performed` یا معادل) یا PACS نرسد، نتیجهٔ بیمارستانی خودکار به پرونده وصل نمی‌شود؛ موج ۵ فقط entity/UI/seed آماده است.
- جزئیات future: [`../processes/future/README.md`](../processes/future/README.md) و [`his-reception-emr.md`](../processes/future/his-reception-emr.md).

## ۷) قواعد کانونیکال اسکریپت (غیرقابل نقض)

قبل از هر کلید مقایسه، upsert مپینگ، یا تطبیق کدملی/موبایل:

| ورودی | کانونیکال |
|-------|-----------|
| ارقام فارسی `۰-۹` و عربی-Indic `٠-٩` | ASCII `0-9` |
| حروف `ي` و `ك` عربی | `ی` و `ک` فارسی |
| مقایسهٔ متنی آزاد | حذف ZWNJ و علامت‌های جهت (مثل فرانت `normalizeText`) |
| کدملی / موبایل | پس از ارقام ASCII → `IranNationalId` / `IranMobile` |
| ذخیرهٔ نمایشی | خام HIS در `*Raw` مجاز؛ **کلید مپ و تطبیق فقط کانونیکال** |

مثال بدون PII: `۰۱۲` ≡ `012` ≡ `٠١٢`؛ `ك` ≡ `ک`؛ `ي` ≡ `ی`.

**مرجع کد موجود:** بک `DigitNormalizer` / `IranNationalId`؛ فرانت `toLatinDigits` / `normalizePersianLetters` / `normalizePersianInput`.

**وضعیت موج ۶:** `HisValueMapResolver` و `HisExternalValueMapRepository` کلید را با `PersianTextNormalizer.NormalizeForHisMapKey` (ارقام + ي/ك + ZWNJ) کانونیکال می‌کنند؛ discrepancy تلفن با `IranMobile.Normalize`.

## ۸) تداخل با دامنهٔ زنده (خلاصه)

| مورد | تداخل |
|------|--------|
| UC-ADM-33/35 + UI Apply | بستهٔ موج ۲: Enrich-only؛ رستر از فایل |
| `ScheduledVisitDate` vs `ReceptionDate` | دو معنی جدا |
| `ClinicalVisit` | ظرف فرم بالینی؛ ≠ HisReception |
| تاهل/رده/واحد | در ویوی بیمار نیست → منبع اکسل |
| Specialties / service_groups | معنی گمراه‌کننده نسبت به سند درخواست |
| مقیاس و بیمهٔ آزاد | sync بدون scope خطرناک |

## ۹) گپ‌لیست درخواست از بیمارستان (اولویت)

1. شفاف‌سازی یا ویوی جدا برای **شناسه پایدار بیمار** (اگر غیر از کدملی دارند) در کنار `ReceptionId`
2. تخصص بالینی واقعی پزشک (جدا از درجه/مقطع فعلی)
3. فید انجام‌شده غیرمالی (`orders_performed` یا معادل) برای گزارش نتیجه
4. کیفیت `NationalNo` و `BirthDate` (ردیف‌های خالی/جعلی؛ تولد مشکوک)
5. خروجی‌های غایب طبق [درخواست](integration-data-request-his-pacs.md) در صورت نیاز محصول

## ۱۰) امنیت اتصال

رشتهٔ اتصال HIS فقط env / `dotnet user-secrets` — در ریپو، سند عمومی بیمارستان، و commit ممنوع.

---

`RealityMapVersion: 1.1` · موج ۱ SQL فقط‌خواندنی ۱۴۰۵/۰۹/۲۵

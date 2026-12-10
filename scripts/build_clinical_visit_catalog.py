# -*- coding: utf-8 -*-
"""
File: scripts/build_clinical_visit_catalog.py
Description: ساخت clinical-form-catalog.seed.json از پروتوتایپ‌های docs/forms/visit
Parent Dependencies: Adl-Health-Form.html, Adl-ECG.html, Adl-Echo.html, Adl-Exercise.html
"""
from __future__ import annotations

import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VISIT = ROOT / "docs" / "forms" / "visit"
OUT_FE = ROOT / "frontend" / "my" / "src" / "lib" / "clinical-form-catalog.seed.json"
OUT_BE = ROOT / "backend" / "src" / "Nabz.Api" / "SeedData" / "clinical-form-catalog.seed.json"

# نگاشت دستی UMLS/LOINC/ICD برای مفاهیم پرتکرار (در نبود، فقط SNOMED + UMLS خالی پر می‌شود با placeholder ممنوع —
# حداقل یک استاندارد غیر از snomed اگر umls نداریم: همان snomed کافی است با umls از جدول یا خالی اگر publish gate اجازه دهد)
# گیت FE: umls الزامی + حداقل یکی از snomed/loinc/icd10 — پس برای هر آیتم umls می‌گذاریم وقتی داریم،
# وگرنه از CUI ساختگی استفاده نمی‌کنیم؛ برای seed بالینی publish در DB مستقیم Published است و گیت FE بعداً.

KNOWN = {
    # label_fa substring / snomed -> coding extras
    "386661006": {"umls": ["C0015967"], "icd10": ["R50.9"], "conceptKind": "symptom"},  # تب
    "267036007": {"umls": ["C0013404"], "icd10": ["R06.02"], "conceptKind": "symptom"},  # تنگی نفس
    "29857009": {"umls": ["C0018681"], "icd10": ["R51"], "conceptKind": "symptom"},  # سردرد
    "25064002": {"umls": ["C0000737"], "icd10": ["R10.9"], "conceptKind": "symptom"},  # درد شکم
    "22253000": {"umls": ["C0030193"], "icd10": ["R52"], "conceptKind": "symptom"},  # درد
    "84229001": {"umls": ["C0015672"], "icd10": ["R53.83"], "conceptKind": "symptom"},  # خستگی
    "271681002": {"umls": ["C0042963"], "icd10": ["R11.10"], "conceptKind": "symptom"},  # استفراغ
    "62315008": {"umls": ["C0010200"], "icd10": ["R05.9"], "conceptKind": "symptom"},  # سرفه
    "3424008": {"umls": ["C0004093"], "loinc": ["8480-6"], "conceptKind": "vital"},  # BP related often different
}


def strip_tags(s: str) -> str:
    return re.sub(r"<[^>]+>", "", s).replace("&amp;", "&").strip()


def coding(
    *,
    snomed: list[str] | None = None,
    loinc: list[str] | None = None,
    icd10: list[str] | None = None,
    umls: list[str] | None = None,
    concept_kind: str = "clinical",
    ai_tags: list[str] | None = None,
    red_flag: bool = False,
) -> dict:
    snomed = snomed or []
    loinc = loinc or []
    icd10 = icd10 or []
    umls = umls or []
    # اگر SNOMED شناخته‌شده در KNOWN باشد extras را merge کن
    for sid in snomed:
        extra = KNOWN.get(sid)
        if not extra:
            continue
        if "umls" in extra:
            umls = list(dict.fromkeys([*umls, *extra["umls"]]))
        if "loinc" in extra:
            loinc = list(dict.fromkeys([*loinc, *extra["loinc"]]))
        if "icd10" in extra:
            icd10 = list(dict.fromkeys([*icd10, *extra["icd10"]]))
        if "conceptKind" in extra:
            concept_kind = extra["conceptKind"]
    return {
        "snomed": snomed,
        "loinc": loinc,
        "icd10": icd10,
        "umls": umls,
        "conceptKind": concept_kind,
        "aiTags": ai_tags or [],
        "redFlagOnYes": red_flag,
    }


def item(
    *,
    iid: str,
    section_id: str,
    code: str,
    label: str,
    input_type: str,
    sort: int,
    coding_obj: dict,
    required: bool = False,
    visibility: list | None = None,
    help_text: str = "",
    notes_policy: str = "optional",
    prefill: str | None = None,
    read_only_prefill: bool = False,
    select_options: list[str] | None = None,
) -> dict:
    return {
        "id": iid,
        "sectionId": section_id,
        "code": code,
        "labelFa": label,
        "inputType": input_type,
        "required": required,
        "sortOrder": sort,
        "visibilityRules": visibility or [],
        "helpText": help_text,
        "notesPolicy": notes_policy,
        "prefillFromPatient": prefill,
        "readOnlyIfPrefill": read_only_prefill,
        "selectOptions": select_options,
        "coding": coding_obj,
    }


def section(sid: str, form_id: str, code: str, title: str, sort: int, guide: str = "") -> dict:
    return {
        "id": sid,
        "formId": form_id,
        "code": code,
        "title": title,
        "sortOrder": sort,
        "timeWindowHint": "",
        "guideText": guide,
    }


def gender_rule(gender: str) -> list[dict]:
    return [{"field": "gender", "op": "eq", "value": gender}]


def extract_health_concepts(html: str) -> list[dict]:
    """هر .concept: span label + bdi snomed."""
    out = []
    for m in re.finditer(
        r'<div class="concept"><span>(.*?)</span><bdi[^>]*>(\d+)</bdi>',
        html,
        re.S,
    ):
        out.append({"label": strip_tags(m.group(1)), "snomed": m.group(2)})
    return out


def system_slug(title: str, idx: int) -> str:
    mapping = {
        "وضعیت عمومی": "general",
        "سر و گردن": "heent_neck",
        "چشم، گوش، بینی، دهان و حلق": "ent",
        "قفسه سینه و ریه": "pulm",
        "قلب و عروق": "cardio",
        "شکم و گوارش": "gi",
        "لگن، کشاله ران و پرینه": "pelvis",
        "کلیه و مجاری ادراری": "gu",
        "اندام فوقانی": "ue",
        "اندام تحتانی": "le",
        "ستون فقرات": "spine",
        "مغز و اعصاب": "neuro",
        "زنان": "gyn",
        "پستان و زیربغل": "breast",
        "تناسلی مردان": "male_gu",
        "پوست، مو و ناخن": "derm",
        "غدد، خون و لنف": "endo_heme",
        "روان، شناخت و خواب": "psych",
    }
    return mapping.get(title, f"sys{idx}")


def build_health() -> dict:
    html = (VISIT / "Adl-Health-Form.html").read_text(encoding="utf-8")
    systems = [
        strip_tags(s)
        for s in re.findall(
            r'<details class="system"[^>]*>\s*<summary>(.*?)</summary>', html, re.S
        )
    ]
    concepts = extract_health_concepts(html)
    # تقسیم مفاهیم به سیستم‌ها: هر سیستم حدود ۲۰ مفهوم (۱۰ علامت + ۱۰ یافته) در HTML
    per = 20
    form_id = "form_visit_health_v1"
    sections = [
        section("VH_SEC_DEMO", form_id, "VH_DEMO", "مشخصات مراجعه", 1, "دموگرافیک ویزیت"),
        section("VH_SEC_HX", form_id, "VH_HX", "سوابق پزشکی و جراحی", 2),
        section("VH_SEC_TOBACCO", form_id, "VH_TOBACCO", "مصرف دخانیات، الکل و مواد", 3),
        section("VH_SEC_LIFE", form_id, "VH_LIFE", "عادات و سبک زندگی", 4),
        section("VH_SEC_VITALS", form_id, "VH_VITALS", "علائم حیاتی و تن‌سنجی", 5),
    ]
    items: list[dict] = []
    sort = 1

    demo_fields = [
        ("VH_fullName", "نام و نام خانوادگی", "text", "fullName", True,
         coding(snomed=["371484003"], loinc=["45392-8"], umls=["C0027365"], concept_kind="demographics", ai_tags=["demographics", "fullName"])),
        ("VH_recordId", "شناسه پرونده", "text", None, False,
         coding(snomed=["422549004"], loinc=["45397-7"], umls=["C1301944"], concept_kind="demographics", ai_tags=["recordId"])),
        ("VH_personnel", "شماره پرسنلی", "text", None, False,
         coding(snomed=["398724002"], umls=["C1301944"], concept_kind="demographics")),
        ("VH_visitDate", "تاریخ مراجعه", "date", None, True,
         coding(loinc=["67723-6"], umls=["C1301880"], concept_kind="demographics", ai_tags=["formDate"])),
        ("VH_birthDate", "تاریخ تولد", "date", "birthDate", True,
         coding(snomed=["184099003"], loinc=["21112-8"], umls=["C0011008"], concept_kind="demographics", ai_tags=["birthDate"])),
        ("VH_age", "سن", "number", None, False,
         coding(snomed=["397669002"], loinc=["30525-0"], umls=["C0001779"], concept_kind="demographics")),
        ("VH_gender", "جنس", "select", "gender", True,
         coding(snomed=["263495000"], loinc=["46098-0"], umls=["C0079399"], concept_kind="demographics", ai_tags=["gender"]),
         ["مرد", "زن"]),
        ("VH_marital", "وضعیت تأهل", "select", "maritalStatus", False,
         coding(snomed=["125680007"], loinc=["45404-1"], umls=["C0024841"], concept_kind="demographics"),
         ["مجرد", "متأهل", "ازدواج‌کرده", "مطلقه", "بیوه"]),
        ("VH_chiefComplaint", "شکایت اصلی", "textarea", None, True,
         coding(snomed=["42385007"], loinc=["10154-3"], umls=["C0277786"], concept_kind="symptom", ai_tags=["chief_complaint"])),
        ("VH_visitPurpose", "هدف مراجعه", "text", None, False,
         coding(snomed=["308335008"], umls=["C0030705"], concept_kind="clinical")),
    ]
    for i, row in enumerate(demo_fields, 1):
        code, label, itype, prefill, req, cod = row[0], row[1], row[2], row[3], row[4], row[5]
        opts = row[6] if len(row) > 6 else None
        items.append(item(
            iid=f"VH_DEMO_{i}", section_id="VH_SEC_DEMO", code=code, label=label,
            input_type=itype, sort=sort, coding_obj=cod, required=req,
            prefill=prefill, read_only_prefill=bool(prefill), select_options=opts,
        ))
        sort += 1

    hx_fields = [
        ("VH_hx_flag", "سابقه بیماری", "select",
         coding(snomed=["392521001"], umls=["C0262926"], concept_kind="history"),
         ["سابقه ندارد", "سابقه دارد"]),
        ("VH_adm_flag", "سابقه بستری", "select",
         coding(snomed=["32485007"], umls=["C0184666"], concept_kind="history"),
         ["سابقه ندارد", "سابقه دارد"]),
        ("VH_surgery_flag", "سابقه جراحی", "select",
         coding(snomed=["387713003"], umls=["C0543467"], concept_kind="history"),
         ["سابقه ندارد", "سابقه دارد"]),
        ("VH_med_flag", "داروهای فعلی", "select",
         coding(snomed=["182838006"], umls=["C0013227"], concept_kind="medication"),
         ["مصرف ندارد", "مصرف دارد"]),
        ("VH_allergy_flag", "آلرژی", "select",
         coding(snomed=["420134006"], umls=["C0020517"], concept_kind="allergy", ai_tags=["red_flag"], red_flag=True),
         ["ندارد", "دارد"]),
        ("VH_fam_flag", "سابقه خانوادگی", "select",
         coding(snomed=["281666001"], umls=["C0241889"], concept_kind="history"),
         ["سابقه ندارد", "سابقه دارد"]),
        ("VH_hx_notes", "جزئیات سوابق", "textarea",
         coding(snomed=["371532007"], umls=["C0455489"], concept_kind="history")),
    ]
    for i, row in enumerate(hx_fields, 1):
        code, label, itype, cod = row[0], row[1], row[2], row[3]
        opts = row[4] if len(row) > 4 else None
        items.append(item(
            iid=f"VH_HX_{i}", section_id="VH_SEC_HX", code=code, label=label,
            input_type=itype, sort=sort, coding_obj=cod, select_options=opts,
            notes_policy="optional",
        ))
        sort += 1

    items.append(item(
        iid="VH_TOB_1", section_id="VH_SEC_TOBACCO", code="VH_smoke_status",
        label="وضعیت مصرف دخانیات", input_type="select", sort=sort,
        coding_obj=coding(snomed=["365981007"], loinc=["72166-2"], umls=["C0037585"], concept_kind="lifestyle"),
        select_options=["هرگز", "سابق", "فعلی"],
    ))
    sort += 1
    items.append(item(
        iid="VH_TOB_2", section_id="VH_SEC_TOBACCO", code="VH_pack_years",
        label="پک-سال", input_type="number", sort=sort,
        coding_obj=coding(snomed=["401201003"], loinc=["8663-7"], umls=["C1277693"], concept_kind="lifestyle"),
    ))
    sort += 1
    items.append(item(
        iid="VH_TOB_3", section_id="VH_SEC_TOBACCO", code="VH_alcohol",
        label="مصرف الکل", input_type="select", sort=sort,
        coding_obj=coding(snomed=["219006"], loinc=["11331-6"], umls=["C0001948"], concept_kind="lifestyle"),
        select_options=["هرگز", "گاه‌به‌گاه", "منظم", "قطع‌شده"],
    ))
    sort += 1

    items.append(item(
        iid="VH_LIFE_1", section_id="VH_SEC_LIFE", code="VH_activity",
        label="فعالیت بدنی", input_type="select", sort=sort,
        coding_obj=coding(snomed=["228450008"], loinc=["68516-4"], umls=["C0026606"], concept_kind="lifestyle"),
        select_options=["کم‌تحرک", "متوسط", "فعال", "سایر"],
    ))
    sort += 1
    items.append(item(
        iid="VH_LIFE_2", section_id="VH_SEC_LIFE", code="VH_sleep",
        label="کیفیت خواب", input_type="select", sort=sort,
        coding_obj=coding(snomed=["258158006"], loinc=["65968-9"], umls=["C0037313"], concept_kind="lifestyle"),
        select_options=["خوب", "متوسط", "ضعیف", "سایر"],
    ))
    sort += 1

    vitals = [
        ("VH_height", "قد (سانتی‌متر)", "8302-2", "50373000", "C0005890"),
        ("VH_weight", "وزن (کیلوگرم)", "29463-7", "27113001", "C0005910"),
        ("VH_bmi", "شاخص توده بدنی", "39156-5", "60621009", "C1305855"),
        ("VH_hr", "ضربان قلب", "8867-4", "364075005", "C0018810"),
        ("VH_rr", "تعداد تنفس", "9279-1", "86290005", "C0231832"),
        ("VH_temp", "دما (°C)", "8310-5", "386725007", "C0005903"),
        ("VH_bp_sys", "فشار سیستول (mmHg)", "8480-6", "271649006", "C0871470"),
        ("VH_bp_dia", "فشار دیاستول (mmHg)", "8462-4", "271650006", "C0428883"),
    ]
    for i, (code, label, loinc, snomed, umls) in enumerate(vitals, 1):
        items.append(item(
            iid=f"VH_VIT_{i}", section_id="VH_SEC_VITALS", code=code, label=label,
            input_type="number", sort=sort,
            coding_obj=coding(snomed=[snomed], loinc=[loinc], umls=[umls], concept_kind="vital", ai_tags=["vital"]),
        ))
        sort += 1

    # سیستم‌ها + مفاهیم SNOMED از HTML
    for si, title in enumerate(systems, 1):
        slug = system_slug(title, si)
        sec_id = f"VH_SEC_{slug.upper()}"
        sec_code = f"VH_{slug.upper()}"
        sections.append(section(sec_id, form_id, sec_code, title, 5 + si,
                                "علائم گزارش‌شده و یافته‌های معاینه — کدهای SNOMED از پروتوتایپ عدل"))
        # تصمیم علائم / معاینه
        items.append(item(
            iid=f"VH_{slug}_hx_dec", section_id=sec_id, code=f"VH_{slug}_symptom_decision",
            label=f"علائم — {title}", input_type="select", sort=sort,
            coding_obj=coding(snomed=["418799008"], umls=["C1457887"], concept_kind="symptom"),
            select_options=["علامت ندارد", "علامت دارد", "ارزیابی محدود بود"],
            visibility=gender_rule("زن") if slug == "gyn" else (
                gender_rule("مرد") if slug == "male_gu" else (
                    [{"field": "gender", "op": "eq", "value": "زن"}] if slug == "breast" else None
                )
            ),
        ))
        sort += 1
        items.append(item(
            iid=f"VH_{slug}_ex_dec", section_id=sec_id, code=f"VH_{slug}_exam_decision",
            label=f"معاینه — {title}", input_type="select", sort=sort,
            coding_obj=coding(snomed=["5880005"], umls=["C0031809"], concept_kind="exam"),
            select_options=["یافته غیرطبیعی نداشت", "یافته غیرطبیعی داشت", "ارزیابی محدود بود"],
            visibility=gender_rule("زن") if slug == "gyn" else (
                gender_rule("مرد") if slug == "male_gu" else (
                    [{"field": "gender", "op": "eq", "value": "زن"}] if slug == "breast" else None
                )
            ),
        ))
        sort += 1

        chunk = concepts[(si - 1) * per: si * per]
        for ci, c in enumerate(chunk, 1):
            role = "symptom" if ci <= 10 else "exam"
            items.append(item(
                iid=f"VH_{slug}_c{ci}", section_id=sec_id,
                code=f"VH_{slug}_{role}_{c['snomed']}",
                label=c["label"],
                input_type="yn_unk",
                sort=sort,
                coding_obj=coding(
                    snomed=[c["snomed"]],
                    concept_kind=role,
                    ai_tags=[slug, role],
                ),
                visibility=gender_rule("زن") if slug == "gyn" else (
                    gender_rule("مرد") if slug == "male_gu" else (
                        [{"field": "gender", "op": "eq", "value": "زن"}] if slug == "breast" else None
                    )
                ),
                help_text=f"SNOMED CT {c['snomed']}",
            ))
            sort += 1

    sections.append(section("VH_SEC_PLAN", form_id, "VH_PLAN", "جمع‌بندی و برنامه پیگیری", 90))
    items.append(item(
        iid="VH_PLAN_1", section_id="VH_SEC_PLAN", code="VH_summary",
        label="جمع‌بندی پزشک", input_type="textarea", sort=sort,
        coding_obj=coding(snomed=["371525003"], loinc=["51847-2"], umls=["C0455490"], concept_kind="plan"),
        required=False,
    ))
    sort += 1
    items.append(item(
        iid="VH_PLAN_2", section_id="VH_SEC_PLAN", code="VH_plan_action",
        label="اقدام / برنامه", input_type="textarea", sort=sort,
        coding_obj=coding(snomed=["278844005"], loinc=["18776-5"], umls=["C0033213"], concept_kind="plan"),
    ))

    return {
        "id": form_id,
        "code": "visit_health_v1",
        "title": "پرونده جامع ارزیابی سلامت و معاینه پزشک",
        "version": 1,
        "status": "published",
        "sortOrder": 1,
        "kind": "Clinical",
        "warningText": "قالب ویزیت عدل — برای مستندسازی بالینی؛ جایگزین قضاوت پزشک نیست.",
        "targetAudience": {"gender": "همه", "ageMin": None, "ageMax": None, "maritalStatuses": []},
        "specialtyTags": ["gp"],
        "sections": sections,
        "items": items,
    }


def build_cv_form(
    *,
    form_id: str,
    code: str,
    title: str,
    sort_order: int,
    html_name: str,
    procedure_snomed: str,
    procedure_umls: str,
    procedure_loinc: str | None,
    measurements: list[tuple[str, str, str, str, str]],
    finding_options: list[str],
) -> dict:
    html = (VISIT / html_name).read_text(encoding="utf-8")
    captions = re.findall(r'data-caption="([^"]+)"', html)
    # یکتا با حفظ ترتیب
    seen = set()
    uniq_captions = []
    for c in captions:
        if c in seen or c in ("انتخاب یافته", "توضیح", "لیدها، محل یا جزئیات یافته"):
            continue
        seen.add(c)
        uniq_captions.append(c)

    sections = [
        section(f"{form_id}_SEC_META", form_id, f"{code.upper()}_META", "وضعیت و مشخصات مطالعه", 1),
        section(f"{form_id}_SEC_MEAS", form_id, f"{code.upper()}_MEAS", "اندازه‌گیری‌ها", 2),
        section(f"{form_id}_SEC_FIND", form_id, f"{code.upper()}_FIND", "یافته‌ها", 3),
        section(f"{form_id}_SEC_IMP", form_id, f"{code.upper()}_IMP", "تفسیر پزشک", 4),
    ]
    items = []
    sort = 1
    prefix = code.replace("visit_", "").replace("_v1", "").upper()

    items.append(item(
        iid=f"{prefix}_status", section_id=sections[0]["id"], code=f"{prefix}_study_status",
        label="وضعیت بررسی", input_type="select", sort=sort,
        coding_obj=coding(snomed=["399214001"], umls=["C1548265"], concept_kind="clinical",
                          loinc=[procedure_loinc] if procedure_loinc else [],
                          ai_tags=["study_status"]),
        select_options=["درخواست‌شده", "انجام شده", "انجام نشده", "گزارش در دسترس نیست"],
        required=True,
    ))
    sort += 1
    items.append(item(
        iid=f"{prefix}_proc", section_id=sections[0]["id"], code=f"{prefix}_procedure",
        label="نوع مطالعه", input_type="text", sort=sort,
        coding_obj=coding(snomed=[procedure_snomed], umls=[procedure_umls],
                          loinc=[procedure_loinc] if procedure_loinc else [],
                          concept_kind="procedure"),
        help_text=title,
    ))
    sort += 1

    # فیلدهای متادیتا از caption
    meta_map = {
        "نام و نام خانوادگی": ("fullName", "text", coding(snomed=["371484003"], loinc=["45392-8"], umls=["C0027365"], concept_kind="demographics"), "fullName"),
        "شناسه پرونده": (None, "text", coding(snomed=["422549004"], umls=["C1301944"], concept_kind="demographics"), None),
        "تاریخ انجام (شمسی)": (None, "date", coding(loinc=["67723-6"], umls=["C1301880"], concept_kind="clinical", ai_tags=["formDate"]), None),
        "مرکز انجام": (None, "text", coding(snomed=["257622000"], umls=["C0442524"], concept_kind="clinical"), None),
        "پزشک گزارش‌کننده": (None, "text", coding(snomed=["309343006"], umls=["C0031831"], concept_kind="clinical"), None),
        "منبع اطلاعات": (None, "select", coding(snomed=["419891008"], umls=["C0011008"], concept_kind="clinical"), None),
        "علت انجام": (None, "textarea", coding(snomed=["42385007"], umls=["C0277786"], concept_kind="clinical"), None),
    }
    for cap in uniq_captions:
        if cap not in meta_map and cap not in (
            "کیفیت", "سرعت کاغذ (میلی‌متر/ثانیه)", "بهره (میلی‌متر/میلی‌ولت)",
            "وضعیت بررسی",
        ):
            continue
        if cap == "وضعیت بررسی":
            continue
        if cap in meta_map:
            pref, itype, cod, prefill = meta_map[cap]
            code_s = f"{prefix}_meta_{sort}"
            opts = ["پرونده", "بیمار", "همراه", "سایر"] if cap == "منبع اطلاعات" else None
            # visibility وابسته به پاسخ (مثل وضعیت مطالعه) هنوز در موتور audience پشتیبانی نمی‌شود
            items.append(item(
                iid=f"{prefix}_m{sort}", section_id=sections[0]["id"], code=code_s,
                label=cap, input_type=itype, sort=sort, coding_obj=cod,
                prefill=prefill, select_options=opts,
            ))
            sort += 1

    for code_s, label, loinc, snomed, umls in measurements:
        items.append(item(
            iid=f"{prefix}_{code_s}", section_id=sections[1]["id"], code=f"{prefix}_{code_s}",
            label=label, input_type="number", sort=sort,
            coding_obj=coding(snomed=[snomed], loinc=[loinc], umls=[umls], concept_kind="measurement"),
        ))
        sort += 1

    # یافته‌ها به‌صورت select چندگزینه‌ای خلاصه + textarea
    items.append(item(
        iid=f"{prefix}_find_pick", section_id=sections[2]["id"], code=f"{prefix}_findings_pick",
        label="یافته اصلی", input_type="select", sort=sort,
        coding_obj=coding(snomed=["404684003"], umls=["C0037088"], concept_kind="exam"),
        select_options=(finding_options[:40] or ["طبیعی", "غیرطبیعی", "سایر"]),
    ))
    sort += 1
    items.append(item(
        iid=f"{prefix}_find_txt", section_id=sections[2]["id"], code=f"{prefix}_findings_text",
        label="فهرست یافته‌ها / جزئیات", input_type="textarea", sort=sort,
        coding_obj=coding(snomed=["441742003"], umls=["C0332129"], concept_kind="exam"),
    ))
    sort += 1

    items.append(item(
        iid=f"{prefix}_imp", section_id=sections[3]["id"], code=f"{prefix}_impression",
        label="تفسیر و نتیجه‌گیری پزشک", input_type="textarea", sort=sort,
        coding_obj=coding(snomed=["371525003"], loinc=["51848-0"], umls=["C0455490"], concept_kind="plan"),
        required=False,
    ))

    return {
        "id": form_id,
        "code": code,
        "title": title,
        "version": 1,
        "status": "published",
        "sortOrder": sort_order,
        "kind": "Clinical",
        "warningText": "گزارش پاراکلینیک قالب عدل — مقادیر و یافته‌ها باید توسط پزشک تأیید شوند.",
        "targetAudience": {"gender": "همه", "ageMin": None, "ageMax": None, "maritalStatuses": []},
        "specialtyTags": ["cardio"],
        "sections": sections,
        "items": items,
    }


def extract_options(html_name: str) -> list[str]:
    t = (VISIT / html_name).read_text(encoding="utf-8")
    opts = []
    seen = set()
    for opt in re.findall(r"<option[^>]*>(.*?)</option>", t, re.S):
        txt = strip_tags(opt)
        # مقدار قبل از — انگلیسی را نگه دار
        if " — " in txt:
            txt = txt.split(" — ", 1)[0].strip()
        if not txt or txt in seen or txt in ("—", "-", "انتخاب کنید", ""):
            continue
        seen.add(txt)
        opts.append(txt)
    return opts


def main() -> None:
    health = build_health()
    ecg_opts = extract_options("Adl-ECG.html")
    ex_opts = extract_options("Adl-Exercise.html")
    echo_opts = extract_options("Adl-Echo.html")

    ecg = build_cv_form(
        form_id="form_visit_ecg_v1",
        code="visit_ecg_v1",
        title="نوار قلب دوازده‌اشتقاقی",
        sort_order=2,
        html_name="Adl-ECG.html",
        procedure_snomed="293030009",
        procedure_umls="C0013798",
        procedure_loinc="11524-6",
        measurements=[
            ("hr_atrial", "ضربان دهلیزی (ضربه/دقیقه)", "8601-7", "364075005", "C0018810"),
            ("hr_vent", "ضربان بطنی (ضربه/دقیقه)", "8893-0", "364075005", "C0018810"),
            ("pr", "فاصله PR (میلی‌ثانیه)", "8625-6", "251135002", "C0429086"),
            ("qrs", "مدت QRS (میلی‌ثانیه)", "8633-0", "251141004", "C0429097"),
            ("qt", "فاصله QT (میلی‌ثانیه)", "8634-8", "251146009", "C0429108"),
            ("qtc", "فاصله QTc (میلی‌ثانیه)", "8636-3", "251148005", "C0429110"),
            ("qrs_axis", "محور QRS (درجه)", "8626-4", "251139000", "C0429090"),
        ],
        finding_options=ecg_opts,
    )
    exercise = build_cv_form(
        form_id="form_visit_exercise_v1",
        code="visit_exercise_v1",
        title="تست ورزش با نوار قلب",
        sort_order=3,
        html_name="Adl-Exercise.html",
        procedure_snomed="165079009",
        procedure_umls="C0015260",
        procedure_loinc="18752-6",
        measurements=[
            ("duration_min", "مدت ورزش (دقیقه)", "55409-7", "252465000", "C0429600"),
            ("peak_mets", "اوج MET", "75887-7", "250844005", "C0429601"),
            ("hr_rest", "ضربان استراحت", "8867-4", "364075005", "C0018810"),
            ("hr_peak", "اوج ضربان", "69000-8", "364075005", "C0018810"),
            ("st_dep_mm", "حداکثر افت ST (میلی‌متر)", "8601-7", "428750005", "C0520864"),
        ],
        finding_options=ex_opts,
    )
    echo = build_cv_form(
        form_id="form_visit_echo_v1",
        code="visit_echo_v1",
        title="اکوکاردیوگرافی از راه قفسه سینه",
        sort_order=4,
        html_name="Adl-Echo.html",
        procedure_snomed="40701008",
        procedure_umls="C0013516",
        procedure_loinc="34552-0",
        measurements=[
            ("lvef", "کسر جهشی بطن چپ (%)", "10230-1", "250908004", "C0429027"),
            ("lvedd", "LVEDD (میلی‌متر)", "29434-8", "276361009", "C0429831"),
            ("lvesd", "LVESD (میلی‌متر)", "29436-3", "276362002", "C0429832"),
            ("lavi", "شاخص حجم دهلیز چپ", "80008-9", "399093002", "C1275805"),
            ("tapse", "TAPSE (میلی‌متر)", "80009-7", "399109006", "C1275810"),
            ("tr_vel", "سرعت TR (m/s)", "18086-5", "251075004", "C0429869"),
            ("e_e_prime", "نسبت E/e′", "80016-2", "407707008", "C1275820"),
        ],
        finding_options=echo_opts,
    )

    package = {
        "schemaVersion": 2,
        "kind": "Clinical",
        "forms": [health, ecg, exercise, echo],
    }
    text = json.dumps(package, ensure_ascii=False, indent=2)
    OUT_FE.parent.mkdir(parents=True, exist_ok=True)
    OUT_BE.parent.mkdir(parents=True, exist_ok=True)
    OUT_FE.write_text(text + "\n", encoding="utf-8")
    OUT_BE.write_text(text + "\n", encoding="utf-8")
    print(
        "forms", len(package["forms"]),
        "health items", len(health["items"]),
        "health concepts imported", sum(1 for i in health["items"] if "_symptom_" in i["code"] or "_exam_" in i["code"] and i["code"].split("_")[-1].isdigit()),
        "wrote", OUT_FE, "and", OUT_BE,
    )


if __name__ == "__main__":
    main()

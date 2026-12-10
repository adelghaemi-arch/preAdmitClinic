# -*- coding: utf-8 -*-
"""Extract structure hints from docs/forms/visit HTML prototypes."""
from __future__ import annotations

import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
VISIT = ROOT / "docs" / "forms" / "visit"


def strip_tags(s: str) -> str:
    return re.sub(r"<[^>]+>", "", s).strip()


def parse_health(path: Path) -> dict:
    t = path.read_text(encoding="utf-8")
    systems = [strip_tags(s) for s in re.findall(
        r'<details class="system"[^>]*>\s*<summary>(.*?)</summary>', t, re.S
    )]
    bands = [strip_tags(b) for b in re.findall(r'<div class="band">(.*?)</div>', t, re.S)]
    concepts = []
    for block in re.findall(r'class="concept"[^>]*>(.*?)</(?:div|span)>', t, re.S):
        label = strip_tags(block.split("<bdi>")[0] if "<bdi>" in block else block)[:120]
        m = re.search(r"<bdi>(\d{4,})</bdi>", block)
        if m:
            concepts.append({"label": label, "snomed": m.group(1)})
    # fallback: any bdi near text
    if not concepts:
        for m in re.finditer(
            r"([^<>]{4,80})\s*<bdi>(\d{5,})</bdi>", t
        ):
            concepts.append({"label": m.group(1).strip(), "snomed": m.group(2)})
    field_ids = re.findall(r'\bid="([A-Za-z][\w-]*)"', t)
    return {
        "bands": bands,
        "systems": systems,
        "concepts": concepts,
        "unique_snomed": sorted({c["snomed"] for c in concepts}),
        "field_ids_sample": field_ids[:80],
        "field_id_count": len(field_ids),
    }


def parse_cv(path: Path) -> dict:
    t = path.read_text(encoding="utf-8")
    captions = re.findall(r'data-caption="([^"]+)"', t)
    options = []
    for opt in re.findall(r"<option[^>]*>(.*?)</option>", t, re.S):
        txt = strip_tags(opt)
        if txt and txt not in ("—", "-", ""):
            options.append(txt)
    return {
        "captions": captions,
        "option_count": len(options),
        "options_sample": options[:40],
        "h2": [strip_tags(h) for h in re.findall(r"<h2[^>]*>(.*?)</h2>", t, re.S)],
        "h3": [strip_tags(h) for h in re.findall(r"<h3[^>]*>(.*?)</h3>", t, re.S)],
    }


def main() -> None:
    out = {
        "health": parse_health(VISIT / "Adl-Health-Form.html"),
        "ecg": parse_cv(VISIT / "Adl-ECG.html"),
        "exercise": parse_cv(VISIT / "Adl-Exercise.html"),
        "echo": parse_cv(VISIT / "Adl-Echo.html"),
    }
    dest = ROOT / "scripts" / "_visit_forms_extract.json"
    dest.write_text(json.dumps(out, ensure_ascii=False, indent=2), encoding="utf-8")
    print(
        "health systems", len(out["health"]["systems"]),
        "concepts", len(out["health"]["concepts"]),
        "snomed", len(out["health"]["unique_snomed"]),
    )
    print("wrote", dest)


if __name__ == "__main__":
    main()

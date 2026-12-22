"""
TerraMind V3 Versioned Dataset Collection Registry & Anti-Leakage Validator
===========================================================================
Enforces strict separation between:
  1. soil_lab_observations      (Direct lab measurements: WoSIS, LUCAS, University Lab)
  2. soil_spatial_predictions   (Gridded ML predictions: SoilGrids 2.0 — NEVER lab ground truth)
  3. climate_observations       (NASA POWER, CHIRPS, synoptic stations)
  4. crop_suitability_reference (FAO GAEZ v5, EcoCrop — modeled suitability ONLY)
  5. crop_yield_observations    (Actual harvested yield records — separate modeling objective)
  6. fertilizer_response_trials (Controlled control-vs-treated field fertilizer experiments)
"""

from __future__ import annotations

import csv
import json
from pathlib import Path
from typing import Any

MANIFEST_PATH = Path(__file__).resolve().parent.parent.parent / "data" / "v3_collections" / "schema_manifest.json"


def load_v3_schema_manifest() -> dict[str, Any]:
    with open(MANIFEST_PATH, "r", encoding="utf-8") as fh:
        return json.load(fh)


def _is_present(val: Any) -> bool:
    return val is not None and str(val).strip() != ""


def validate_v3_collection_rows(
    collection_name: str,
    rows: list[dict[str, Any]],
) -> dict[str, Any]:
    """
    Validate a batch of dataset rows against the V3 versioned schema manifest.
    Catches:
      - Missing mandatory provenance columns (source, version, coordinates, units, QC, license)
      - Cross-collection leakage (SoilGrids in lab ground truth; GAEZ/EcoCrop in harvest yield ground truth)
      - Unannotated phosphorus extraction method (Olsen vs Bray vs Mehlich-3 mixing)
      - Out-of-bounds coordinates or implausible physical measurements
    """
    manifest = load_v3_schema_manifest()
    collections = manifest["collections"]
    if collection_name not in collections:
        raise ValueError(f"Unknown V3 dataset collection '{collection_name}'. Allowed: {sorted(collections.keys())}")

    spec = collections[collection_name]
    required_cols = list(spec["required_columns"])
    forbidden_tokens = [t.lower() for t in spec.get("forbidden_source_tokens", [])]
    p_rules = spec.get("extraction_method_rules") or {}

    if not rows:
        return {
            "collection": collection_name,
            "schema_version": manifest["schema_version"],
            "valid": False,
            "total_rows": 0,
            "valid_rows": 0,
            "rejected_rows": 0,
            "missing_required_columns": required_cols,
            "leakage_violations": [],
            "extraction_method_warnings": [],
            "row_errors": [{"row": 0, "error": "Empty dataset"}],
        }

    header_keys = set(rows[0].keys())
    missing_cols = [c for c in required_cols if c not in header_keys]

    leakage_violations: list[dict[str, Any]] = []
    extraction_warnings: list[dict[str, Any]] = []
    row_errors: list[dict[str, Any]] = []
    valid_count = 0
    seen_p_methods: set[str] = set()

    for idx, row in enumerate(rows, start=1):
        errs: list[str] = []

        for col in required_cols:
            if col in header_keys and not _is_present(row.get(col)):
                errs.append(f"Missing required value for '{col}'")

        # 1. Anti-leakage source & modeled-reference guard
        src_str = str(row.get("source_name") or "").lower()
        ver_str = str(row.get("dataset_version") or "").lower()
        modeled_flag = str(row.get("is_modeled_reference") or "").strip().lower() in {"true", "1", "yes"}
        if modeled_flag and spec.get("is_ground_truth", False):
            msg = f"Modeled reference record cannot enter ground-truth collection '{collection_name}'."
            errs.append(msg)
            leakage_violations.append({"row": idx, "reason": msg})

        for tok in forbidden_tokens:
            if tok in src_str or tok in ver_str:
                msg = f"Contamination blocked: source '{row.get('source_name')}' matches forbidden token '{tok}' for '{collection_name}'."
                errs.append(msg)
                leakage_violations.append({"row": idx, "reason": msg})
                break

        # 2. Coordinate sanity bounds
        try:
            if _is_present(row.get("latitude")):
                lat = float(row["latitude"])
                if not (-90.0 <= lat <= 90.0):
                    errs.append(f"Latitude {lat} out of [-90, 90]")
            if _is_present(row.get("longitude")):
                lon = float(row["longitude"])
                if not (-180.0 <= lon <= 180.0):
                    errs.append(f"Longitude {lon} out of [-180, 180]")
        except ValueError:
            errs.append("Non-numeric latitude/longitude")

        # 3. Physical & analytical method checks (prevents silent Olsen vs Bray vs Mehlich-3 mixing!)
        if _is_present(row.get("ph")):
            try:
                ph_v = float(row["ph"])
                if not (2.5 <= ph_v <= 11.5):
                    errs.append(f"Soil pH {ph_v} out of physical bounds [2.5, 11.5]")
            except ValueError:
                errs.append("Non-numeric pH")

        if _is_present(row.get("phosphorus")) or _is_present(row.get("baseline_p")):
            p_meth = str(row.get("extraction_method_p") or "").strip()
            if not p_meth:
                msg = "Phosphorus provided without 'extraction_method_p' (Olsen, Bray-1, Mehlich-3, and AB-DTPA are not interchangeable)."
                errs.append(msg)
                extraction_warnings.append({"row": idx, "reason": msg})
            else:
                seen_p_methods.add(p_meth)
                allowed_p = p_rules.get("allowed_p_methods")
                if allowed_p and p_meth not in allowed_p:
                    extraction_warnings.append({"row": idx, "reason": f"Unrecognized P extraction method '{p_meth}' (allowed: {allowed_p})"})

        if _is_present(row.get("actual_yield_t_ha")):
            try:
                yv = float(row["actual_yield_t_ha"])
                if yv < 0.0 or yv > 180.0:
                    errs.append(f"Actual yield {yv} t/ha out of plausible range [0, 180]")
            except ValueError:
                errs.append("Non-numeric actual_yield_t_ha")

        if errs:
            row_errors.append({"row": idx, "errors": errs})
        else:
            valid_count += 1

    if len(seen_p_methods) > 1:
        extraction_warnings.append({
            "row": 0,
            "reason": f"Multiple P extraction methods detected in one batch ({sorted(seen_p_methods)}): normalize or stratify by method before model training.",
        })

    is_valid = (len(missing_cols) == 0) and (len(leakage_violations) == 0) and (len(row_errors) == 0)
    return {
        "collection": collection_name,
        "schema_version": manifest["schema_version"],
        "is_ground_truth": bool(spec.get("is_ground_truth", False)),
        "valid": is_valid,
        "total_rows": len(rows),
        "valid_rows": valid_count,
        "rejected_rows": len(rows) - valid_count,
        "missing_required_columns": missing_cols,
        "detected_p_extraction_methods": sorted(seen_p_methods),
        "leakage_violations": leakage_violations,
        "extraction_method_warnings": extraction_warnings,
        "row_errors": row_errors[:25],
    }


def validate_v3_collection_csv(collection_name: str, csv_path: str | Path) -> dict[str, Any]:
    with open(csv_path, "r", encoding="utf-8-sig", newline="") as fh:
        reader = csv.DictReader(fh)
        rows = list(reader)
    return validate_v3_collection_rows(collection_name, rows)

"""
TerraMind V3 Independent Scientific Evaluation & Confidence Sensitivity Harness
===============================================================================
Implements industrial validation protocols strictly separated from synthetic dev tests:
  1. One-at-a-Time (OAT) Confidence Sensitivity Audit (verifies Diagnosis, Crop Fit,
     and Fertilizer confidence each respond dynamically to real uncertainty drivers).
  2. Real-World Crop Yield Observation Evaluator (computes Top-1 Accuracy, Top-3 Recall,
     NDCG@3, Macro-F1, Yield MAE/RMSE, Brier Score, and 5-bin ECE on independent
     `crop_yield_observations` CSVs while blocking modeled GAEZ/synthetic leakage).

Usage:
  python TerraMind.AI/scripts/run_v3_independent_evaluation.py
  python TerraMind.AI/scripts/run_v3_independent_evaluation.py --yield-csv path/to/real_trials.csv
"""

from __future__ import annotations

import argparse
import csv
import json
import math
import sys
from collections import Counter
from pathlib import Path
from typing import Any

AI_ROOT = Path(__file__).resolve().parent.parent
if str(AI_ROOT) not in sys.path:
    sys.path.insert(0, str(AI_ROOT))

from app.services.agronomy_rules_engine import CROP_BENCHMARKS, classify_soil_constraints  # noqa: E402
from app.services.dataset_registry_v3 import validate_v3_collection_rows  # noqa: E402


BASELINE_CALIBRATED_SOIL: dict[str, Any] = {
    "region": "Lower Saxony, Germany",
    "nitrogen": 140.0,
    "phosphorus": 40.0,
    "potassium": 180.0,
    "ph": 6.8,
    "ec": 0.6,
    "organic_carbon": 2.2,
    "temperature": 16.0,
    "rainfall": 600.0,
    "soil_texture": "Loamy",
    "irrigation_source": "rainfed",
    "sar": 1.5,
    "esp_pct": 2.0,
    "cec_cmol_kg": 22.0,
    "caco3_pct": 1.0,
    "zinc_mg_kg": 1.4,
    "iron_mg_kg": 14.0,
    "boron_mg_kg": 0.8,
    "bulk_density_g_cm3": 1.35,
    "soil_depth_cm": 30.0,
    "ph_method": "H2O_1:2.5",
    "p_method": "Olsen",
}


def run_confidence_oat_sensitivity() -> dict[str, Any]:
    """
    One-at-a-Time (OAT) sensitivity audit: perturbs one uncertainty driver at a time
    and verifies the expected confidence component drops strictly below baseline.
    """
    base_diag = classify_soil_constraints(**BASELINE_CALIBRATED_SOIL)
    base_u = base_diag["uncertainty_profile"]

    perturbations: list[tuple[str, dict[str, Any], str]] = [
        ("Missing SAR & ESP (sodicity unverified)", {"sar": None, "esp_pct": None}, "diagnosis_confidence_pct"),
        ("Borderline salinity (EC 4.0 dS/m)", {"ec": 4.0}, "diagnosis_confidence_pct"),
        ("Severe salinity stress (EC 9.0 dS/m)", {"ec": 9.0}, "crop_suitability_confidence_pct"),
        ("Severe soil acidity (pH 4.6)", {"ph": 4.6}, "crop_suitability_confidence_pct"),
        ("Uncalibrated global region (Machakos, Kenya)", {"region": "Machakos, Kenya"}, "crop_suitability_confidence_pct"),
        ("Extreme thermal stress (41 C)", {"temperature": 41.0}, "crop_suitability_confidence_pct"),
        ("Mehlich-3 P on calcareous soil (pH 8.1, CaCO3 12%)", {"ph": 8.1, "caco3_pct": 12.0, "p_method": "Mehlich-3"}, "fertilizer_confidence_pct"),
        ("Unspecified P extraction method", {"p_method": None}, "fertilizer_confidence_pct"),
    ]

    checks: list[dict[str, Any]] = []
    passed = 0
    for label, delta, expected_axis in perturbations:
        mod = {**BASELINE_CALIBRATED_SOIL, **delta}
        res = classify_soil_constraints(**mod)
        u = res["uncertainty_profile"]
        delta_val = round(u[expected_axis] - base_u[expected_axis], 2)
        ok = delta_val < 0.0
        if ok:
            passed += 1
        checks.append({
            "perturbation": label,
            "target_axis": expected_axis,
            "baseline_pct": base_u[expected_axis],
            "perturbed_pct": u[expected_axis],
            "delta_pct": delta_val,
            "responsive": ok,
        })

    return {
        "baseline_confidence": {
            "diagnosis_pct": base_u["diagnosis_confidence_pct"],
            "crop_fit_pct": base_u["crop_suitability_confidence_pct"],
            "fertilizer_pct": base_u["fertilizer_confidence_pct"],
        },
        "total_checks": len(checks),
        "responsive_checks": passed,
        "all_responsive": passed == len(checks),
        "checks": checks,
    }


def evaluate_real_crop_yield_observations(
    engine: Any,
    rows: list[dict[str, Any]],
) -> dict[str, Any]:
    """
    Evaluate TerraMind recommendations against independent real-world `crop_yield_observations`.
    Refuses contaminated/modeled inputs (e.g. GAEZ or synthetic rows).
    Computes: Top-1 Accuracy, Top-3 Recall, NDCG@3, Macro-F1, Yield MAE/RMSE, Brier Score, ECE.
    """
    schema_check = validate_v3_collection_rows("crop_yield_observations", rows)
    if not schema_check["valid"]:
        raise ValueError(
            f"Refusing to evaluate invalid or contaminated crop_yield_observations: "
            f"missing={schema_check['missing_required_columns']}, "
            f"leakage={schema_check['leakage_violations']}, "
            f"errors={schema_check['row_errors'][:3]}"
        )

    n = len(rows)
    top1_hits = 0
    top3_hits = 0
    ndcg3_sum = 0.0
    y_true_crops: list[str] = []
    y_pred_crops: list[str] = []
    yield_abs_errs: list[float] = []
    yield_sq_errs: list[float] = []
    calib_pairs: list[tuple[float, float]] = []

    for r in rows:
        payload: dict[str, Any] = {
            "region": r.get("region") or "Field Plot",
            "nitrogen": float(r.get("nitrogen") or 70.0),
            "phosphorus": float(r.get("phosphorus") or 30.0),
            "potassium": float(r.get("potassium") or 90.0),
            "ph": float(r.get("ph") or 7.0),
            "ec": float(r.get("ec_dsm") or 0.8),
            "organic_carbon": float(r.get("organic_carbon_pct") or 0.9),
            "temperature": float(r.get("temp_season_c") or 22.0),
            "humidity": float(r.get("humidity_season_pct") or 60.0),
            "rainfall": float(r.get("rainfall_season_mm") or 250.0),
            "soil_texture": r.get("soil_texture") or "Loamy",
            "season": r.get("season") or "Kharif",
            "irrigation_source": r.get("irrigation_regime") or None,
            "sar": float(r["sar"]) if r.get("sar") not in (None, "") else None,
            "esp_pct": float(r["esp_pct"]) if r.get("esp_pct") not in (None, "") else None,
            "cec_cmol_kg": float(r["cec_cmol_kg"]) if r.get("cec_cmol_kg") not in (None, "") else None,
            "p_method": r.get("extraction_method_p") or None,
        }
        pred = engine.predict(payload)
        top_crops = [c["crop"].strip().lower() for c in pred["top_crops"][:3]]
        actual_crop = str(r["crop_planted"]).strip().lower()
        success = str(r["crop_outcome_success"]).strip().lower() in {"true", "1", "yes"}

        y_true_crops.append(actual_crop)
        y_pred_crops.append(top_crops[0] if top_crops else "none")

        if top_crops and top_crops[0] == actual_crop:
            top1_hits += 1
        if actual_crop in top_crops:
            top3_hits += 1
            rank_idx = top_crops.index(actual_crop) + 1
            ndcg3_sum += 1.0 / math.log2(rank_idx + 1.0)

        # Separate Yield Error evaluation (benchmark expected yield vs actual harvested t/ha)
        actual_yield = float(r["actual_yield_t_ha"])
        bench_yield = float(CROP_BENCHMARKS.get(actual_crop, CROP_BENCHMARKS["maize"])["yield_t_ha"])
        err = actual_yield - bench_yield
        yield_abs_errs.append(abs(err))
        yield_sq_errs.append(err * err)

        # Calibration (crop confidence probability vs documented field success)
        conf_p = float(pred["soil_constraints"]["uncertainty_profile"]["crop_suitability_confidence_pct"]) / 100.0
        calib_pairs.append((max(0.05, min(0.99, conf_p)), 1.0 if success else 0.0))

    # Macro-F1 across observed crops
    labels = sorted(set(y_true_crops) | set(y_pred_crops))
    f1s: list[float] = []
    for lbl in labels:
        tp = sum(1 for yt, yp in zip(y_true_crops, y_pred_crops) if yt == lbl and yp == lbl)
        fp = sum(1 for yt, yp in zip(y_true_crops, y_pred_crops) if yt != lbl and yp == lbl)
        fn = sum(1 for yt, yp in zip(y_true_crops, y_pred_crops) if yt == lbl and yp != lbl)
        if tp == 0 and fp == 0 and fn == 0:
            continue
        prec = tp / (tp + fp) if (tp + fp) > 0 else 0.0
        rec = tp / (tp + fn) if (tp + fn) > 0 else 0.0
        f1s.append((2.0 * prec * rec / (prec + rec)) if (prec + rec) > 0 else 0.0)

    brier = sum((p - y) ** 2 for p, y in calib_pairs) / n
    ece = 0.0
    for b in range(5):
        lo, hi = b * 0.2, (b + 1) * 0.2 + (0.01 if b == 4 else 0.0)
        in_bin = [(p, y) for p, y in calib_pairs if lo <= p < hi]
        if in_bin:
            ece += (len(in_bin) / n) * abs(
                sum(p for p, _ in in_bin) / len(in_bin) - sum(y for _, y in in_bin) / len(in_bin)
            )

    return {
        "records_evaluated": n,
        "top1_accuracy_pct": round(100.0 * top1_hits / n, 2),
        "top3_recall_pct": round(100.0 * top3_hits / n, 2),
        "ndcg_at_3": round(ndcg3_sum / n, 4),
        "macro_f1": round(sum(f1s) / max(1, len(f1s)), 4),
        "yield_mae_t_ha": round(sum(yield_abs_errs) / n, 3),
        "yield_rmse_t_ha": round(math.sqrt(sum(yield_sq_errs) / n), 3),
        "brier_score": round(brier, 4),
        "expected_calibration_error": round(ece, 4),
        "observed_crop_counts": dict(Counter(y_true_crops)),
    }


def main() -> None:
    parser = argparse.ArgumentParser(description="TerraMind V3 Independent Scientific Evaluation Harness")
    parser.add_argument("--yield-csv", type=str, default=None, help="Path to real crop_yield_observations CSV")
    args = parser.parse_args()

    report: dict[str, Any] = {"oat_confidence_sensitivity": run_confidence_oat_sensitivity()}
    if args.yield_csv:
        from app.services.inference_service import TerraMindInferenceEngine

        engine = TerraMindInferenceEngine()
        engine.load()
        with open(args.yield_csv, "r", encoding="utf-8-sig", newline="") as fh:
            rows = list(csv.DictReader(fh))
        report["real_crop_yield_evaluation"] = evaluate_real_crop_yield_observations(engine, rows)

    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()

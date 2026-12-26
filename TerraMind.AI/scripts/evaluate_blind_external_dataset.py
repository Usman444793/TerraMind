"""
TerraMind V3.3 — Independent External Blind Validation & Statistical Calibration Harness
========================================================================================
Designed strictly for UNSEEN external laboratory & field datasets (e.g. 50-1,000+ records
from university soil labs, regional extension trials, or independent agronomists).

Zero tuning, zero synthetic inflation. Computes:
  1. Independent Reference Physics Cross-Check (standalone Maas-Hoffman, USDA Gapon,
     Schoonover Gypsum, and DAP 18% N credit — never using TerraMind's own helpers).
  2. Diagnosis & Fertility Accuracy (Accuracy, Macro-F1, Per-Class Precision/Recall).
  3. Crop Ranking Validity (Top-1 & Top-3 Agronomist Agreement, Per-Crop Precision/Recall,
     Kendall's Tau & Spearman's rho).
  4. Fertilizer & Amendment Error (MAE, RMSE vs. independent agronomist prescriptions).
  5. Statistical Confidence Calibration (Brier Score, ECE, 10-bin Reliability Diagram,
     plus stratified calibration by Geographic Region and Missing-Data % tier).
  6. Explicit Separation of Deterministic Rule Certainty vs. Statistical Confidence.
"""

from __future__ import annotations

import argparse
import csv
import json
import math
import subprocess
import sys
from collections import Counter, defaultdict
from pathlib import Path
from typing import Any

AI_ROOT = Path(__file__).resolve().parents[1]
REPO_ROOT = AI_ROOT.parent
sys.path.insert(0, str(AI_ROOT))

from app.services.agronomy_rules_engine import RULE_ENGINE_VERSION, calculate_scientific_prescription
from app.services.ecocrop_sqi_engine import CROP_KB_VERSION, ECOCROP_REGISTRY
from app.services.inference_service import TerraMindInferenceEngine

OPTIONAL_LAB_COLS = (
    "sar", "esp_pct", "cec_cmol_kg", "caco3_pct",
    "zinc_mg_kg", "iron_mg_kg", "boron_mg_kg",
    "soil_depth_cm", "bulk_density_g_cm3",
    "water_ec_ds_m", "water_sar", "water_rsc_meq_l",
)


def _git_hash() -> str:
    try:
        return subprocess.check_output(["git", "rev-parse", "--short", "HEAD"], cwd=str(REPO_ROOT), text=True).strip()
    except Exception:
        return "unknown"


def _parse_float(val: Any) -> float | None:
    if val is None:
        return None
    s = str(val).strip()
    if s == "" or s.lower() in {"null", "none", "na", "n/a", "nan", "-"}:
        return None
    return float(s)


def _parse_str(val: Any) -> str | None:
    if val is None:
        return None
    s = str(val).strip()
    return s if s and s.lower() not in {"null", "none", "na", "n/a"} else None


# ---------------------------------------------------------------------------
# 1. Independent Standalone Reference Physics Equations (Zero Engine Sharing)
# ---------------------------------------------------------------------------
def independent_gapon_esp(sar: float) -> float:
    g = -0.0126 + 0.01475 * sar
    return max(0.0, min(100.0, (100.0 * g) / (1.0 + g))) if g > -0.95 else 0.0


def independent_schoonover_pure_gypsum_t_ha(esp_pct: float, cec: float, depth_cm: float = 15.0, bd: float = 1.4, target_esp: float = 10.0) -> float:
    if esp_pct <= target_esp or cec <= 0:
        return 0.0
    return round(0.00086 * (esp_pct - target_esp) * cec * depth_cm * bd, 2)


def independent_maas_hoffman_yield(eff_ec: float, ec_t: float, ec_slope: float) -> float:
    if eff_ec <= ec_t:
        return 1.0
    return max(0.02, 1.0 - (ec_slope / 100.0) * (eff_ec - ec_t))


def classify_rule_certainty(sc: dict[str, Any], missing_frac: float) -> str:
    """Explicitly separates deterministic rule certainty from statistical model confidence."""
    state = sc.get("diagnostic_state", "WATCH")
    if state in ("OUT_OF_DOMAIN", "EXPERT_REVIEW") or sc.get("plausibility_blocked"):
        return "EXPERT_REVIEW_OR_OUT_OF_DOMAIN"
    if not (sc.get("sodicity") or {}).get("measured"):
        return "UNVERIFIED_MISSING_CRITICAL_LAB_PARAMETERS"
    if missing_frac > 0.25:
        return "PARTIAL_MEASURED_ESTIMATES_USED"
    return "MEASURED_LAB_CONFIRMED"


# ---------------------------------------------------------------------------
# 2. Pure-Python Statistical Calibration & Ranking Metrics
# ---------------------------------------------------------------------------
def compute_brier_and_ece(probs: list[float], outcomes: list[int], n_bins: int = 10) -> dict[str, Any]:
    """Compute Brier score, Expected Calibration Error (ECE), and 10-bin reliability diagram data."""
    n = len(probs)
    if n == 0:
        return {"n": 0, "brier_score": None, "ece": None, "reliability_bins": []}
    clamped = [max(0.0, min(1.0, float(p))) for p in probs]
    brier = sum((p - y) ** 2 for p, y in zip(clamped, outcomes)) / n

    bins: list[dict[str, Any]] = []
    ece = 0.0
    for b in range(n_bins):
        lo = b / n_bins
        hi = (b + 1) / n_bins
        idxs = [i for i, p in enumerate(clamped) if (lo <= p <= hi if b == n_bins - 1 else lo <= p < hi)]
        if not idxs:
            continue
        mean_p = sum(clamped[i] for i in idxs) / len(idxs)
        emp_acc = sum(outcomes[i] for i in idxs) / len(idxs)
        ece += (len(idxs) / n) * abs(emp_acc - mean_p)
        bins.append({
            "bin_range": f"{lo:.1f}-{hi:.1f}",
            "count": len(idxs),
            "mean_predicted_confidence": round(mean_p, 4),
            "empirical_accuracy": round(emp_acc, 4),
            "calibration_gap": round(emp_acc - mean_p, 4),
        })
    return {
        "n": n,
        "brier_score": round(brier, 4),
        "ece": round(ece, 4),
        "mean_predicted_confidence": round(sum(clamped) / n, 4),
        "empirical_accuracy": round(sum(outcomes) / n, 4),
        "reliability_bins": bins,
    }


def compute_classification_metrics(y_true: list[str], y_pred: list[str]) -> dict[str, Any]:
    n = len(y_true)
    if n == 0:
        return {"n": 0, "accuracy": None, "macro_f1": None, "weighted_f1": None, "per_class": {}, "confusion_matrix": {}}
    acc = sum(1 for a, b in zip(y_true, y_pred) if a == b) / n
    labels = sorted(set(y_true) | set(y_pred))
    per_class: dict[str, dict[str, Any]] = {}
    f1s: list[float] = []
    weighted_f1_num = 0.0
    total_support = 0
    cm: dict[str, dict[str, int]] = {t: {p: 0 for p in labels} for t in labels}
    for a, b in zip(y_true, y_pred):
        cm[a][b] += 1
    for lbl in labels:
        tp = cm[lbl][lbl]
        fp = sum(cm[t][lbl] for t in labels if t != lbl)
        fn = sum(cm[lbl][p] for p in labels if p != lbl)
        support = tp + fn
        prec = tp / (tp + fp) if (tp + fp) > 0 else 0.0
        rec = tp / (tp + fn) if (tp + fn) > 0 else 0.0
        f1 = (2 * prec * rec / (prec + rec)) if (prec + rec) > 0 else 0.0
        per_class[lbl] = {
            "support": support,
            "precision": round(prec, 4),
            "recall": round(rec, 4),
            "f1": round(f1, 4),
        }
        if support > 0:
            f1s.append(f1)
            weighted_f1_num += f1 * support
            total_support += support
    return {
        "n": n,
        "accuracy": round(acc, 4),
        "macro_f1": round(sum(f1s) / len(f1s), 4) if f1s else None,
        "weighted_f1": round(weighted_f1_num / total_support, 4) if total_support > 0 else None,
        "per_class": per_class,
        "confusion_matrix": cm,
    }


def compute_ndcg_at_k(expert_ranks: list[str], pred_ranks: list[str], k: int = 3) -> float | None:
    """Compute NDCG@k where expert_ranks[0] has graded relevance 3, [1] has 2, [2] has 1."""
    if not expert_ranks or not pred_ranks:
        return None
    rel_map = {crop: max(1, k - idx) for idx, crop in enumerate(expert_ranks[:k])}
    dcg = 0.0
    for idx, crop in enumerate(pred_ranks[:k]):
        rel = rel_map.get(crop, 0)
        if rel > 0:
            dcg += (2 ** rel - 1) / math.log2(idx + 2)
    ideal_rels = sorted(rel_map.values(), reverse=True)[:k]
    idcg = sum((2 ** rel - 1) / math.log2(idx + 2) for idx, rel in enumerate(ideal_rels))
    return round(dcg / idcg, 4) if idcg > 0 else 0.0


def compute_kendall_tau_and_spearman(expert_ranks: list[str], pred_ranks: list[str]) -> tuple[float | None, float | None]:
    """Rank correlation between expert Top-K ordering and TerraMind ordering over their shared candidates."""
    shared = [c for c in expert_ranks if c in pred_ranks]
    if len(shared) < 2:
        return None, None
    exp_pos = [expert_ranks.index(c) for c in shared]
    pred_pos = [pred_ranks.index(c) for c in shared]
    m = len(shared)
    concordant = 0
    discordant = 0
    for i in range(m):
        for j in range(i + 1, m):
            d_exp = exp_pos[i] - exp_pos[j]
            d_pred = pred_pos[i] - pred_pos[j]
            if d_exp * d_pred > 0:
                concordant += 1
            elif d_exp * d_pred < 0:
                discordant += 1
    denom = m * (m - 1) / 2
    tau = (concordant - discordant) / denom if denom > 0 else 0.0

    # Spearman's rho on dense ranks of shared items
    exp_r = [sorted(exp_pos).index(v) + 1 for v in exp_pos]
    pred_r = [sorted(pred_pos).index(v) + 1 for v in pred_pos]
    mean_e = sum(exp_r) / m
    mean_p = sum(pred_r) / m
    num = sum((a - mean_e) * (b - mean_p) for a, b in zip(exp_r, pred_r))
    den = math.sqrt(sum((a - mean_e) ** 2 for a in exp_r) * sum((b - mean_p) ** 2 for b in pred_r))
    rho = (num / den) if den > 1e-9 else 0.0
    return round(tau, 4), round(rho, 4)


def compute_regression_errors(y_true: list[float], y_pred: list[float]) -> dict[str, Any]:
    n = len(y_true)
    if n == 0:
        return {"n": 0, "mae": None, "rmse": None}
    diffs = [p - t for t, p in zip(y_true, y_pred)]
    mae = sum(abs(d) for d in diffs) / n
    rmse = math.sqrt(sum(d * d for d in diffs) / n)
    return {"n": n, "mae": round(mae, 2), "rmse": round(rmse, 2)}


# ---------------------------------------------------------------------------
# 3. Core Blind Evaluation Pipeline
# ---------------------------------------------------------------------------
def evaluate_external_records(rows: list[dict[str, Any]], engine: TerraMindInferenceEngine | None = None) -> dict[str, Any]:
    """Run TerraMind unmodified over external laboratory records and score against independent ground truth."""
    if engine is None:
        engine = TerraMindInferenceEngine()
        engine.load()

    diag_true: list[str] = []
    diag_pred: list[str] = []
    fert_true: list[str] = []
    fert_pred: list[str] = []

    crop_top1_true: list[str] = []
    crop_top1_pred: list[str] = []
    top1_hits = 0
    top3_hits = 0
    crop_eval_n = 0
    kendall_vals: list[float] = []
    spearman_vals: list[float] = []
    ndcg3_vals: list[float] = []
    # Strict V4 Phase 3 separation: never conflate agronomist opinion, historical crop planted, and observed crop yield!
    historical_planted_n = 0
    historical_planted_top3_hits = 0
    observed_yield_records = 0

    # Calibration arrays (predicted confidence in [0,1] vs empirical binary correctness)
    diag_cal_p: list[float] = []
    diag_cal_y: list[int] = []
    crop_cal_p: list[float] = []
    crop_cal_y: list[int] = []

    region_cal: dict[str, tuple[list[float], list[int]]] = defaultdict(lambda: ([], []))
    missing_tier_cal: dict[str, tuple[list[float], list[int]]] = defaultdict(lambda: ([], []))

    # Fertilizer/Amendment error tracking
    rx_pairs: dict[str, tuple[list[float], list[float]]] = {
        "urea_kg_ha": ([], []),
        "dap_kg_ha": ([], []),
        "mop_kg_ha": ([], []),
        "gypsum_t_ha": ([], []),
        "lime_t_ha": ([], []),
    }

    physics_checks_run = 0
    physics_drifts: list[dict[str, Any]] = []
    rule_certainty_counts: Counter[str] = Counter()
    per_row_summary: list[dict[str, Any]] = []

    for idx, raw in enumerate(rows):
        sid = _parse_str(raw.get("sample_id")) or f"EXT-{idx+1:04d}"
        region = _parse_str(raw.get("region")) or "Unknown"
        inp: dict[str, Any] = {
            "region": region,
            "ph": float(raw["ph"]),
            "ec": float(raw.get("ec_dsm", raw.get("ec", 1.0))),
            "organic_carbon": float(raw.get("organic_carbon_pct", raw.get("organic_carbon", 0.75))),
            "nitrogen": float(raw.get("nitrogen_kg_ha", raw.get("nitrogen", 60.0))),
            "phosphorus": float(raw.get("phosphorus_kg_ha", raw.get("phosphorus", 30.0))),
            "potassium": float(raw.get("potassium_kg_ha", raw.get("potassium", 80.0))),
            "soil_texture": _parse_str(raw.get("soil_texture")) or "Loamy",
            "season": _parse_str(raw.get("season")) or "Kharif",
            "irrigation_source": _parse_str(raw.get("irrigation_source")),
            "temperature": float(raw.get("temperature_c", raw.get("temperature", 25.0))),
            "humidity": float(raw.get("humidity_pct", raw.get("humidity", 55.0))),
            "rainfall": float(raw.get("rainfall_mm", raw.get("rainfall", 80.0))),
            "ph_method": _parse_str(raw.get("ph_method")),
            "p_method": _parse_str(raw.get("p_method")),
        }
        missing_opt = 0
        for col in OPTIONAL_LAB_COLS:
            val = _parse_float(raw.get(col))
            inp[col] = val
            if val is None:
                missing_opt += 1
        missing_frac = missing_opt / len(OPTIONAL_LAB_COLS)
        missing_tier = "0%_complete" if missing_opt == 0 else ("1_to_25%_missing" if missing_frac <= 0.25 else "gt_25%_missing")

        pred = engine.predict(inp)
        sc = pred["soil_constraints"]
        u = sc["uncertainty_profile"]
        top_crops = pred["top_crops"]
        pred_names = [c["crop"].lower() for c in top_crops]
        top1 = pred_names[0] if pred_names else "maize"

        certainty_cls = classify_rule_certainty(sc, missing_frac)
        rule_certainty_counts[certainty_cls] += 1

        # Target crop for fertilizer comparison: use expert_top1_crop if present so doses compare apples-to-apples!
        exp_top1 = (_parse_str(raw.get("expert_top1_crop")) or _parse_str(raw.get("observed_crop_grown")) or "").lower()
        rx_target = exp_top1 if exp_top1 else top1
        rx = calculate_scientific_prescription(
            current_n=inp["nitrogen"], current_p=inp["phosphorus"], current_k=inp["potassium"],
            current_ph=inp["ph"], current_ec=inp["ec"], organic_carbon=inp["organic_carbon"],
            target_crop=rx_target,
            sar=inp["sar"], esp_pct=inp["esp_pct"], cec_cmol_kg=inp["cec_cmol_kg"],
            caco3_pct=inp["caco3_pct"], zinc_mg_kg=inp["zinc_mg_kg"], iron_mg_kg=inp["iron_mg_kg"],
            boron_mg_kg=inp["boron_mg_kg"], bulk_density_g_cm3=inp["bulk_density_g_cm3"],
            soil_depth_cm=inp["soil_depth_cm"], soil_texture=inp["soil_texture"],
            temperature=inp["temperature"], rainfall=inp["rainfall"],
            ph_method=inp["ph_method"], p_method=inp["p_method"], region=region,
            irrigation_source=inp["irrigation_source"], water_ec_ds_m=inp["water_ec_ds_m"],
            water_sar=inp["water_sar"], water_rsc_meq_l=inp["water_rsc_meq_l"],
        )

        # A. Independent Physics Cross-Checks
        eff_ec = max(inp["ec"], 1.5 * inp["water_ec_ds_m"]) if inp["water_ec_ds_m"] is not None else inp["ec"]
        for tc in top_crops:
            spec = ECOCROP_REGISTRY.get(tc["crop"])
            if spec:
                physics_checks_run += 1
                ref_mh = round(independent_maas_hoffman_yield(eff_ec, spec["ec_t"], spec["ec_slope"]), 3)
                got_mh = float(tc["suitability_factors"]["maas_hoffman_salinity_yield"])
                if abs(ref_mh - got_mh) > 0.015:
                    physics_drifts.append({"sample_id": sid, "check": "maas_hoffman", "crop": tc["crop"], "ref": ref_mh, "got": got_mh})

        # Verify DAP 18% N credit stoichiometry independently
        ferts = rx.get("commercial_fertilizers_kg_ha") or {}
        nb = rx.get("nutrient_balance_kg_ha") or {}
        dap_val = float(ferts.get("dap_18_46_0", 0.0))
        if dap_val > 0:
            physics_checks_run += 1
            ref_n_dap = round(dap_val * 0.18, 1)
            got_n_dap = float(nb.get("n_credited_from_dap_18pct", 0.0))
            if abs(ref_n_dap - got_n_dap) > 0.2:
                physics_drifts.append({"sample_id": sid, "check": "dap_18pct_n_credit", "ref": ref_n_dap, "got": got_n_dap})

        # Verify Schoonover gypsum independently when confirmed sodic & not held
        amends = rx.get("soil_amendments") or []
        gyp_item = next((a for a in amends if a.get("rule_id") == "AMEND-GYPSUM-SODIC"), None)
        if gyp_item and inp["esp_pct"] is not None and inp["cec_cmol_kg"] is not None and inp["esp_pct"] > 10.0:
            physics_checks_run += 1
            ref_pure = independent_schoonover_pure_gypsum_t_ha(
                inp["esp_pct"], inp["cec_cmol_kg"],
                inp["soil_depth_cm"] or 15.0, inp["bulk_density_g_cm3"] or 1.4,
            )
            got_pure = float(gyp_item.get("pure_gypsum_t_ha", 0.0))
            if abs(ref_pure - got_pure) > 0.05:
                physics_drifts.append({"sample_id": sid, "check": "schoonover_gypsum", "ref": ref_pure, "got": got_pure})

        # B. Diagnosis & Fertility Ground-Truth Evaluation
        exp_diag = _parse_str(raw.get("expert_diagnosis_state"))
        if exp_diag:
            ed = exp_diag.upper()
            pd_state = str(sc["diagnostic_state"]).upper()
            diag_true.append(ed)
            diag_pred.append(pd_state)
            hit = 1 if ed == pd_state else 0
            p_conf = float(u["diagnosis_confidence_pct"]) / 100.0
            diag_cal_p.append(p_conf)
            diag_cal_y.append(hit)
            region_cal[region][0].append(p_conf)
            region_cal[region][1].append(hit)
            missing_tier_cal[missing_tier][0].append(p_conf)
            missing_tier_cal[missing_tier][1].append(hit)

        exp_fert = _parse_str(raw.get("expert_fertility_class"))
        if exp_fert:
            fert_true.append(exp_fert.strip().lower())
            fert_pred.append(str(pred["fertility_class"]).strip().lower())

        # C. Crop Ranking Ground-Truth Evaluation (3 Strictly Separated Tracks)
        exp_rank_list = [
            c.lower() for c in (
                _parse_str(raw.get("expert_top1_crop")),
                _parse_str(raw.get("expert_top2_crop")),
                _parse_str(raw.get("expert_top3_crop")),
            ) if c
        ]
        hist_crop = (_parse_str(raw.get("observed_crop_grown")) or "").lower()
        obs_yield = _parse_float(raw.get("observed_yield_t_ha"))
        if hist_crop:
            historical_planted_n += 1
            if hist_crop in pred_names:
                historical_planted_top3_hits += 1
        if obs_yield is not None:
            observed_yield_records += 1

        if exp_rank_list:
            crop_eval_n += 1
            crop_top1_true.append(exp_rank_list[0])
            crop_top1_pred.append(top1)
            is_top1_hit = 1 if top1 == exp_rank_list[0] else 0
            is_top3_hit = 1 if exp_rank_list[0] in pred_names else 0
            top1_hits += is_top1_hit
            top3_hits += is_top3_hit
            crop_cal_p.append(float(u["crop_suitability_confidence_pct"]) / 100.0)
            crop_cal_y.append(is_top3_hit)
            tau, rho = compute_kendall_tau_and_spearman(exp_rank_list, pred_names)
            if tau is not None:
                kendall_vals.append(tau)
            if rho is not None:
                spearman_vals.append(rho)
            ndcg3 = compute_ndcg_at_k(exp_rank_list, pred_names, k=3)
            if ndcg3 is not None:
                ndcg3_vals.append(ndcg3)

        # D. Fertilizer & Amendment Error vs Agronomist Prescription
        if _parse_float(raw.get("expert_urea_kg_ha")) is not None:
            rx_pairs["urea_kg_ha"][0].append(float(raw["expert_urea_kg_ha"]))
            rx_pairs["urea_kg_ha"][1].append(float(ferts.get("urea_46_0_0", 0.0)))
        if _parse_float(raw.get("expert_dap_kg_ha")) is not None:
            rx_pairs["dap_kg_ha"][0].append(float(raw["expert_dap_kg_ha"]))
            rx_pairs["dap_kg_ha"][1].append(float(ferts.get("dap_18_46_0", 0.0)))
        if _parse_float(raw.get("expert_mop_kg_ha")) is not None:
            rx_pairs["mop_kg_ha"][0].append(float(raw["expert_mop_kg_ha"]))
            rx_pairs["mop_kg_ha"][1].append(float(ferts.get("mop_0_0_60", 0.0)))
        if _parse_float(raw.get("expert_gypsum_t_ha")) is not None:
            got_gyp = float(gyp_item.get("commercial_gypsum_75pct_t_ha", 0.0)) if gyp_item else 0.0
            rx_pairs["gypsum_t_ha"][0].append(float(raw["expert_gypsum_t_ha"]))
            rx_pairs["gypsum_t_ha"][1].append(got_gyp)
        if _parse_float(raw.get("expert_lime_t_ha")) is not None:
            lime_item = next((a for a in amends if a.get("rule_id") == "AMEND-LIME-ACID"), None)
            got_lime = round(float(lime_item.get("quantity_kg_ha", 0.0)) / 1000.0, 2) if lime_item else 0.0
            rx_pairs["lime_t_ha"][0].append(float(raw["expert_lime_t_ha"]))
            rx_pairs["lime_t_ha"][1].append(got_lime)

        per_row_summary.append({
            "sample_id": sid,
            "region": region,
            "missing_data_pct": round(missing_frac * 100.0, 1),
            "deterministic_rule_certainty": certainty_cls,
            "diagnostic_state": sc["diagnostic_state"],
            "sqi": pred["soil_health_score"],
            "predicted_top3": pred_names,
            "expert_top3": exp_rank_list,
            "diag_confidence_pct": u["diagnosis_confidence_pct"],
            "crop_confidence_pct": u["crop_suitability_confidence_pct"],
        })

    return {
        "evaluation_protocol": "TerraMind-V3.3-Independent-Blind-External-Validation",
        "git_commit": _git_hash(),
        "rule_engine_version": RULE_ENGINE_VERSION,
        "crop_kb_version": CROP_KB_VERSION,
        "total_external_samples": len(rows),
        "independent_physics_reference_check": {
            "checks_executed": physics_checks_run,
            "drift_violations": len(physics_drifts),
            "zero_physics_drift": len(physics_drifts) == 0,
            "drifts": physics_drifts[:25],
        },
        "deterministic_rule_certainty_distribution": dict(rule_certainty_counts),
        "diagnosis_evaluation": compute_classification_metrics(diag_true, diag_pred),
        "fertility_evaluation": compute_classification_metrics(fert_true, fert_pred),
        "crop_ranking_evaluation": {
            "agronomist_opinion_track": {
                "n": crop_eval_n,
                "top1_agreement": round(top1_hits / crop_eval_n, 4) if crop_eval_n else None,
                "top3_agreement": round(top3_hits / crop_eval_n, 4) if crop_eval_n else None,
                "mean_ndcg_at_3": round(sum(ndcg3_vals) / len(ndcg3_vals), 4) if ndcg3_vals else None,
                "mean_kendall_tau": round(sum(kendall_vals) / len(kendall_vals), 4) if kendall_vals else None,
                "mean_spearman_rho": round(sum(spearman_vals) / len(spearman_vals), 4) if spearman_vals else None,
                "per_crop_top1_metrics": compute_classification_metrics(crop_top1_true, crop_top1_pred),
            },
            "historical_crop_planted_track": {
                "n": historical_planted_n,
                "top3_coverage": round(historical_planted_top3_hits / historical_planted_n, 4) if historical_planted_n else None,
                "note": "Historical planting reflects farmer choice/market tradition, kept strictly separate from agronomist optimality.",
            },
            "observed_yield_track": {
                "n": observed_yield_records,
                "note": "Observed harvest yield (t/ha) kept strictly separate from subjective ranking or suitability scores.",
            },
            "n": crop_eval_n,
            "top1_agreement": round(top1_hits / crop_eval_n, 4) if crop_eval_n else None,
            "top3_agreement": round(top3_hits / crop_eval_n, 4) if crop_eval_n else None,
            "mean_ndcg_at_3": round(sum(ndcg3_vals) / len(ndcg3_vals), 4) if ndcg3_vals else None,
            "mean_kendall_tau": round(sum(kendall_vals) / len(kendall_vals), 4) if kendall_vals else None,
            "mean_spearman_rho": round(sum(spearman_vals) / len(spearman_vals), 4) if spearman_vals else None,
        },
        "fertilizer_and_amendment_errors": {
            k: compute_regression_errors(yt, yp) for k, (yt, yp) in rx_pairs.items()
        },
        "statistical_confidence_calibration": {
            "note": "Measures empirical statistical calibration (Brier & ECE) separately from deterministic rule certainty.",
            "diagnosis_calibration": compute_brier_and_ece(diag_cal_p, diag_cal_y),
            "crop_top3_calibration": compute_brier_and_ece(crop_cal_p, crop_cal_y),
            "calibration_by_region": {
                reg: compute_brier_and_ece(ps, ys) for reg, (ps, ys) in sorted(region_cal.items())
            },
            "calibration_by_missing_data_tier": {
                tier: compute_brier_and_ece(ps, ys) for tier, (ps, ys) in sorted(missing_tier_cal.items())
            },
        },
        "sample_results": per_row_summary,
    }


def main() -> None:
    parser = argparse.ArgumentParser(description="TerraMind V3.3 Blind External Laboratory Validation & Calibration Evaluator")
    parser.add_argument("--input", required=True, help="Path to unseen external laboratory CSV")
    parser.add_argument("--output", default=str(REPO_ROOT / "docs" / "TerraMind_V33_External_Validation_Report.json"), help="Output JSON report path")
    args = parser.parse_args()

    in_path = Path(args.input)
    if not in_path.exists():
        print(f"ERROR: External validation CSV not found: {in_path}", file=sys.stderr)
        sys.exit(1)

    with open(in_path, "r", encoding="utf-8-sig", newline="") as fh:
        rows = list(csv.DictReader(fh))
    if not rows:
        print("ERROR: CSV contains header only (0 external soil samples). Populate with real laboratory records first.", file=sys.stderr)
        sys.exit(2)

    report = evaluate_external_records(rows)
    out_path = Path(args.output)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    out_path.write_text(json.dumps(report, indent=2), encoding="utf-8")

    print(f"=== TerraMind V3.3 External Validation Report ({report['total_external_samples']} samples) ===")
    print(f"Git Commit: {report['git_commit']} | Rules: {report['rule_engine_version']} | Crop KB: {report['crop_kb_version']}")
    print(f"Physics Cross-Check : {report['independent_physics_reference_check']['checks_executed']} checks, {report['independent_physics_reference_check']['drift_violations']} drifts")
    print(f"Diagnosis Accuracy  : {report['diagnosis_evaluation']['accuracy']} (Macro-F1={report['diagnosis_evaluation']['macro_f1']})")
    print(f"Crop Top-1 / Top-3  : {report['crop_ranking_evaluation']['top1_agreement']} / {report['crop_ranking_evaluation']['top3_agreement']} (Kendall tau={report['crop_ranking_evaluation']['mean_kendall_tau']})")
    print(f"Diagnosis Brier/ECE : {report['statistical_confidence_calibration']['diagnosis_calibration']['brier_score']} / {report['statistical_confidence_calibration']['diagnosis_calibration']['ece']}")
    print(f"Saved Full Report   : {out_path}")


if __name__ == "__main__":
    main()

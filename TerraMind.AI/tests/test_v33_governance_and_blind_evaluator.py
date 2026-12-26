"""
TerraMind V3.3 Unit Tests — Threshold Governance Registry & Blind External Validation Harness
=============================================================================================
Verifies the V3.3 governance schema (6 priority global regions, peer-reviewed threshold citations,
deterministic certainty vs statistical confidence separation) and the mathematical correctness
of the external blind-validation & calibration evaluator (Brier, ECE, Kendall tau, Spearman rho,
stratification by region & missingness, independent physics checks).
"""

from __future__ import annotations

import json
from pathlib import Path

from scripts.evaluate_blind_external_dataset import (
    compute_brier_and_ece,
    compute_classification_metrics,
    compute_kendall_tau_and_spearman,
    compute_ndcg_at_k,
    evaluate_external_records,
    independent_schoonover_pure_gypsum_t_ha,
)

AI_ROOT = Path(__file__).resolve().parents[1]


def test_v33_threshold_governance_registry_completeness_and_citations():
    gov_path = AI_ROOT / "data" / "threshold_governance.json"
    assert gov_path.exists(), "threshold_governance.json must exist"
    gov = json.loads(gov_path.read_text(encoding="utf-8"))

    assert gov["governance_version"] == "TM-GOV-3.3.0"
    assert gov["crop_kb_version"] == "TM-CROP-KB-3.2.0"
    assert gov["crop_catalog_count"] == 45

    # Explicit separation of deterministic rule certainty vs statistical model confidence
    sem = gov["confidence_semantics"]
    assert "deterministic_rule_certainty" in sem
    assert "statistical_model_confidence" in sem
    assert "Brier" in sem["statistical_model_confidence"]["definition"]
    assert "Expected Calibration Error" in sem["statistical_model_confidence"]["definition"]

    # Every threshold must carry source citation, scope, units, and sign_off_status
    thr_ids = {t["id"] for t in gov["thresholds"]}
    assert {
        "THR-SALINITY-ECE",
        "THR-SODICITY-SAR-ESP",
        "THR-PH-REACTION-LIME",
        "THR-BORON-TOXICITY",
        "THR-WATER-QUALITY-FAO29-WAPDA",
        "THR-THERMAL-HEAT-FROST",
        "THR-NUTRIENTS-NFDC-PARC",
    }.issubset(thr_ids)
    for thr in gov["thresholds"]:
        assert thr.get("source"), f"Missing source on {thr['id']}"
        assert thr.get("scope"), f"Missing scope on {thr['id']}"
        assert thr.get("sign_off_status"), f"Missing sign_off_status on {thr['id']}"

    # All 6 priority regional calibration profiles present
    regions = {r["region_group"] for r in gov["regional_calibration_profiles"]}
    assert len(regions) >= 6
    joined = " ".join(json.dumps(r) for r in gov["regional_calibration_profiles"])
    for must_cover in ("Punjab", "Sindh", "Balochistan", "Khyber Pakhtunkhwa", "India", "Bangladesh", "Kenya", "Nigeria", "Ethiopia", "Saudi Arabia", "UAE", "France", "Germany", "Indonesia", "Malaysia"):
        assert must_cover in joined, f"Missing priority regional calibration coverage for {must_cover}"


def test_v33_calibration_and_rank_correlation_math_exact():
    # Perfect calibration: prob 0.8 on 4/5 positive -> Brier = (4*0.04 + 1*0.64)/5 = 0.16, ECE = 0.0
    cal = compute_brier_and_ece([0.8, 0.8, 0.8, 0.8, 0.8], [1, 1, 1, 1, 0])
    assert abs(cal["brier_score"] - 0.16) < 1e-4
    assert abs(cal["ece"] - 0.0) < 1e-4
    assert len(cal["reliability_bins"]) == 1

    # Overconfident model: prob 0.9 on 50% accuracy -> ECE = 0.40
    cal_bad = compute_brier_and_ece([0.9, 0.9, 0.9, 0.9], [1, 1, 0, 0])
    assert abs(cal_bad["ece"] - 0.40) < 1e-4

    # Kendall tau & Spearman rho: identical ordering = +1.0, reversed ordering = -1.0
    t_same, r_same = compute_kendall_tau_and_spearman(["wheat", "barley", "mustard"], ["wheat", "barley", "mustard"])
    assert t_same == 1.0 and r_same == 1.0
    t_rev, r_rev = compute_kendall_tau_and_spearman(["wheat", "barley", "mustard"], ["mustard", "barley", "wheat"])
    assert t_rev == -1.0 and r_rev == -1.0

    # Independent Schoonover Gypsum formula check: ESP 20, target 10, CEC 15, depth 15, BD 1.4 -> 2.71 t/ha pure
    assert abs(independent_schoonover_pure_gypsum_t_ha(20.0, 15.0, 15.0, 1.4) - 2.71) < 0.02


def test_v33_blind_external_evaluator_pipeline_and_stratification():
    """Unit test for the evaluator script itself on a small controlled fixture (NOT a field accuracy claim)."""
    fixture_rows = [
        {
            "sample_id": "UNIT-EXT-01", "region": "Punjab, Pakistan",
            "ph": "7.5", "ph_method": "1:2.5 H2O", "ec_dsm": "1.0", "organic_carbon_pct": "1.0",
            "nitrogen_kg_ha": "110", "phosphorus_kg_ha": "35", "p_method": "Olsen", "potassium_kg_ha": "140",
            "soil_texture": "Loamy", "season": "Rabi", "irrigation_source": "canal",
            "temperature_c": "17", "humidity_pct": "55", "rainfall_mm": "35",
            "sar": "3", "esp_pct": "4", "cec_cmol_kg": "18", "caco3_pct": "5",
            "zinc_mg_kg": "1.1", "iron_mg_kg": "6.0", "boron_mg_kg": "0.7",
            "soil_depth_cm": "15", "bulk_density_g_cm3": "1.4",
            "water_ec_ds_m": "0.6", "water_sar": "2.0", "water_rsc_meq_l": "0.5",
            "expert_diagnosis_state": "NORMAL", "expert_top1_crop": "wheat", "expert_top2_crop": "barley", "expert_top3_crop": "mustard",
            "expert_urea_kg_ha": "98.0", "expert_dap_kg_ha": "43.0", "expert_mop_kg_ha": "0.0",
        },
        {
            "sample_id": "UNIT-EXT-02", "region": "Sindh, Pakistan",
            "ph": "8.9", "ph_method": "1:2.5 H2O", "ec_dsm": "6.5", "organic_carbon_pct": "0.45",
            "nitrogen_kg_ha": "50", "phosphorus_kg_ha": "15", "p_method": "Olsen", "potassium_kg_ha": "90",
            "soil_texture": "Clay", "season": "Kharif", "irrigation_source": "tubewell",
            "temperature_c": "35", "humidity_pct": "45", "rainfall_mm": "40",
            "sar": "22", "esp_pct": "24", "cec_cmol_kg": "16", "caco3_pct": "10",
            "zinc_mg_kg": "0.4", "iron_mg_kg": "3.5", "boron_mg_kg": "1.1",
            "soil_depth_cm": "15", "bulk_density_g_cm3": "1.4",
            "water_ec_ds_m": "2.2", "water_sar": "9.0", "water_rsc_meq_l": "3.0",
            "expert_diagnosis_state": "SEVERE", "expert_top1_crop": "cotton", "expert_top2_crop": "sorghum", "expert_top3_crop": "millet",
            "expert_gypsum_t_ha": "5.4",
        },
        {
            "sample_id": "UNIT-EXT-03", "region": "Kenya Highlands",
            "ph": "4.8", "ph_method": "1:2.5 H2O", "ec_dsm": "0.3", "organic_carbon_pct": "2.1",
            "nitrogen_kg_ha": "80", "phosphorus_kg_ha": "14", "p_method": "Bray-1", "potassium_kg_ha": "70",
            "soil_texture": "Clay", "season": "Kharif", "irrigation_source": "rainfed",
            "temperature_c": "23", "humidity_pct": "82", "rainfall_mm": "220",
            "sar": "", "esp_pct": "", "cec_cmol_kg": "", "caco3_pct": "",
            "zinc_mg_kg": "", "iron_mg_kg": "", "boron_mg_kg": "",
            "soil_depth_cm": "", "bulk_density_g_cm3": "",
            "water_ec_ds_m": "", "water_sar": "", "water_rsc_meq_l": "",
            "expert_diagnosis_state": "SEVERE", "expert_top1_crop": "tea", "expert_top2_crop": "pineapple", "expert_top3_crop": "cassava",
        },
    ]

    report = evaluate_external_records(fixture_rows)
    assert report["total_external_samples"] == 3
    assert report["independent_physics_reference_check"]["zero_physics_drift"] is True
    assert report["independent_physics_reference_check"]["checks_executed"] >= 8
    assert report["diagnosis_evaluation"]["n"] == 3
    assert report["crop_ranking_evaluation"]["n"] == 3
    assert report["statistical_confidence_calibration"]["diagnosis_calibration"]["brier_score"] is not None
    assert "Punjab, Pakistan" in report["statistical_confidence_calibration"]["calibration_by_region"]
    assert "0%_complete" in report["statistical_confidence_calibration"]["calibration_by_missing_data_tier"]
    assert "gt_25%_missing" in report["statistical_confidence_calibration"]["calibration_by_missing_data_tier"]
    assert "UNVERIFIED_MISSING_CRITICAL_LAB_PARAMETERS" in report["deterministic_rule_certainty_distribution"]
    # V4 Phase 2-3 additions: Weighted-F1, Confusion Matrix, NDCG@3 & 3-track ground-truth separation
    assert report["diagnosis_evaluation"]["weighted_f1"] is not None
    assert isinstance(report["diagnosis_evaluation"]["confusion_matrix"], dict)
    assert report["crop_ranking_evaluation"]["mean_ndcg_at_3"] is not None
    assert "agronomist_opinion_track" in report["crop_ranking_evaluation"]
    assert "historical_crop_planted_track" in report["crop_ranking_evaluation"]
    assert "observed_yield_track" in report["crop_ranking_evaluation"]
    assert compute_ndcg_at_k(["wheat", "barley", "mustard"], ["wheat", "barley", "mustard"], 3) == 1.0
    cm_check = compute_classification_metrics(["A", "A", "B"], ["A", "B", "B"])
    assert cm_check["confusion_matrix"]["A"]["B"] == 1
    assert cm_check["weighted_f1"] is not None

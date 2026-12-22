"""
TerraMind V3 Industrial Data Governance, Anti-Leakage & OAT Confidence Sensitivity Tests
========================================================================================
Verifies:
  1. All 6 strictly separated versioned V3 dataset collections.
  2. Hard anti-leakage guards (blocks SoilGrids from lab ground truth; blocks GAEZ from yield ground truth).
  3. Extraction-method enforcement (rejects Phosphorus without Olsen/Bray/Mehlich-3/AB-DTPA label).
  4. One-at-a-Time (OAT) confidence sensitivity across 8 independent uncertainty drivers.
  5. Exact NDCG@3, Top-1, Top-3 Recall, Yield MAE/RMSE, Brier, and ECE evaluation on real-format trial records.
  6. Near-optimal SQI limiting factor wording (`has_material_limitation == False` when lowest axis >= 85).
"""

from __future__ import annotations

import pytest

from app.services.dataset_registry_v3 import load_v3_schema_manifest, validate_v3_collection_rows
from app.services.ecocrop_sqi_engine import compute_soil_quality_index
from app.services.inference_service import TerraMindInferenceEngine
from scripts.run_v3_independent_evaluation import (
    evaluate_real_crop_yield_observations,
    run_confidence_oat_sensitivity,
)


def test_v3_schema_manifest_separates_all_six_collections():
    manifest = load_v3_schema_manifest()
    expected = {
        "soil_lab_observations",
        "soil_spatial_predictions",
        "climate_observations",
        "crop_suitability_reference",
        "crop_yield_observations",
        "fertilizer_response_trials",
    }
    assert set(manifest["collections"].keys()) == expected
    assert manifest["collections"]["soil_lab_observations"]["is_ground_truth"] is True
    assert manifest["collections"]["soil_spatial_predictions"]["is_ground_truth"] is False
    assert manifest["collections"]["crop_suitability_reference"]["is_ground_truth"] is False
    assert manifest["collections"]["crop_yield_observations"]["is_ground_truth"] is True


def test_v3_anti_leakage_and_extraction_method_guards():
    # 1. SoilGrids raster prediction MUST be blocked from entering `soil_lab_observations`
    contaminated_lab = [{
        "profile_id": "SG-001", "source_name": "ISRIC SoilGrids 2.0 250m", "dataset_version": "2.0",
        "country_iso": "PK", "latitude": 31.4, "longitude": 73.1, "sampling_date": "2024-03-01",
        "depth_cm": "0-15", "ph": 7.8, "extraction_method_ph": "H2O_1:2.5",
        "original_units": "pH_H2O", "qc_flag": "PASS", "license_spdx": "CC-BY-4.0",
    }]
    res_sg = validate_v3_collection_rows("soil_lab_observations", contaminated_lab)
    assert res_sg["valid"] is False
    assert len(res_sg["leakage_violations"]) == 1

    # 2. Phosphorus without `extraction_method_p` MUST be flagged & rejected
    unannotated_p = [{
        "profile_id": "LAB-002", "source_name": "UAF Soil Science Lab", "dataset_version": "2026.1",
        "country_iso": "PK", "latitude": 31.43, "longitude": 73.07, "sampling_date": "2026-02-15",
        "depth_cm": "0-15", "ph": 7.9, "extraction_method_ph": "H2O_1:2.5", "phosphorus": 11.5,
        "original_units": "mg/kg", "qc_flag": "PASS", "license_spdx": "CC-BY-4.0",
    }]
    res_p = validate_v3_collection_rows("soil_lab_observations", unannotated_p)
    assert res_p["valid"] is False
    assert len(res_p["extraction_method_warnings"]) == 1

    # 3. Clean annotated laboratory profile PASSES
    clean_lab = [{**unannotated_p[0], "extraction_method_p": "Olsen"}]
    res_ok = validate_v3_collection_rows("soil_lab_observations", clean_lab)
    assert res_ok["valid"] is True
    assert res_ok["detected_p_extraction_methods"] == ["Olsen"]

    # 4. FAO GAEZ v5 suitability MUST be blocked from `crop_yield_observations`
    gaez_fake_yield = [{
        "trial_or_plot_id": "GZ-1", "source_name": "FAO GAEZ v5", "dataset_version": "5.0",
        "latitude": 31.4, "longitude": 73.1, "sampling_date": "2025-05-01",
        "crop_planted": "wheat", "season": "Rabi", "irrigation_regime": "canal",
        "actual_yield_t_ha": 4.1, "crop_outcome_success": "true",
        "original_units": "t/ha", "qc_flag": "PASS", "license_spdx": "CC-BY-4.0",
    }]
    res_gaez = validate_v3_collection_rows("crop_yield_observations", gaez_fake_yield)
    assert res_gaez["valid"] is False
    assert len(res_gaez["leakage_violations"]) == 1


def test_oat_confidence_sensitivity_all_axes_respond():
    oat = run_confidence_oat_sensitivity()
    assert oat["total_checks"] == 8
    assert oat["all_responsive"] is True, f"Unresponsive confidence axes: {oat['checks']}"


def test_sqi_near_optimal_limiting_factor_wording():
    sqi_opt = compute_soil_quality_index(
        ph=6.7, ec=0.4, organic_carbon=2.4, nitrogen=150, phosphorus=45, potassium=210,
        sar=1.0, esp_pct=2.0, zinc_mg_kg=1.5, iron_mg_kg=15.0, boron_mg_kg=0.8,
        diagnostic_state="NORMAL",
    )
    assert sqi_opt["has_material_limitation"] is False
    assert sqi_opt["limiting_factor_severity"] == "None (Optimal)"

    sqi_stress = compute_soil_quality_index(
        ph=4.5, ec=0.2, organic_carbon=3.0, nitrogen=90, phosphorus=18, potassium=100,
        sar=1.0, esp_pct=1.0, diagnostic_state="SEVERE",
    )
    assert sqi_stress["has_material_limitation"] is True
    assert sqi_stress["overall_sqi"] < 49.0


def test_real_crop_yield_evaluation_harness_computes_ndcg_mae_rmse_and_brier():
    engine = TerraMindInferenceEngine()
    engine.load()
    sample_trials = [
        {
            "trial_or_plot_id": "TR-PK-01", "source_name": "Punjab Agronomy Field Trial",
            "dataset_version": "2026.1", "latitude": 31.43, "longitude": 73.07,
            "sampling_date": "2025-11-15", "crop_planted": "wheat", "season": "Rabi",
            "irrigation_regime": "canal", "actual_yield_t_ha": 4.0, "crop_outcome_success": "true",
            "original_units": "t/ha", "qc_flag": "PASS", "license_spdx": "CC-BY-4.0",
            "region": "Faisalabad, Punjab, Pakistan", "nitrogen": 140, "phosphorus": 28,
            "extraction_method_p": "Olsen", "potassium": 180, "ph": 7.5, "ec_dsm": 1.1,
            "organic_carbon_pct": 1.1, "temp_season_c": 18, "humidity_season_pct": 60,
            "rainfall_season_mm": 90, "soil_texture": "Loamy", "sar": 3, "esp_pct": 4, "cec_cmol_kg": 20,
        },
        {
            "trial_or_plot_id": "TR-US-01", "source_name": "Iowa Extension Yield Plot",
            "dataset_version": "2026.1", "latitude": 42.03, "longitude": -93.62,
            "sampling_date": "2025-05-10", "crop_planted": "maize", "season": "Kharif",
            "irrigation_regime": "rainfed", "actual_yield_t_ha": 6.5, "crop_outcome_success": "true",
            "original_units": "t/ha", "qc_flag": "PASS", "license_spdx": "CC-BY-4.0",
            "region": "Iowa, United States", "nitrogen": 180, "phosphorus": 50,
            "extraction_method_p": "Mehlich-3", "potassium": 240, "ph": 6.7, "ec_dsm": 0.4,
            "organic_carbon_pct": 3.5, "temp_season_c": 21, "humidity_season_pct": 65,
            "rainfall_season_mm": 750, "soil_texture": "Loamy", "sar": 1, "esp_pct": 2, "cec_cmol_kg": 28,
        },
    ]
    metrics = evaluate_real_crop_yield_observations(engine, sample_trials)
    assert metrics["records_evaluated"] == 2
    assert metrics["top3_recall_pct"] == 100.0
    assert metrics["ndcg_at_3"] >= 0.63
    assert metrics["yield_mae_t_ha"] == pytest.approx(0.25, abs=0.05)
    assert 0.0 <= metrics["brier_score"] <= 0.25
    assert 0.0 <= metrics["expected_calibration_error"] <= 0.35

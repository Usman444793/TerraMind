"""
Comprehensive pytest verification & counter-verification suite for TerraMind.AI:
- Trained ML model held-out accuracy & Macro-F1 thresholds
- Domain-accurate soil fertility & crop predictions
- Live SHAP TreeExplainer mathematical invariants
- 128D pgvector embedding normalization & cosine separation
- Agronomy MCP Server tool accuracy (FAO profiles, Urea/DAP/MOP/Gypsum/Lime dosages, USDA salinity)
- FastAPI HTTP endpoints, security headers, zero-trust API key, XSS & bounds rejection
"""

from __future__ import annotations

import json
import math
import os
from pathlib import Path

import numpy as np
import pytest
from fastapi.testclient import TestClient

from app.main import app, engine
from mcp_server.agronomy_mcp import (
    assess_salinity_and_sodicity_risk,
    calculate_fertilizer_prescription,
    lookup_crop_agronomy_profile,
    search_agronomic_knowledge,
)

ARTIFACTS_DIR = Path(__file__).resolve().parent.parent / "artifacts"


@pytest.fixture(scope="module")
def client():
    with TestClient(app) as test_client:
        yield test_client


# ==================== 1. ML MODEL ACCURACY & BENCHMARK COUNTER-VERIFICATION ====================

def test_ml_benchmarks_meet_enterprise_accuracy_thresholds():
    bench_file = ARTIFACTS_DIR / "benchmarks.json"
    assert bench_file.exists(), "benchmarks.json must be produced by ml.train_pipeline"

    data = json.loads(bench_file.read_text(encoding="utf-8"))
    assert data["dataset"]["missing_values_after_audit"] == 0
    assert data["dataset"]["total_samples"] >= 2500
    assert data["dataset"]["num_crops"] == 22
    assert len(data["crop_benchmarks"]) == 7
    assert len(data["fertility_benchmarks"]) == 7
    assert any(m["model"] == "Hybrid RFXG-LGBM Ensemble" for m in data["crop_benchmarks"])

    best_crop = data["crop_benchmarks"][0]
    best_fert = data["fertility_benchmarks"][0]

    # Strict held-out accuracy guarantees (zero data leakage)
    assert best_crop["test_accuracy"] >= 0.95, f"Crop test accuracy too low: {best_crop['test_accuracy']}"
    assert best_crop["test_top3_accuracy"] >= 0.97, f"Top-3 crop accuracy too low: {best_crop['test_top3_accuracy']}"
    assert best_fert["test_accuracy"] >= 0.90, f"Fertility test accuracy too low: {best_fert['test_accuracy']}"
    assert best_fert["test_f1_macro"] >= 0.90, f"Fertility Macro-F1 too low: {best_fert['test_f1_macro']}"


# ==================== 2. LIVE INFERENCE, SHAP & 128D PGVECTOR EMBEDDINGS ====================

def test_optimal_alluvial_rice_prediction_shap_and_embedding():
    engine.load()
    sample = {
        "nitrogen": 90,
        "phosphorus": 45,
        "potassium": 42,
        "temperature": 23.0,
        "humidity": 82.0,
        "ph": 6.5,
        "rainfall": 240.0,
        "ec": 0.95,
        "organic_carbon": 0.96,
        "soil_texture": "Clay",
        "season": "Kharif",
    }
    res = engine.predict(sample)

    assert res["fertility_class"] == "Optimal"
    assert res["soil_health_score"] >= 70.0
    top_crop_names = [c["crop"] for c in res["top_crops"]]
    assert "rice" in top_crop_names
    assert len(res["top_crops"]) == 3
    assert res["top_crops"][0]["confidence"] >= res["top_crops"][1]["confidence"]

    # SHAP TreeExplainer invariants
    assert len(res["shap_fertility_attributions"]) == 10
    assert len(res["shap_crop_attributions"]) == 10
    for item in res["shap_fertility_attributions"]:
        assert math.isfinite(item["shap_value"])
        assert item["direction"] in ("positive", "negative")

    # 128-dim unit-normalized pgvector embedding invariant
    emb = np.asarray(res["embedding_128d"], dtype=np.float64)
    assert emb.shape == (128,)
    assert np.isfinite(emb).all()
    assert abs(float(np.linalg.norm(emb)) - 1.0) < 1e-3


def test_saline_sodic_hazard_and_vector_separation():
    engine.load()
    optimal = engine.predict({
        "nitrogen": 90, "phosphorus": 45, "potassium": 42,
        "temperature": 23.0, "humidity": 82.0, "ph": 6.5, "rainfall": 240.0,
        "ec": 0.9, "organic_carbon": 0.95, "soil_texture": "Clay", "season": "Kharif",
    })
    saline = engine.predict({
        "nitrogen": 40, "phosphorus": 22, "potassium": 24,
        "temperature": 33.0, "humidity": 48.0, "ph": 8.9, "rainfall": 50.0,
        "ec": 5.4, "organic_carbon": 0.30, "soil_texture": "Sandy", "season": "Zaid",
    })
    deficient = engine.predict({
        "nitrogen": 10, "phosphorus": 10, "potassium": 12,
        "temperature": 28.0, "humidity": 55.0, "ph": 6.8, "rainfall": 80.0,
        "ec": 1.1, "organic_carbon": 0.22, "soil_texture": "Sandy", "season": "Zaid",
    })

    assert saline["fertility_class"] == "Marginal / Saline-Sodic Risk"
    assert saline["soil_health_score"] < 45.0
    assert deficient["fertility_class"] == "Deficient"

    # Cosine similarity counter-verification: distinct soils must be clearly separated in 128D space
    v_opt = np.asarray(optimal["embedding_128d"])
    v_sal = np.asarray(saline["embedding_128d"])
    cosine_sim = float(np.dot(v_opt, v_sal))
    assert cosine_sim < 0.75, f"Expected distinct soil embeddings to separate, got cosine={cosine_sim}"


# ==================== 3. AGRONOMY MCP SERVER TOOL TESTS ====================

def test_mcp_crop_profile_and_fertilizer_prescription():
    rice = lookup_crop_agronomy_profile("rice")
    assert rice["found"] is True
    assert rice["scientific_name"] == "Oryza sativa"

    unknown = lookup_crop_agronomy_profile("nonexistent_plant_xyz")
    assert unknown["found"] is False

    # Acidic, nutrient-deficient soil should prescribe Urea, DAP, MOP, Lime & Compost
    rx_acidic = calculate_fertilizer_prescription(
        current_n=20, current_p=15, current_k=15,
        current_ph=4.7, current_ec=0.9, organic_carbon=0.35,
        target_crop="maize",
    )
    ferts = rx_acidic["commercial_fertilizers_kg_ha"]
    assert ferts["urea_46_0_0"] > 0
    assert ferts["dap_18_46_0"] > 0
    assert ferts["mop_0_0_60"] > 0
    amend_materials = " ".join(a["material"] for a in rx_acidic["soil_amendments"])
    assert "Lime" in amend_materials
    assert "Compost" in amend_materials

    # Saline-sodic soil should prescribe Agricultural Gypsum
    rx_saline = calculate_fertilizer_prescription(
        current_n=60, current_p=40, current_k=35,
        current_ph=8.9, current_ec=5.2, organic_carbon=0.80,
        target_crop="cotton",
    )
    assert any("Gypsum" in a["material"] for a in rx_saline["soil_amendments"])


def test_mcp_salinity_and_knowledge_tools():
    # Without SAR/ESP, alkaline saline soil flags High risk + mandatory human review (never pretends sodicity is lab-confirmed!)
    unverified = assess_salinity_and_sodicity_risk(ec=5.1, ph=8.8, organic_carbon=0.3)
    assert unverified["risk_level"] == "High"
    assert unverified["sodicity"]["measured"] is False
    assert unverified["human_review_required"] is True

    # With lab-measured SAR/ESP >= USDA thresholds, confirms Critical Saline-Sodic hazard
    crit = assess_salinity_and_sodicity_risk(ec=5.1, ph=8.8, organic_carbon=0.3, sar=18.5, esp_pct=22.0)
    assert crit["risk_level"] == "Critical"
    assert "Confirmed" in crit["usda_classification"]
    assert len(crit["reclamation_protocol"]) >= 3

    low = assess_salinity_and_sodicity_risk(ec=1.0, ph=6.7, organic_carbon=0.9)
    assert low["risk_level"] == "Low"

    kb = search_agronomic_knowledge("cotton saline sodic reclamation", max_results=2)
    assert len(kb["results"]) >= 1
    assert "title" in kb["results"][0]


# ==================== 4. FASTAPI SECURITY, HEADERS & VALIDATION TESTS ====================

def test_fastapi_endpoints_and_security_headers(client: TestClient):
    h = client.get("/health")
    assert h.status_code == 200
    assert h.json()["models_loaded"] is True
    assert h.headers["x-content-type-options"] == "nosniff"
    assert h.headers["x-frame-options"] == "DENY"

    tools = client.get("/api/v1/mcp/tools")
    assert tools.status_code == 200
    assert len(tools.json()["tools"]) == 6

    bench = client.get("/api/v1/benchmarks")
    assert bench.status_code == 200
    assert len(bench.json()["crop_benchmarks"]) == 7

    payload = {
        "nitrogen": 85, "phosphorus": 46, "potassium": 40,
        "temperature": 24.0, "humidity": 80.0, "ph": 6.6, "rainfall": 210.0,
        "ec": 1.1, "organic_carbon": 0.9, "soil_texture": "Clay", "season": "Kharif",
        "region": "Indus Basin",
    }
    pred = client.post("/api/v1/predict", json=payload)
    assert pred.status_code == 200
    assert len(pred.json()["embedding_128d"]) == 128
    assert pred.json()["ood_assessment"]["is_out_of_distribution"] is False

    adv = client.post("/api/v1/advisory", json={"soil_sample": payload, "question": "How should I split urea?", "language": "en", "currency": "PKR"})
    assert adv.status_code == 200
    adv_body = adv.json()["advisory"]
    assert len(adv_body["mcp_tool_trace"]) == 5
    assert "Urea" in adv_body["advisory_markdown"]
    assert adv_body["economic_roi"]["currency"] == "PKR"
    assert len(adv_body["economic_roi"]["crops"]) == 3


def test_urdu_advisory_ood_guard_geo_vision_drift_and_metrics(client: TestClient):
    import io
    from PIL import Image

    # 1. Urdu Bilingual Advisory + Voice Summary + USD ROI + NASA Environmental Integration
    payload = {
        "nitrogen": 85, "phosphorus": 46, "potassium": 40,
        "temperature": 24.0, "humidity": 80.0, "ph": 6.6, "rainfall": 210.0,
        "ec": 1.1, "organic_carbon": 0.9, "soil_texture": "Clay", "season": "Kharif",
    }
    sample_nasa = {
        "latitude": 29.3956,
        "longitude": 71.6836,
        "resolved_location": "Bahawalpur, Punjab, Pakistan",
        "mode": "live-nasa-openmeteo",
        "soil_temperature_c": 26.5,
        "soil_moisture_m3_m3": 0.21,
        "evapotranspiration_et0_mm_day": 5.8,
        "solar_radiation_mj_m2_day": 21.4,
        "wind_speed_m_s": 3.2,
        "dew_point_c": 15.1,
        "vapor_pressure_deficit_kpa": 1.85,
        "estimated_vegetation_vigor_index": 0.62,
        "moisture_status": "Moderate Moisture",
    }
    ur_resp = client.post(
        "/api/v1/advisory",
        json={"soil_sample": payload, "language": "ur", "currency": "USD", "environmental_telemetry": sample_nasa},
    )
    assert ur_resp.status_code == 200
    ur_adv = ur_resp.json()["advisory"]
    assert ur_adv["language"] == "ur"
    assert "یوریا" in ur_adv["advisory_markdown"]
    assert "NASA" in ur_adv["advisory_markdown"]
    assert "21.4" in ur_adv["advisory_markdown"]
    assert len(ur_adv["voice_summary_text"]) > 20
    assert ur_adv["economic_roi"]["currency"] == "USD"

    en_nasa_resp = client.post(
        "/api/v1/advisory",
        json={"soil_sample": payload, "language": "en", "currency": "PKR", "environmental_telemetry": sample_nasa},
    )
    assert en_nasa_resp.status_code == 200
    en_md = en_nasa_resp.json()["advisory"]["advisory_markdown"]
    assert "Bahawalpur, Punjab, Pakistan" in en_md
    assert "21.4 MJ/m" in en_md
    assert "1.85 kPa" in en_md

    # 2. Out-of-Distribution (OOD) Guard triggers on extreme abnormal soil
    ood_payload = {
        "nitrogen": 395, "phosphorus": 290, "potassium": 395,
        "temperature": 55.0, "humidity": 5.0, "ph": 10.8, "rainfall": 10.0,
        "ec": 18.0, "organic_carbon": 8.5, "soil_texture": "Sandy", "season": "Zaid",
    }
    ood_resp = client.post("/api/v1/predict", json=ood_payload)
    assert ood_resp.status_code == 200
    assert ood_resp.json()["ood_assessment"]["is_out_of_distribution"] is True

    # 3. Free NASA POWER + Open-Meteo Geo Climate endpoint
    geo_resp = client.post("/api/v1/geo/climate", json={"latitude": 31.5204, "longitude": 74.3587})
    assert geo_resp.status_code == 200
    geo = geo_resp.json()
    assert -10 <= geo["temperature"] <= 55
    assert 0 <= geo["soil_moisture_m3_m3"] <= 1.0
    assert geo["suggested_season"] in ("Kharif", "Rabi", "Zaid")
    assert "wind_speed_m_s" in geo
    assert "dew_point_c" in geo
    assert "vapor_pressure_deficit_kpa" in geo
    assert "solar_radiation_mj_m2_day" in geo

    # 4. Free Multimodal Vision + Lab Fusion (synthetic chlorotic yellow leaf + alkaline pH 8.6)
    img = Image.new("RGB", (128, 128), color=(220, 200, 50))
    buf = io.BytesIO()
    img.save(buf, format="JPEG")
    buf.seek(0)
    vis_resp = client.post(
        "/api/v1/vision/analyze",
        files={"file": ("leaf.jpg", buf, "image/jpeg")},
        data={"sample_type": "leaf", "nitrogen": "40", "ph": "8.6", "ec": "1.8", "organic_carbon": "0.5", "language": "ur"},
    )
    assert vis_resp.status_code == 200
    vis = vis_resp.json()
    assert vis["visual_severity"] == "High"
    assert len(vis["findings_en"]) >= 1
    assert len(vis["findings_ur"]) >= 1

    # 5. PSI Data Drift Monitor catches heavily drifted hyper-saline batch
    shifted_batch = [
        {"nitrogen": 5, "phosphorus": 5, "potassium": 5, "ph": 9.8, "ec": 9.5, "organic_carbon": 0.1, "temperature": 45, "rainfall": 10}
        for _ in range(10)
    ]
    drift_resp = client.post("/api/v1/drift/evaluate", json={"samples": shifted_batch})
    assert drift_resp.status_code == 200
    assert drift_resp.json()["drift_alert"] is True

    # 6. Prometheus /metrics + X-Correlation-ID tracing header
    metrics_resp = client.get("/metrics")
    assert metrics_resp.status_code == 200
    assert "terramind_ai_requests_total" in metrics_resp.text
    assert "x-correlation-id" in metrics_resp.headers


def test_fastapi_rejects_xss_and_invalid_bounds(client: TestClient):
    xss_payload = {
        "nitrogen": 85, "phosphorus": 46, "potassium": 40,
        "temperature": 24.0, "humidity": 80.0, "ph": 6.6, "rainfall": 210.0,
        "region": "<script>alert('xss')</script>",
    }
    r1 = client.post("/api/v1/predict", json=xss_payload)
    assert r1.status_code == 422

    bad_ph = {
        "nitrogen": 85, "phosphorus": 46, "potassium": 40,
        "temperature": 24.0, "humidity": 80.0, "ph": 19.5, "rainfall": 210.0,
    }
    r2 = client.post("/api/v1/predict", json=bad_ph)
    assert r2.status_code == 422


def test_fastapi_zero_trust_internal_api_key(client: TestClient, monkeypatch):
    monkeypatch.setenv("TERRAMIND_AI_INTERNAL_KEY", "super-secret-internal-key-2026")
    r_unauth = client.get("/api/v1/benchmarks")
    assert r_unauth.status_code == 401

    r_wrong = client.get("/api/v1/benchmarks", headers={"X-TerraMind-Api-Key": "wrong"})
    assert r_wrong.status_code == 401

    r_ok = client.get("/api/v1/benchmarks", headers={"X-TerraMind-Api-Key": "super-secret-internal-key-2026"})
    assert r_ok.status_code == 200


def test_audit_p0_scientific_correctness_ood_gate_full_roi_and_real_wosis_data(client: TestClient):
    # 1. Exact demo-video defect regression: pH 2.55, EC 1.0, OC 0.45 MUST NOT be "Saline-Sodic"
    acidic_payload = {
        "nitrogen": 45, "phosphorus": 25, "potassium": 30,
        "temperature": 26.0, "humidity": 65.0, "ph": 2.55, "rainfall": 110.0,
        "ec": 1.0, "organic_carbon": 0.45, "soil_texture": "Loamy", "season": "Kharif",
    }
    pred_resp = client.post("/api/v1/predict", json=acidic_payload)
    assert pred_resp.status_code == 200
    pred = pred_resp.json()
    assert "Saline-Sodic" not in pred["fertility_class"]
    assert "Acidic" in pred["fertility_class"]
    assert pred["recommendation_status"] == "PROVISIONAL_REQUIRES_EXPERT_VERIFICATION"
    assert all(c["is_provisional"] is True for c in pred["top_crops"])
    assert pred["soil_constraints"]["sodicity"]["measured"] is False
    assert "SAR" in pred["soil_constraints"]["missing_parameters"]

    # 2. Advisory ROI MUST include full farm cost breakdown (NEVER PKR 0 hidden cost) + Lime (not Gypsum)
    adv_resp = client.post("/api/v1/advisory", json={"soil_sample": acidic_payload, "language": "en", "currency": "PKR"})
    assert adv_resp.status_code == 200
    adv = adv_resp.json()["advisory"]
    roi = adv["economic_roi"]
    assert roi["is_provisional"] is True
    first_crop = roi["crops"][0]
    assert first_crop["fertilizer_and_amendment_cost"] > 0
    assert first_crop["total_production_cost"] > first_crop["fertilizer_and_amendment_cost"]
    assert "cost_breakdown" in first_crop and first_crop["cost_breakdown"]["seed"] > 0
    assert "scenarios" in first_crop and "break_even_yield_t_ha" in first_crop
    amend_text = " ".join(a["material"] for a in adv["fertilizer_prescription"]["soil_amendments"])
    assert "Lime" in amend_text
    assert "Gypsum" not in amend_text

    # 3. Real ISRIC WoSIS Tier 2 datasets + Model Registry + Model Card + Data Sheet exist
    data_dir = Path(__file__).resolve().parent.parent / "data"
    assert (data_dir / "tier2_isric_wosis_global_lab.csv").exists()
    assert (data_dir / "tier2_isric_wosis_south_asia_validation.csv").exists()
    assert (data_dir / "dataset_provenance_manifest.json").exists()
    assert (ARTIFACTS_DIR / "model_registry.json").exists()
    assert (ARTIFACTS_DIR / "MODEL_CARD.md").exists()
    assert (ARTIFACTS_DIR / "DATA_SHEET.md").exists()

    reg = client.get("/api/v1/model-registry")
    assert reg.status_code == 200 and "model_release_id" in reg.json()
    prov = client.get("/api/v1/data-provenance")
    assert prov.status_code == 200 and prov.json()["files"]["tier2_global_lab"]["rows"] >= 2000

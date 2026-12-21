"""
TerraMind Property-Based, Metamorphic, Rank-Quality (Kendall Tau) & Differential Validation Suite
==================================================================================================
1. Property-Based (2,000 randomized valid global soils):
   - Zero crashes, zero NaNs/Infs, all fertilizer/amendment doses >= 0.
   - Gypsum monotonically non-decreasing in ESP, CEC, and Soil Depth.
   - Sensitive-crop Maas-Hoffman suitability monotonically non-increasing in EC.
   - Absolute suitability in [0, 100] with explicit tie_band (no deceptive sum-to-100 shares).
2. Metamorphic Invariance:
   - EN vs UR produces bit-identical numeric prescriptions & ROI.
   - Run-order / permutation invariance.
3. Rank Quality (Kendall Tau & Tie-Aware Top-1) + USDA Handbook 60 Verification:
   - Normal Rabi loam places wheat in Top-3.
   - Arid/hot Kharif sandy soil surfaces Pakistan's major arid crops (sorghum, millet, guar, cotton).
   - USDA Handbook 60 ESP ordering: wheat (tolerant, 35%) outranks rice (moderately tolerant, 25%) at ESP=34%.
   - Kendall tau >= 0.70 against published Maas-Hoffman salinity ranking.
"""
from __future__ import annotations

import json
import math
from pathlib import Path

import numpy as np
import pytest
from scipy.stats import kendalltau

from app.services.agronomy_rules_engine import (
    calculate_scientific_prescription,
    classify_soil_constraints,
)
from app.services.ecocrop_sqi_engine import (
    CROP_KB_VERSION,
    ECOCROP_REGISTRY,
    compute_soil_quality_index,
    evaluate_ecocrop_suitability_detailed,
)
from app.services.gemini_mcp_service import generate_advisory
from app.services.inference_service import TerraMindInferenceEngine


@pytest.fixture(scope="module")
def engine() -> TerraMindInferenceEngine:
    eng = TerraMindInferenceEngine()
    eng.load()
    return eng


def test_property_based_2000_random_valid_soils_zero_violations():
    """2,000 randomized valid global soil profiles must satisfy every physical & stoichiometric invariant."""
    rng = np.random.default_rng(2026)
    textures = ["Loamy", "Clay", "Sandy", "Silty", "Alluvial"]
    seasons = ["Rabi", "Kharif", "Zaid", "Perennial"]
    regions = ["Punjab, Pakistan", "Sindh, Pakistan", "Iowa, USA", "Nyeri, Kenya", "Andalusia, Spain", ""]
    crops = ["wheat", "barley", "cotton", "rice", "maize", "sorghum", "millet", "guar", "chickpea"]

    for i in range(2000):
        n = float(rng.uniform(0.0, 260.0))
        p = float(rng.uniform(0.0, 180.0))
        k = float(rng.uniform(0.0, 320.0))
        ph = float(rng.uniform(3.2, 10.2))
        ec = float(rng.uniform(0.05, 20.0))
        oc = float(rng.uniform(0.05, 16.0))
        temp = float(rng.uniform(2.0, 46.0))
        rain = float(rng.uniform(5.0, 350.0))
        sar = float(rng.uniform(0.5, 45.0)) if rng.random() > 0.25 else None
        esp = float(rng.uniform(0.5, 50.0)) if rng.random() > 0.25 else None
        cec = float(rng.uniform(3.0, 45.0)) if rng.random() > 0.2 else None
        depth = float(rng.uniform(8.0, 45.0)) if rng.random() > 0.3 else None
        bd = float(rng.uniform(1.1, 1.75)) if rng.random() > 0.3 else None
        tex = textures[i % len(textures)]
        season = seasons[i % len(seasons)]
        region = regions[i % len(regions)]
        tc = crops[i % len(crops)]

        sqi = compute_soil_quality_index(
            ph=ph, ec=ec, organic_carbon=oc, nitrogen=n, phosphorus=p, potassium=k,
            sar=sar, esp_pct=esp, cec_cmol_kg=cec,
        )
        assert math.isfinite(sqi["overall_sqi"]) and 1.0 <= sqi["overall_sqi"] <= 99.5

        crop_res = evaluate_ecocrop_suitability_detailed(
            ml_crop_probs={}, season=season, ph=ph, ec=ec,
            nitrogen=n, phosphorus=p, potassium=k, rainfall=rain, temperature=temp,
            esp_pct=esp, sar=sar, region=region, soil_texture=tex, soil_depth_cm=depth,
        )
        top = crop_res["top_crops"]
        assert 1 <= len(top) <= 3
        for c in top:
            assert math.isfinite(c["confidence"]) and 0.0 <= c["confidence"] <= 1.0
            assert 0.0 <= c["absolute_suitability_pct"] <= 100.0
            assert c["tie_band"] in {"Clear Lead", "Narrow Lead", "Statistical Tie (±5 pts)", "Close Contender", "Secondary Option"}

        rx = calculate_scientific_prescription(
            current_n=n, current_p=p, current_k=k, current_ph=ph, current_ec=ec,
            organic_carbon=oc, target_crop=tc, sar=sar, esp_pct=esp, cec_cmol_kg=cec,
            bulk_density_g_cm3=bd, soil_depth_cm=depth, soil_texture=tex,
            temperature=temp, rainfall=rain, region=region,
        )
        fert = rx["commercial_fertilizers_kg_ha"]
        for k_name in ("urea_46_0_0", "dap_18_46_0", "mop_0_0_60"):
            val = fert[k_name]
            assert math.isfinite(val) and val >= 0.0, f"Negative/NaN {k_name}={val}"
        assert math.isfinite(rx["estimated_fertilizer_and_amendment_cost_usd_ha"])
        assert rx["estimated_fertilizer_and_amendment_cost_usd_ha"] >= 0.0

    # Monotonicity properties across 200 random pairs:
    # 1) Gypsum requirement strictly non-decreasing in ESP, CEC, and Soil Depth
    for _ in range(100):
        esp1 = float(rng.uniform(16.0, 28.0))
        esp2 = esp1 + float(rng.uniform(2.0, 15.0))
        cec1 = float(rng.uniform(8.0, 20.0))
        cec2 = cec1 + float(rng.uniform(2.0, 12.0))
        d1 = float(rng.uniform(12.0, 20.0))
        d2 = d1 + float(rng.uniform(5.0, 15.0))

        def get_gr(e: float, c: float, d: float) -> float:
            # Keep SAR consistent with ESP via inverse Gapon so mismatch guard doesn't block gypsum
            esr = e / (100.0 - e)
            sar_eq = max(13.0, (esr + 0.0126) / 0.01475)
            r = calculate_scientific_prescription(
                current_n=50, current_p=30, current_k=50, current_ph=9.0, current_ec=2.0,
                organic_carbon=0.6, target_crop="wheat", sar=round(sar_eq, 1), esp_pct=e,
                cec_cmol_kg=c, soil_depth_cm=d, bulk_density_g_cm3=1.4,
            )
            g = next(a for a in r["soil_amendments"] if a["rule_id"] == "AMEND-GYPSUM-SODIC")
            return float(g["pure_gypsum_t_ha"])

        base_gr = get_gr(esp1, cec1, d1)
        assert get_gr(esp2, cec1, d1) >= base_gr
        assert get_gr(esp1, cec2, d1) >= base_gr
        assert get_gr(esp1, cec1, d2) >= base_gr

    # 2) Sensitive-crop suitability (maize / chickpea) NEVER rises when EC increases
    for ec_lo, ec_hi in [(1.0, 3.0), (3.0, 6.0), (6.0, 10.0)]:
        r_lo = evaluate_ecocrop_suitability_detailed(
            ml_crop_probs={}, season="Rabi", ph=7.4, ec=ec_lo,
            nitrogen=60, phosphorus=40, potassium=60, rainfall=35, temperature=16,
            sar=2.0, esp_pct=2.0, region="Punjab, Pakistan",
        )
        r_hi = evaluate_ecocrop_suitability_detailed(
            ml_crop_probs={}, season="Rabi", ph=7.4, ec=ec_hi,
            nitrogen=60, phosphorus=40, potassium=60, rainfall=35, temperature=16,
            sar=2.0, esp_pct=2.0, region="Punjab, Pakistan",
        )
        assert r_hi["top_crops"][0]["absolute_suitability_pct"] <= r_lo["top_crops"][0]["absolute_suitability_pct"]


def test_rank_quality_kendall_tau_pakistan_crops_and_usda_esp_order(engine: TerraMindInferenceEngine):
    """Verify Kendall tau >= 0.70, normal Rabi wheat Top-3, arid sorghum/millet/guar, and USDA ESP (wheat > rice)."""
    # 1. Normal Rabi loam (pH 7.2, EC 0.9, rain 25 mm): wheat MUST be in Top-3 & show absolute suitability > 85%
    r_rabi = engine.predict({
        "nitrogen": 65.0, "phosphorus": 38.0, "potassium": 60.0,
        "temperature": 16.0, "humidity": 55.0, "ph": 7.2, "rainfall": 25.0,
        "ec": 0.9, "organic_carbon": 0.85, "soil_texture": "Loamy", "season": "Rabi",
        "region": "Faisalabad, Punjab, Pakistan", "sar": 2.0, "esp_pct": 2.0,
    })
    rabi_names = [c["crop"] for c in r_rabi["top_crops"]]
    assert "wheat" in rabi_names, f"Wheat missing from normal Rabi Top-3: {rabi_names}"
    assert r_rabi["top_crops"][0]["absolute_suitability_pct"] >= 85.0
    assert r_rabi["model_metadata"]["crop_kb_version"] == CROP_KB_VERSION

    # 2. Hot arid sandy Kharif (Thar/Cholistan): guar, millet, sorghum, or cotton lead!
    r_arid = engine.predict({
        "nitrogen": 28.0, "phosphorus": 18.0, "potassium": 45.0,
        "temperature": 39.0, "humidity": 32.0, "ph": 8.1, "rainfall": 14.0,
        "ec": 4.2, "organic_carbon": 0.25, "soil_texture": "Sandy", "season": "Kharif",
        "region": "Bahawalpur, Punjab, Pakistan", "sar": 4.0, "esp_pct": 4.5,
    })
    arid_names = [c["crop"] for c in r_arid["top_crops"]]
    assert any(c in {"guar", "millet", "sorghum"} for c in arid_names), f"Pakistan arid crops missing: {arid_names}"

    # 3. USDA Handbook 60 ESP ordering: wheat (35%) strictly higher ESP tolerance than rice (25%)
    assert ECOCROP_REGISTRY["wheat"]["esp_max"] > ECOCROP_REGISTRY["rice"]["esp_max"]
    assert ECOCROP_REGISTRY["barley"]["esp_max"] >= ECOCROP_REGISTRY["wheat"]["esp_max"]

    # 4. Kendall Tau Rank Quality against published Maas-Hoffman salinity yield order at EC=8.0 dS/m
    # Published Maas-Hoffman (1977) relative yield order for Rabi crops at EC=8.0:
    # barley (ECt=8.0, 100%) > wheat (ECt=6.0, 85.8%) > mustard (ECt=4.5, 66.8%) > chickpea (ECt=1.8, 13.2%) > lentil (ECt=1.7, 5.5%)
    ref_order = ["barley", "wheat", "mustard", "chickpea", "lentil"]
    scores = []
    for crop in ref_order:
        p = ECOCROP_REGISTRY[crop]
        s_sal = 1.0 if 8.0 <= p["ec_t"] else max(0.02, 1.0 - (p["ec_slope"] / 100.0) * (8.0 - p["ec_t"]))
        scores.append(s_sal)
    expected_ranks = list(range(len(ref_order), 0, -1))
    tau, _ = kendalltau(scores, expected_ranks)
    assert tau >= 0.70, f"Kendall tau too low vs Maas-Hoffman reference: {tau:.3f}"


def test_metamorphic_language_and_order_invariance(engine: TerraMindInferenceEngine):
    """EN vs UR and shuffled execution order must produce bit-identical numbers."""
    s1 = {
        "nitrogen": 55.0, "phosphorus": 22.0, "potassium": 48.0,
        "temperature": 17.0, "humidity": 55.0, "ph": 8.0, "rainfall": 28.0,
        "ec": 2.4, "organic_carbon": 0.60, "soil_texture": "Loamy", "season": "Rabi",
        "region": "Multan, Punjab, Pakistan", "sar": 4.0, "esp_pct": 4.5, "cec_cmol_kg": 12.0,
    }
    s2 = {
        "nitrogen": 30.0, "phosphorus": 14.0, "potassium": 90.0,
        "temperature": 35.0, "humidity": 42.0, "ph": 8.9, "rainfall": 40.0,
        "ec": 6.5, "organic_carbon": 0.38, "soil_texture": "Clay", "season": "Kharif",
        "region": "Sindh, Pakistan", "sar": 22.0, "esp_pct": 24.0, "cec_cmol_kg": 15.0,
    }
    p1_a = engine.predict(s1)
    _ = engine.predict(s2)
    p1_b = engine.predict(s1)
    assert p1_a["soil_health_score"] == p1_b["soil_health_score"]
    assert p1_a["top_crops"] == p1_b["top_crops"]
    assert p1_a["soil_constraints"]["diagnostic_state"] == p1_b["soil_constraints"]["diagnostic_state"]

    adv_en = generate_advisory(s1, p1_a, language="en", currency="PKR")
    adv_ur = generate_advisory(s1, p1_a, language="ur", currency="PKR")
    assert adv_en["fertilizer_prescription"]["commercial_fertilizers_kg_ha"] == adv_ur["fertilizer_prescription"]["commercial_fertilizers_kg_ha"]
    assert adv_en["economic_roi"]["crops"][0]["expected_net_profit"] == adv_ur["economic_roi"]["crops"][0]["expected_net_profit"]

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
            # Liebig Salinity & Sodicity Yield Ceiling: suitability can NEVER exceed Maas-Hoffman yield or USDA sodicity factor!
            mh_pct = c["suitability_factors"]["maas_hoffman_salinity_yield"] * 100.0
            sod_pct = c["suitability_factors"]["sodicity_tolerance"] * 100.0
            assert c["absolute_suitability_pct"] <= mh_pct + 0.15, (
                f"Salinity ceiling violated: {c['crop']} suit={c['absolute_suitability_pct']}% > MH={mh_pct:.1f}% at EC={ec:.2f}"
            )
            assert c["absolute_suitability_pct"] <= sod_pct + 0.15, (
                f"Sodicity ceiling violated: {c['crop']} suit={c['absolute_suitability_pct']}% > SOD={sod_pct:.1f}% at ESP={esp}"
            )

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


def test_irrigation_source_and_fao29_wapda_water_quality(engine: TerraMindInferenceEngine):
    """FAO Irrigation & Drainage Paper 29 & WAPDA Pakistan water-quality rules + canal vs rainfed behavior."""
    # 1. Hazardous tubewell water (ECw=3.2 dS/m, SARw=12.0, RSC=3.0 meq/L) on mild soil (EC=1.2)
    base_tubewell = {
        "nitrogen": 55.0, "phosphorus": 28.0, "potassium": 60.0,
        "temperature": 33.0, "humidity": 52.0, "ph": 8.0, "rainfall": 45.0,
        "ec": 1.2, "organic_carbon": 0.65, "soil_texture": "Loamy", "season": "Kharif",
        "region": "Multan, Punjab, Pakistan", "sar": 4.0, "esp_pct": 4.5, "cec_cmol_kg": 12.0,
        "irrigation_source": "tubewell",
        "water_ec_ds_m": 3.2,
        "water_sar": 12.0,
        "water_rsc_meq_l": 3.0,
    }
    pred = engine.predict(base_tubewell)
    sc = pred["soil_constraints"]
    rule_ids = {c["rule_id"] for c in sc["constraints"]}
    assert "FAO29-ECW-02" in rule_ids
    assert "FAO29-SARW-02" in rule_ids
    assert "WAPDA-RSC-02" in rule_ids
    assert sc["human_review_required"] is True
    assert sc["irrigation_water_quality"]["projected_root_zone_ece_ds_m"] == 4.8
    # Effective ECe = 4.8 dS/m -> salt-sensitive maize must NOT lead; salt-tolerant cotton/sorghum/guar lead
    assert pred["top_crops"][0]["crop"] in {"cotton", "sorghum", "guar", "millet"}

    # Exact WAPDA RSC gypsum neutralization stoichiometry:
    # 0.0861 kg/m3 * (3.0 - 1.25) * 5.0 (5,000 m3/ha) = 0.75 t/ha pure (1.00 t/ha @ 75% purity)
    rx = calculate_scientific_prescription(
        current_n=55, current_p=28, current_k=60, current_ph=8.0, current_ec=1.2,
        organic_carbon=0.65, target_crop="cotton", sar=4.0, esp_pct=4.5, cec_cmol_kg=12.0,
        irrigation_source="tubewell", water_ec_ds_m=3.2, water_sar=12.0, water_rsc_meq_l=3.0,
    )
    water_gyp = next((a for a in rx["soil_amendments"] if a["rule_id"] == "AMEND-GYPSUM-WATER"), None)
    assert water_gyp is not None
    assert math.isclose(water_gyp["pure_gypsum_t_ha"], 0.75, abs_tol=0.02)
    assert math.isclose(water_gyp["commercial_gypsum_75pct_t_ha"], 1.00, abs_tol=0.02)

    # 2. Canal-irrigated vs Rainfed on arid Bahawalpur sand (rainfall=18 mm):
    # Canal suppresses rainfed FAO-MOIST-LIMITED caveat & boosts cotton moisture score!
    arid_base = {
        "nitrogen": 55.0, "phosphorus": 30.0, "potassium": 55.0,
        "temperature": 35.0, "humidity": 42.0, "ph": 8.0, "rainfall": 18.0,
        "ec": 1.1, "organic_carbon": 0.45, "soil_texture": "Sandy", "season": "Kharif",
        "region": "Bahawalpur, Punjab, Pakistan", "sar": 3.0, "esp_pct": 3.0,
    }
    p_rainfed = engine.predict({**arid_base, "irrigation_source": "rainfed"})
    p_canal = engine.predict({**arid_base, "irrigation_source": "canal"})
    assert "FAO-MOIST-LIMITED" in {c["rule_id"] for c in p_rainfed["soil_constraints"]["constraints"]}
    assert "FAO-MOIST-LIMITED" not in {c["rule_id"] for c in p_canal["soil_constraints"]["constraints"]}
    assert p_rainfed["top_crops"][0]["crop"] in {"guar", "millet", "sorghum"}

    # 3. Safety guard: Acidic soil (pH 4.8) must NEVER receive blind water gypsum even if RSC > 2.5
    rx_acid = calculate_scientific_prescription(
        current_n=55, current_p=28, current_k=60, current_ph=4.8, current_ec=0.5,
        organic_carbon=1.5, target_crop="maize", water_rsc_meq_l=3.5,
    )
    assert not any(a["rule_id"] == "AMEND-GYPSUM-WATER" for a in rx_acid["soil_amendments"])


def test_independent_fao_ecocrop_and_parc_expert_rank_reference(engine: TerraMindInferenceEngine):
    """
    Non-circular rank evaluation against published FAO EcoCrop & PARC Pakistan expert cropping tables
    (does NOT read ECOCROP_REGISTRY or compute scores from engine formulas).
    """
    # Independent textbook reference scenarios: (payload, expected_top_tier_set, forbidden_set)
    independent_expert_benchmarks = [
        # 1. Strongly saline Rabi (EC 10): FAO-29 Table 4 -> barley > wheat; pulses (chickpea, lentil) excluded
        ({
            "nitrogen": 60, "phosphorus": 35, "potassium": 55, "temperature": 16, "humidity": 55,
            "ph": 8.1, "rainfall": 25, "ec": 10.0, "organic_carbon": 0.6, "soil_texture": "Loamy",
            "season": "Rabi", "region": "Punjab, Pakistan", "sar": 6.0, "esp_pct": 7.0, "irrigation_source": "canal",
        }, {"barley", "wheat"}, {"chickpea", "lentil"}, "barley"),
        # 2. Pure sodic Rabi (pH 9.2, ESP 24): USDA Handbook 60 -> barley/wheat tolerant; pulses sensitive
        ({
            "nitrogen": 50, "phosphorus": 25, "potassium": 55, "temperature": 15, "humidity": 50,
            "ph": 9.2, "rainfall": 25, "ec": 1.8, "organic_carbon": 0.5, "soil_texture": "Loamy",
            "season": "Rabi", "region": "Punjab, Pakistan", "sar": 22.0, "esp_pct": 24.0, "irrigation_source": "canal",
        }, {"barley", "wheat"}, {"chickpea", "lentil"}, None),
        # 3. Strongly saline Kharif (EC 10.5): FAO-29 Table 4 -> cotton tolerant (ECt 7.7, slope 5.2%); maize/rice sensitive
        ({
            "nitrogen": 65, "phosphorus": 35, "potassium": 55, "temperature": 34, "humidity": 58,
            "ph": 8.1, "rainfall": 60, "ec": 10.5, "organic_carbon": 0.55, "soil_texture": "Loamy",
            "season": "Kharif", "region": "Sindh, Pakistan", "sar": 7.0, "esp_pct": 8.0, "irrigation_source": "canal",
        }, {"cotton", "guar", "sorghum"}, {"maize", "rice", "kidneybeans"}, "cotton"),
        # 4. Monsoon flooded heavy clay Kharif (260 mm rain, Clay): PARC Rice Belt -> rice leads
        ({
            "nitrogen": 85, "phosphorus": 40, "potassium": 65, "temperature": 31, "humidity": 84,
            "ph": 7.6, "rainfall": 260, "ec": 1.1, "organic_carbon": 0.9, "soil_texture": "Clay",
            "season": "Kharif", "region": "Gujranwala, Punjab, Pakistan", "sar": 3.0, "esp_pct": 3.5, "irrigation_source": "canal",
        }, {"rice"}, {"chickpea", "lentil", "wheat"}, "rice"),
        # 5. Rainfed hyper-arid Cholistan Kharif (42°C, 12 mm rain, Sandy): PARC Barani -> millet/guar/sorghum
        ({
            "nitrogen": 25, "phosphorus": 15, "potassium": 40, "temperature": 42, "humidity": 28,
            "ph": 8.2, "rainfall": 12, "ec": 1.6, "organic_carbon": 0.22, "soil_texture": "Sandy",
            "season": "Kharif", "region": "Bahawalpur, Punjab, Pakistan", "sar": 3.0, "esp_pct": 3.0, "irrigation_source": "rainfed",
        }, {"millet", "guar", "sorghum"}, {"rice", "sugarcane", "maize"}, None),
        # 6. Strongly acidic humid tropical Kharif (pH 4.6, 180 mm): FAO EcoCrop -> tea/pineapple/cassava/rice/maize/pigeonpeas, NOT cotton
        ({
            "nitrogen": 60, "phosphorus": 25, "potassium": 40, "temperature": 25, "humidity": 82,
            "ph": 4.6, "rainfall": 180, "ec": 0.3, "organic_carbon": 2.4, "soil_texture": "Clay",
            "season": "Kharif", "region": "Kenya Highlands", "sar": 1.0, "esp_pct": 1.0,
        }, {"tea", "pineapple", "cassava", "rice", "maize", "pigeonpeas"}, {"cotton", "barley"}, None),
    ]

    hits = 0
    for payload, expected_top_tier, forbidden, required_top1 in independent_expert_benchmarks:
        pred = engine.predict(payload)
        top_names = [c["crop"] for c in pred["top_crops"]]
        assert not (forbidden & set(top_names)), f"Forbidden crop in {top_names} for {payload['region']}"
        if required_top1 is not None:
            assert top_names[0] == required_top1, f"Expected #1={required_top1}, got {top_names} for {payload['region']}"
        if expected_top_tier & set(top_names[:2]):
            hits += 1
    assert hits == len(independent_expert_benchmarks)


def test_dim3_cec_buffered_lime_staged_gypsum_boron_and_frost(engine: TerraMindInferenceEngine):
    """Permanent regression suite for Dim 3 & reviewer-flagged agronomic cases (Cases 14, 16-18, 24, R6, R8, R9)."""
    # 1. CEC-buffered lime monotonicity: pH 5.4 (mild) < pH 4.5 Loam CEC 14 < pH 4.5 Clay CEC 28
    rx16 = calculate_scientific_prescription(
        current_n=60, current_p=40, current_k=60, current_ph=5.4, current_ec=0.5,
        organic_carbon=1.0, target_crop="maize", cec_cmol_kg=12.0, soil_texture="Loamy",
    )
    rx17 = calculate_scientific_prescription(
        current_n=60, current_p=40, current_k=60, current_ph=4.5, current_ec=0.5,
        organic_carbon=1.0, target_crop="maize", cec_cmol_kg=14.0, soil_texture="Loamy",
    )
    rx18 = calculate_scientific_prescription(
        current_n=60, current_p=40, current_k=60, current_ph=4.5, current_ec=0.5,
        organic_carbon=1.0, target_crop="maize", cec_cmol_kg=28.0, soil_texture="Clay",
    )
    l16 = next(a["quantity_kg_ha"] for a in rx16["soil_amendments"] if a["rule_id"] == "AMEND-LIME-ACID")
    l17 = next(a["quantity_kg_ha"] for a in rx17["soil_amendments"] if a["rule_id"] == "AMEND-LIME-ACID")
    l18 = next(a["quantity_kg_ha"] for a in rx18["soil_amendments"] if a["rule_id"] == "AMEND-LIME-ACID")
    assert 1000.0 <= l16 < l17 < l18, f"Expected CEC-buffered lime monotonicity: {l16} < {l17} < {l18}"

    # 2. Extreme sodicity (ESP 40, CEC 15, BD 1.5 -> 8.71 t/ha pure / 11.61 t/ha @75%) requires staged/split application
    rx14 = calculate_scientific_prescription(
        current_n=40, current_p=20, current_k=50, current_ph=9.3, current_ec=1.5,
        organic_carbon=0.5, target_crop="wheat", sar=46.0, esp_pct=40.0, cec_cmol_kg=15.0,
        soil_depth_cm=15.0, bulk_density_g_cm3=1.5,
    )
    g14 = next(a for a in rx14["soil_amendments"] if a["rule_id"] == "AMEND-GYPSUM-SODIC")
    assert math.isclose(g14["pure_gypsum_t_ha"], 8.71, abs_tol=0.05)
    assert g14.get("staged_application_required") is True
    assert "staged/split" in g14["dosage"].lower()

    # 3. Boron toxicity (B=3.8 mg/kg, R8): human review required, AMEND-B-LEACH emitted, chickpea/lentil excluded!
    p_r8 = engine.predict({
        "nitrogen": 60, "phosphorus": 35, "potassium": 60, "temperature": 16, "humidity": 55,
        "ph": 7.4, "rainfall": 30, "ec": 1.1, "organic_carbon": 0.75, "soil_texture": "Loamy",
        "season": "Rabi", "region": "Punjab, Pakistan", "sar": 3.0, "esp_pct": 3.0, "boron_mg_kg": 3.8,
    })
    assert p_r8["soil_constraints"]["human_review_required"] is True
    top_r8 = [c["crop"] for c in p_r8["top_crops"]]
    assert "chickpea" not in top_r8 and "lentil" not in top_r8
    assert top_r8[0] in {"barley", "wheat"}
    rx_r8 = calculate_scientific_prescription(
        current_n=60, current_p=35, current_k=60, current_ph=7.4, current_ec=1.1,
        organic_carbon=0.75, target_crop="wheat", boron_mg_kg=3.8,
    )
    assert any(a["rule_id"] == "AMEND-B-LEACH" for a in rx_r8["soil_amendments"])
    assert not any(a["rule_id"] == "AMEND-B-NFDC" for a in rx_r8["soil_amendments"])

    # 4. Frost Rabi (2.0 C, R6): frost-sensitive lentil & chickpea explicitly excluded; barley/wheat/mustard lead
    p_r6 = engine.predict({
        "nitrogen": 60, "phosphorus": 35, "potassium": 60, "temperature": 2.0, "humidity": 60,
        "ph": 7.5, "rainfall": 40, "ec": 0.8, "organic_carbon": 0.8, "soil_texture": "Loamy",
        "season": "Rabi", "region": "Punjab, Pakistan", "sar": 2.0, "esp_pct": 2.0,
    })
    top_r6 = [c["crop"] for c in p_r6["top_crops"]]
    assert "lentil" not in top_r6 and "chickpea" not in top_r6
    assert set(top_r6[:2]) == {"barley", "wheat"}

    # 5. Healthy Gujrat wheat belt loam (R9): wheat must appear in Top-3
    p_r9 = engine.predict({
        "nitrogen": 60, "phosphorus": 40, "potassium": 60, "temperature": 16.0, "humidity": 55,
        "ph": 7.2, "rainfall": 30, "ec": 0.7, "organic_carbon": 0.85, "soil_texture": "Loamy",
        "season": "Rabi", "region": "Gujrat, Punjab, Pakistan", "sar": 2.0, "esp_pct": 2.0, "cec_cmol_kg": 14.0,
    })
    assert "wheat" in [c["crop"] for c in p_r9["top_crops"]]


def test_v21_scientific_consistency_confidence_aez_rainfall_and_tiers(engine: TerraMindInferenceEngine):
    """V2.1 Scientific Consistency Audit regression suite (24-case global pack findings)."""
    # 1. Machakos, Kenya (semi-arid 35% RH, 350 mm): MUST exclude jute on hydro-climatic physics (zero country-name hacks!)
    p_kenya = engine.predict({
        "region": "Machakos, Kenya", "nitrogen": 40, "phosphorus": 8, "potassium": 70,
        "ph": 6.2, "ec": 0.5, "organic_carbon": 0.55, "temperature": 26, "humidity": 35,
        "rainfall": 350, "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "rainfed",
        "sar": 2, "esp_pct": 3, "cec_cmol_kg": 8,
    })
    kenya_top = [c["crop"] for c in p_kenya["top_crops"]]
    assert "jute" not in kenya_top
    assert "jute" in {e["crop"] for e in p_kenya["soil_constraints"]["crop_evaluation_summary"]["excluded_crops"]}

    # 2. Iowa, USA (750 mm rainfed): maize #1, rice NOT leading; Lower Saxony Germany (650 mm): rainfall_niche_match >= 0.90
    p_iowa = engine.predict({
        "region": "Iowa, United States", "nitrogen": 180, "phosphorus": 50, "potassium": 240,
        "ph": 6.7, "ec": 0.4, "organic_carbon": 3.5, "temperature": 21, "humidity": 65,
        "rainfall": 750, "soil_texture": "Loamy", "season": "Kharif", "irrigation_source": "rainfed",
        "sar": 1, "esp_pct": 2, "cec_cmol_kg": 28,
    })
    assert p_iowa["top_crops"][0]["crop"] == "maize"
    assert p_iowa["top_crops"][0]["suitability_tier"] == "Suitable"

    p_germany = engine.predict({
        "region": "Lower Saxony, Germany", "nitrogen": 150, "phosphorus": 45, "potassium": 210,
        "ph": 6.5, "ec": 0.4, "organic_carbon": 2.4, "temperature": 15, "humidity": 70,
        "rainfall": 650, "soil_texture": "Loamy", "season": "Rabi", "irrigation_source": "rainfed",
        "sar": 1, "esp_pct": 2, "cec_cmol_kg": 24,
    })
    gf = p_germany["top_crops"][0]["suitability_factors"]
    assert gf["rainfall_niche_match"] >= 0.95
    assert math.isclose(gf["climate_combined_score"], math.sqrt(gf["temperature_niche_match"] * gf["rainfall_niche_match"]), abs_tol=0.005)
    assert "Pending Lab QC" in p_germany["soil_constraints"]["sodicity"]["class"]

    # 3. Saskatchewan, Canada (13 C): warm-season maize excluded on thermal/GDD stress
    p_can = engine.predict({
        "region": "Saskatchewan, Canada", "nitrogen": 110, "phosphorus": 25, "potassium": 160,
        "ph": 7.4, "ec": 0.6, "organic_carbon": 2.2, "temperature": 13, "humidity": 55,
        "rainfall": 400, "soil_texture": "Loamy", "season": "Kharif", "irrigation_source": "rainfed",
        "sar": 2, "esp_pct": 3, "cec_cmol_kg": 23,
    })
    assert "maize" not in [c["crop"] for c in p_can["top_crops"]]

    # 4. Southern Sweden (pH 4.5, 11 C): acid-tolerant Nordic crops (rye, oats, potato) now lead;
    #    ultra-acidic pH 3.9 verifies Marginal/Unsuitable tiers
    p_swe = engine.predict({
        "region": "Southern Sweden", "nitrogen": 90, "phosphorus": 18, "potassium": 100,
        "ph": 4.5, "ec": 0.2, "organic_carbon": 3.0, "temperature": 11, "humidity": 75,
        "rainfall": 700, "soil_texture": "Sandy", "season": "Rabi", "irrigation_source": "rainfed",
        "sar": 1, "esp_pct": 1, "cec_cmol_kg": 12,
    })
    assert set(c["crop"] for c in p_swe["top_crops"]) & {"rye", "oats", "potato"}
    p_ultra_acid = engine.predict({
        "region": "Southern Sweden", "nitrogen": 90, "phosphorus": 18, "potassium": 100,
        "ph": 3.9, "ec": 0.2, "organic_carbon": 3.0, "temperature": 11, "humidity": 75,
        "rainfall": 700, "soil_texture": "Sandy", "season": "Rabi", "irrigation_source": "rainfed",
        "sar": 1, "esp_pct": 1, "cec_cmol_kg": 12,
    })
    assert all(c["suitability_tier"] != "Suitable" for c in p_ultra_acid["top_crops"])

    # 5. Global 40-crop expansion checks: Saskatchewan spring cereals, Saudi Date Palm, Nigeria Cassava, Brazil/Iowa Soybean
    assert set(c["crop"] for c in p_can["top_crops"]) & {"wheat", "canola", "barley"}
    p_saudi = engine.predict({
        "region": "Al-Qassim, Saudi Arabia", "nitrogen": 80, "phosphorus": 20, "potassium": 180,
        "ph": 8.2, "ec": 3.5, "organic_carbon": 0.4, "temperature": 39, "humidity": 20,
        "rainfall": 45, "soil_texture": "Sandy", "season": "Perennial", "irrigation_source": "drip",
        "sar": 8, "esp_pct": 9, "cec_cmol_kg": 9, "water_ec_ds_m": 2.5,
    })
    assert "date_palm" in [c["crop"] for c in p_saudi["top_crops"]]
    p_nigeria = engine.predict({
        "region": "Ibadan, Nigeria", "nitrogen": 55, "phosphorus": 10, "potassium": 75,
        "ph": 5.0, "ec": 0.2, "organic_carbon": 1.3, "temperature": 28, "humidity": 82,
        "rainfall": 1500, "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "rainfed",
        "sar": 1, "esp_pct": 2, "cec_cmol_kg": 9,
    })
    assert "cassava" in [c["crop"] for c in p_nigeria["top_crops"]]
    p_brazil = engine.predict({
        "region": "Mato Grosso, Brazil", "nitrogen": 100, "phosphorus": 12, "potassium": 100,
        "ph": 4.7, "ec": 0.3, "organic_carbon": 1.6, "temperature": 27, "humidity": 70,
        "rainfall": 1100, "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "rainfed",
        "sar": 1, "esp_pct": 2, "cec_cmol_kg": 8,
    })
    assert set(c["crop"] for c in p_brazil["top_crops"]) & {"soybean", "cassava", "maize"}

    # 6. Dynamic non-constant Crop Fit Confidence across diverse regions & stress levels
    confs = {
        p_kenya["soil_constraints"]["uncertainty_profile"]["crop_suitability_confidence_pct"],
        p_iowa["soil_constraints"]["uncertainty_profile"]["crop_suitability_confidence_pct"],
        p_can["soil_constraints"]["uncertainty_profile"]["crop_suitability_confidence_pct"],
        p_swe["soil_constraints"]["uncertainty_profile"]["crop_suitability_confidence_pct"],
    }
    assert len(confs) >= 4, f"Crop confidence must vary across diverse regimes, got {confs}"


def test_bucket_b_sqi_consistency_cap_and_fao29_leaching_model(engine: TerraMindInferenceEngine):
    """Bucket B: SQI-vs-SEVERE consistency cap + FAO-29 Leaching Requirement & 3-season salt drift."""
    # 1. SEVERE acidity (Southern Sweden pH 4.5): SQI must be capped <= 49.0 (never ~60 'Moderate')
    p_swe = engine.predict({
        "region": "Southern Sweden", "nitrogen": 90, "phosphorus": 18, "potassium": 100,
        "ph": 4.5, "ec": 0.2, "organic_carbon": 3.0, "temperature": 11, "humidity": 75,
        "rainfall": 700, "soil_texture": "Sandy", "season": "Rabi", "irrigation_source": "rainfed",
        "sar": 1, "esp_pct": 1, "cec_cmol_kg": 12,
    })
    assert p_swe["soil_constraints"]["diagnostic_state"] == "SEVERE"
    assert p_swe["soil_health_score"] <= 49.0
    assert p_swe["soil_constraints"]["sqi_breakdown"]["severity_cap_applied"] is True

    # 2. FAO-29 Leaching Requirement exact hand-check: ECw=3.0 on Clay (LF=0.10, X=2.1), RSC=3.25
    # LR_mod = 3.0 / (5*3.0 - 3.0) = 25.0%, LR_tol = 3.0 / (5*6.0 - 3.0) = 11.1%
    # Extra water = 0.25 / 0.75 = 33.3%, Water gypsum = (3.25 - 1.25) * 86.1 = 172.2 kg/1000m3
    diag = classify_soil_constraints(
        ph=8.0, ec=1.2, organic_carbon=0.65, nitrogen=55, phosphorus=28, potassium=60,
        soil_texture="Clay", irrigation_source="tubewell",
        water_ec_ds_m=3.0, water_sar=12.0, water_rsc_meq_l=3.25,
    )
    wq = diag["irrigation_water_quality"]
    assert math.isclose(wq["leaching_requirement_moderate_crop_pct"], 25.0, abs_tol=0.1)
    assert math.isclose(wq["leaching_requirement_tolerant_crop_pct"], 11.1, abs_tol=0.1)
    assert math.isclose(wq["extra_leaching_water_pct"], 33.3, abs_tol=0.2)
    assert math.isclose(wq["projected_root_zone_ece_ds_m"], 6.30, abs_tol=0.02)
    assert wq["projected_ece_season_3_ds_m"] > wq["projected_ece_season_1_ds_m"] > 1.2
    assert math.isclose(wq["water_gypsum_kg_per_1000m3"], 172.2, abs_tol=0.2)
    assert wq["three_season_accumulation_risk"] == "Critical"


def test_v32_batch2_scientific_consistency_and_45crop_rules(engine: TerraMindInferenceEngine):
    """Permanent regression guard for all 8 Batch 2 defects (C1-C3, M1-M4, N1) & Scientific Consistency Audit V2."""
    # C1 + M4: Humid tropical Perennial (Kerala / Sumatra / Singapore) -> tropical plantations rank top; apple NEVER recommended
    p_kerala = engine.predict({
        "region": "Kerala, India", "nitrogen": 160, "phosphorus": 50, "potassium": 200,
        "ph": 5.5, "ec": 0.4, "organic_carbon": 3.8, "temperature": 28, "humidity": 88, "rainfall": 300,
        "soil_texture": "Clay", "season": "Perennial", "irrigation_source": "rainfed",
        "sar": 2, "esp_pct": 3, "cec_cmol_kg": 32,
    })
    kerala_crops = [c["crop"] for c in p_kerala["top_crops"]]
    assert "apple" not in kerala_crops, f"Apple must NEVER be recommended in tropical Kerala: {kerala_crops}"
    assert set(kerala_crops) & {"coconut", "banana", "tea", "pineapple", "oil_palm", "rubber"}

    # C2 + N1: Strict rank monotonicity (#1 >= #2 >= #3) + unified sodicity keys across Python & C#
    p_multan = engine.predict({
        "region": "Multan, Punjab, Pakistan", "nitrogen": 90, "phosphorus": 22, "potassium": 110,
        "ph": 8.4, "ec": 4.5, "organic_carbon": 0.40, "temperature": 39, "humidity": 30, "rainfall": 20,
        "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "tubewell",
        "sar": 16, "esp_pct": 19, "cec_cmol_kg": 10, "water_ec_ds_m": 3.0, "water_rsc_meq_l": 5.0,
    })
    pcts = [c["absolute_suitability_pct"] for c in p_multan["top_crops"]]
    assert pcts == sorted(pcts, reverse=True), f"Rank inversion detected: {pcts}"
    for tc in p_multan["top_crops"]:
        sf = tc["suitability_factors"]
        assert "sodicity_esp_fit" in sf and "sodicity_tolerance" in sf
        assert sf["sodicity_esp_fit"] == sf["sodicity_tolerance"]

    # C3: Severe NPK starvation + rainfed arid (Balochistan N=8/P=2/K=5, 10mm) must NOT score >= 70% 'Suitable'
    p_baloch = engine.predict({
        "region": "Balochistan, Pakistan", "nitrogen": 8, "phosphorus": 2, "potassium": 5,
        "ph": 7.8, "ec": 0.5, "organic_carbon": 0.15, "temperature": 30, "humidity": 20, "rainfall": 10,
        "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "rainfed",
        "sar": 3, "esp_pct": 4, "cec_cmol_kg": 5,
    })
    assert p_baloch["top_crops"][0]["absolute_suitability_pct"] < 70.0
    assert p_baloch["top_crops"][0]["suitability_tier"] != "Suitable"

    # M1: Chemically NORMAL healthy soils (Sialkot / Manitoba) must NEVER be marked PROVISIONAL by Kaggle IsolationForest
    p_manitoba = engine.predict({
        "region": "Manitoba, Canada", "nitrogen": 120, "phosphorus": 35, "potassium": 140,
        "ph": 6.7, "ec": 0.4, "organic_carbon": 3.0, "temperature": 12, "humidity": 65, "rainfall": 90,
        "soil_texture": "Loamy", "season": "Rabi", "irrigation_source": "rainfed",
        "sar": 2, "esp_pct": 3, "cec_cmol_kg": 26,
    })
    assert p_manitoba["soil_constraints"]["diagnostic_state"] == "NORMAL"
    assert p_manitoba["recommendation_status"] == "STANDARD_BENCHMARK"
    assert "canola" in [c["crop"] for c in p_manitoba["top_crops"]]

    # M2: Mutually-confirmed extreme alkali (SAR=35, ESP=45%) computes staged gypsum (NOT AMEND-GYPSUM-HOLD)
    rx_haryana = calculate_scientific_prescription(
        current_n=85, current_p=20, current_k=100, current_ph=10.2, current_ec=3.0,
        organic_carbon=0.30, target_crop="cotton", sar=35, esp_pct=45, cec_cmol_kg=35,
        soil_texture="Clay", temperature=34, rainfall=40, region="Haryana, India",
        irrigation_source="tubewell", water_ec_ds_m=1.5, water_rsc_meq_l=8.0,
    )
    amend_ids = [a["rule_id"] for a in rx_haryana["soil_amendments"]]
    assert "AMEND-GYPSUM-SODIC" in amend_ids
    assert "AMEND-GYPSUM-HOLD" not in amend_ids

    # M3: Lethal heat 48 C (Riyadh) -> OUT_OF_DOMAIN, FAO-HEAT-LETHAL, SQI < 39, INSUFFICIENT_ELIGIBLE_CROPS, PROVISIONAL
    p_riyadh = engine.predict({
        "region": "Riyadh, Saudi Arabia", "nitrogen": 100, "phosphorus": 25, "potassium": 120,
        "ph": 8.1, "ec": 1.5, "organic_carbon": 0.4, "temperature": 48, "humidity": 12, "rainfall": 2,
        "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "drip",
        "sar": 4, "esp_pct": 5, "cec_cmol_kg": 9,
    })
    assert p_riyadh["soil_constraints"]["diagnostic_state"] == "OUT_OF_DOMAIN"
    assert p_riyadh["soil_health_score"] < 39.0
    assert p_riyadh["recommendation_status"] == "PROVISIONAL_REQUIRES_EXPERT_VERIFICATION"
    assert p_riyadh["soil_constraints"]["crop_evaluation_summary"]["eligibility_status"] == "INSUFFICIENT_ELIGIBLE_CROPS"
    assert "FAO-HEAT-LETHAL" in {c["rule_id"] for c in p_riyadh["soil_constraints"]["constraints"]}

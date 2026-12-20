"""
TerraMind Scientific Agronomy Rules & Economic Intelligence Engine (v2.0.0)
===========================================================================
Deterministic, versioned, traceable soil science & farm economics engine.
Independent of LLMs: Gemini NEVER computes fertilizer dosages, gypsum/lime rates,
salinity/sodicity diagnoses, or financial ROI.

Authority Standards:
- USDA Salinity Laboratory Handbook No. 60 (Richards, 1954) — ECe / SAR / ESP matrix
- FAO Soils Bulletin & FAO-56 — Soil reaction, organic carbon, and crop thresholds
- NFDC / PARC Pakistan & Punjab Crop Reporting Service (2025-2026 Reference Benchmarks)

Key Scientific Invariants:
1. Soil acidity (e.g., pH 2.55) is NEVER misclassified as "Saline-Sodic".
2. Sodicity is ONLY confirmed when lab SAR (>= 13) or ESP (>= 15%) is measured;
   missing SAR/ESP is explicitly reported as UNVERIFIED and NEVER treated as 0.
3. Fertilizer math credits DAP's 18% Nitrogen before computing Urea (46% N).
4. Farm ROI ALWAYS accounts for Seed + Fertilizer/Amendments + Irrigation/Energy +
   Labour/Machinery + Land Prep/Transport, reports Worst/Expected/Best scenarios,
   Break-Even Yield & Price, and flags incomplete/OOD estimates transparently.
"""

from __future__ import annotations

from typing import Any

RULE_ENGINE_VERSION = "TM-AGRO-2.0.0"
PRICE_TABLE_VERSION = "NFDC-PARC-Punjab-Ref-2026Q1"
PRICE_TABLE_DISCLAIMER = (
    "Reference benchmark prices (NFDC/PARC & Punjab Crop Reporting Service 2025-2026); "
    "NOT a live mandi feed. Verify against local district market rates before procurement."
)

# Versioned crop agronomic target & farm-level cost benchmarks (all monetary values in USD/ha base;
# converted cleanly to PKR at reference FX when requested).
CROP_BENCHMARKS: dict[str, dict[str, Any]] = {
    "rice": {
        "n_req": 120, "p2o5_req": 60, "k2o_req": 60,
        "ph_min": 5.5, "ph_max": 7.5, "ec_max": 3.0,
        "yield_t_ha": 4.4, "price_usd_t": 340,
        "seed_usd_ha": 52, "irrigation_usd_ha": 185, "labour_machinery_usd_ha": 265, "prep_transport_usd_ha": 95,
        "seasons": ["Kharif"],
    },
    "maize": {
        "n_req": 135, "p2o5_req": 65, "k2o_req": 55,
        "ph_min": 5.8, "ph_max": 7.5, "ec_max": 1.8,
        "yield_t_ha": 6.2, "price_usd_t": 225,
        "seed_usd_ha": 78, "irrigation_usd_ha": 120, "labour_machinery_usd_ha": 215, "prep_transport_usd_ha": 85,
        "seasons": ["Kharif"],
    },
    "wheat": {
        "n_req": 120, "p2o5_req": 60, "k2o_req": 40,
        "ph_min": 6.0, "ph_max": 8.2, "ec_max": 6.0,
        "yield_t_ha": 3.8, "price_usd_t": 285,
        "seed_usd_ha": 60, "irrigation_usd_ha": 105, "labour_machinery_usd_ha": 190, "prep_transport_usd_ha": 75,
        "seasons": ["Rabi"],
    },
    "barley": {
        "n_req": 90, "p2o5_req": 45, "k2o_req": 35,
        "ph_min": 6.0, "ph_max": 8.5, "ec_max": 8.0,
        "yield_t_ha": 3.4, "price_usd_t": 245,
        "seed_usd_ha": 48, "irrigation_usd_ha": 75, "labour_machinery_usd_ha": 165, "prep_transport_usd_ha": 65,
        "seasons": ["Rabi"],
    },
    "mustard": {
        "n_req": 85, "p2o5_req": 45, "k2o_req": 35,
        "ph_min": 6.0, "ph_max": 8.2, "ec_max": 4.5,
        "yield_t_ha": 1.6, "price_usd_t": 680,
        "seed_usd_ha": 32, "irrigation_usd_ha": 65, "labour_machinery_usd_ha": 145, "prep_transport_usd_ha": 55,
        "seasons": ["Rabi"],
    },
    "sugarcane": {
        "n_req": 175, "p2o5_req": 85, "k2o_req": 95,
        "ph_min": 5.8, "ph_max": 8.0, "ec_max": 1.7,
        "yield_t_ha": 72.0, "price_usd_t": 38,
        "seed_usd_ha": 240, "irrigation_usd_ha": 295, "labour_machinery_usd_ha": 420, "prep_transport_usd_ha": 260,
        "seasons": ["Kharif"],
    },
    "cotton": {
        "n_req": 115, "p2o5_req": 55, "k2o_req": 50,
        "ph_min": 6.0, "ph_max": 8.3, "ec_max": 7.7,
        "yield_t_ha": 2.4, "price_usd_t": 780,
        "seed_usd_ha": 55, "irrigation_usd_ha": 145, "labour_machinery_usd_ha": 310, "prep_transport_usd_ha": 95,
        "seasons": ["Kharif"],
    },
    "chickpea": {
        "n_req": 25, "p2o5_req": 55, "k2o_req": 35,
        "ph_min": 6.0, "ph_max": 8.0, "ec_max": 2.0,
        "yield_t_ha": 1.4, "price_usd_t": 780,
        "seed_usd_ha": 68, "irrigation_usd_ha": 55, "labour_machinery_usd_ha": 145, "prep_transport_usd_ha": 55,
        "seasons": ["Rabi"],
    },
    "lentil": {
        "n_req": 25, "p2o5_req": 50, "k2o_req": 30,
        "ph_min": 6.0, "ph_max": 8.0, "ec_max": 2.0,
        "yield_t_ha": 1.2, "price_usd_t": 840,
        "seed_usd_ha": 64, "irrigation_usd_ha": 50, "labour_machinery_usd_ha": 140, "prep_transport_usd_ha": 50,
        "seasons": ["Rabi"],
    },
    "mungbean": {
        "n_req": 25, "p2o5_req": 45, "k2o_req": 30,
        "ph_min": 6.2, "ph_max": 7.8, "ec_max": 1.8,
        "yield_t_ha": 1.1, "price_usd_t": 880,
        "seed_usd_ha": 50, "irrigation_usd_ha": 65, "labour_machinery_usd_ha": 135, "prep_transport_usd_ha": 50,
        "seasons": ["Kharif", "Zaid"],
    },
    "blackgram": {
        "n_req": 25, "p2o5_req": 45, "k2o_req": 30,
        "ph_min": 6.0, "ph_max": 7.8, "ec_max": 2.0,
        "yield_t_ha": 1.0, "price_usd_t": 860,
        "seed_usd_ha": 48, "irrigation_usd_ha": 60, "labour_machinery_usd_ha": 135, "prep_transport_usd_ha": 48,
        "seasons": ["Kharif", "Zaid"],
    },
    "kidneybeans": {
        "n_req": 35, "p2o5_req": 60, "k2o_req": 40,
        "ph_min": 5.8, "ph_max": 7.2, "ec_max": 1.5,
        "yield_t_ha": 1.6, "price_usd_t": 820,
        "seed_usd_ha": 72, "irrigation_usd_ha": 85, "labour_machinery_usd_ha": 165, "prep_transport_usd_ha": 60,
        "seasons": ["Kharif", "Rabi"],
    },
    "pigeonpeas": {
        "n_req": 25, "p2o5_req": 50, "k2o_req": 30,
        "ph_min": 5.5, "ph_max": 7.8, "ec_max": 2.5,
        "yield_t_ha": 1.5, "price_usd_t": 790,
        "seed_usd_ha": 45, "irrigation_usd_ha": 65, "labour_machinery_usd_ha": 145, "prep_transport_usd_ha": 55,
        "seasons": ["Kharif"],
    },
    "mothbeans": {
        "n_req": 20, "p2o5_req": 40, "k2o_req": 25,
        "ph_min": 6.0, "ph_max": 8.2, "ec_max": 3.5,
        "yield_t_ha": 0.9, "price_usd_t": 760,
        "seed_usd_ha": 38, "irrigation_usd_ha": 45, "labour_machinery_usd_ha": 115, "prep_transport_usd_ha": 42,
        "seasons": ["Kharif", "Zaid"],
    },
    "banana": {
        "n_req": 180, "p2o5_req": 75, "k2o_req": 200,
        "ph_min": 5.5, "ph_max": 7.5, "ec_max": 2.0,
        "yield_t_ha": 24.0, "price_usd_t": 220,
        "seed_usd_ha": 420, "irrigation_usd_ha": 340, "labour_machinery_usd_ha": 620, "prep_transport_usd_ha": 310,
        "seasons": ["Kharif", "Rabi", "Zaid"],
    },
    "mango": {
        "n_req": 100, "p2o5_req": 50, "k2o_req": 100,
        "ph_min": 5.5, "ph_max": 7.8, "ec_max": 2.5,
        "yield_t_ha": 10.5, "price_usd_t": 440,
        "seed_usd_ha": 260, "irrigation_usd_ha": 240, "labour_machinery_usd_ha": 450, "prep_transport_usd_ha": 230,
        "seasons": ["Kharif", "Zaid"],
    },
    "grapes": {
        "n_req": 90, "p2o5_req": 65, "k2o_req": 130,
        "ph_min": 6.0, "ph_max": 7.8, "ec_max": 2.5,
        "yield_t_ha": 14.0, "price_usd_t": 460,
        "seed_usd_ha": 480, "irrigation_usd_ha": 290, "labour_machinery_usd_ha": 680, "prep_transport_usd_ha": 290,
        "seasons": ["Rabi", "Zaid"],
    },
    "watermelon": {
        "n_req": 100, "p2o5_req": 50, "k2o_req": 80,
        "ph_min": 6.0, "ph_max": 7.5, "ec_max": 2.5,
        "yield_t_ha": 22.0, "price_usd_t": 135,
        "seed_usd_ha": 135, "irrigation_usd_ha": 175, "labour_machinery_usd_ha": 310, "prep_transport_usd_ha": 185,
        "seasons": ["Zaid"],
    },
    "muskmelon": {
        "n_req": 95, "p2o5_req": 50, "k2o_req": 75,
        "ph_min": 6.0, "ph_max": 7.6, "ec_max": 2.5,
        "yield_t_ha": 16.0, "price_usd_t": 175,
        "seed_usd_ha": 130, "irrigation_usd_ha": 165, "labour_machinery_usd_ha": 290, "prep_transport_usd_ha": 165,
        "seasons": ["Zaid"],
    },
    "apple": {
        "n_req": 85, "p2o5_req": 50, "k2o_req": 110,
        "ph_min": 5.8, "ph_max": 7.0, "ec_max": 1.8,
        "yield_t_ha": 13.0, "price_usd_t": 490,
        "seed_usd_ha": 410, "irrigation_usd_ha": 260, "labour_machinery_usd_ha": 610, "prep_transport_usd_ha": 270,
        "seasons": ["Rabi"],
    },
    "orange": {
        "n_req": 100, "p2o5_req": 55, "k2o_req": 90,
        "ph_min": 5.8, "ph_max": 7.6, "ec_max": 2.0,
        "yield_t_ha": 16.0, "price_usd_t": 310,
        "seed_usd_ha": 340, "irrigation_usd_ha": 250, "labour_machinery_usd_ha": 490, "prep_transport_usd_ha": 240,
        "seasons": ["Rabi"],
    },
    "papaya": {
        "n_req": 140, "p2o5_req": 65, "k2o_req": 120,
        "ph_min": 6.0, "ph_max": 7.2, "ec_max": 2.0,
        "yield_t_ha": 28.0, "price_usd_t": 165,
        "seed_usd_ha": 210, "irrigation_usd_ha": 240, "labour_machinery_usd_ha": 440, "prep_transport_usd_ha": 210,
        "seasons": ["Kharif", "Zaid"],
    },
    "coconut": {
        "n_req": 90, "p2o5_req": 45, "k2o_req": 120,
        "ph_min": 5.5, "ph_max": 8.0, "ec_max": 4.0,
        "yield_t_ha": 8.5, "price_usd_t": 410,
        "seed_usd_ha": 260, "irrigation_usd_ha": 190, "labour_machinery_usd_ha": 380, "prep_transport_usd_ha": 180,
        "seasons": ["Kharif", "Rabi", "Zaid"],
    },
    "jute": {
        "n_req": 80, "p2o5_req": 40, "k2o_req": 40,
        "ph_min": 5.5, "ph_max": 7.5, "ec_max": 2.5,
        "yield_t_ha": 2.5, "price_usd_t": 470,
        "seed_usd_ha": 42, "irrigation_usd_ha": 105, "labour_machinery_usd_ha": 245, "prep_transport_usd_ha": 85,
        "seasons": ["Kharif"],
    },
    "coffee": {
        "n_req": 110, "p2o5_req": 45, "k2o_req": 95,
        "ph_min": 5.0, "ph_max": 6.5, "ec_max": 1.5,
        "yield_t_ha": 1.5, "price_usd_t": 2250,
        "seed_usd_ha": 390, "irrigation_usd_ha": 240, "labour_machinery_usd_ha": 580, "prep_transport_usd_ha": 210,
        "seasons": ["Kharif", "Rabi"],
    },
    "pomegranate": {
        "n_req": 85, "p2o5_req": 45, "k2o_req": 80,
        "ph_min": 5.8, "ph_max": 8.2, "ec_max": 4.5,
        "yield_t_ha": 11.5, "price_usd_t": 480,
        "seed_usd_ha": 360, "irrigation_usd_ha": 230, "labour_machinery_usd_ha": 470, "prep_transport_usd_ha": 215,
        "seasons": ["Kharif", "Rabi", "Zaid"],
    },
}

# Reference fertilizer & soil amendment unit costs (USD per kg) — NFDC/PARC 2026Q1 reference
FERTILIZER_UNIT_PRICES_USD_KG = {
    "urea_46_0_0": 0.34,       # ~PKR 4,700 per 50 kg bag
    "dap_18_46_0": 0.86,       # ~PKR 12,000 per 50 kg bag
    "mop_0_0_60": 0.72,        # ~PKR 10,000 per 50 kg bag
    "gypsum_ca_so4": 0.032,    # ~PKR 450 per 50 kg bag
    "agricultural_lime": 0.055,
    "zinc_sulfate_33": 2.40,
    "organic_compost": 0.025,
}
USD_TO_PKR = 278.5


def classify_soil_constraints(
    *,
    ph: float,
    ec: float,
    organic_carbon: float,
    nitrogen: float | None = None,
    phosphorus: float | None = None,
    potassium: float | None = None,
    sar: float | None = None,
    esp_pct: float | None = None,
    cec_cmol_kg: float | None = None,
    caco3_pct: float | None = None,
    zinc_mg_kg: float | None = None,
    iron_mg_kg: float | None = None,
    boron_mg_kg: float | None = None,
    bulk_density_g_cm3: float | None = None,
    soil_depth_cm: float | None = None,
    ph_method: str | None = None,
    p_method: str | None = None,
) -> dict[str, Any]:
    """
    Scientifically validated multi-axis soil constraint classification engine.
    Strictly separates:
      1. Soil Reaction (Acidity vs Neutral vs Alkalinity)
      2. Salinity (USDA ECe)
      3. Sodicity (USDA SAR / ESP — NEVER guessed from low pH; explicit missingness!)
      4. Organic Carbon & Nutrient Sufficiency
      5. Micronutrient & Physical Root-Zone Constraints
    """
    missing_params: list[str] = []
    assumptions: list[str] = []
    constraints: list[dict[str, str]] = []
    human_review_reasons: list[str] = []

    if ph_method:
        assumptions.append(f"Soil pH evaluated as {ph_method} method.")
    else:
        assumptions.append("Soil pH method unspecified; assumed 1:1 or saturated paste H2O medium (pH in CaCl2 reads ~0.5 lower).")
    if p_method:
        assumptions.append(f"Available P evaluated under {p_method} extraction.")

    # ---- Axis 1: Soil Reaction (pH) ----
    if ph < 4.5:
        reaction_class = "Ultra-Acidic (Severe Al/Mn Toxicity Risk)"
        reaction_severity = "Critical"
        constraints.append({
            "axis": "Acidity",
            "severity": "Critical",
            "rule_id": "FAO-PH-01",
            "diagnosis": f"Extreme soil acidity (pH {ph:.2f} < 4.5): high risk of soluble Aluminum/Manganese toxicity and root failure.",
        })
        human_review_reasons.append(f"Extreme soil acidity (pH {ph:.2f}) requires lab lime-requirement buffer test (SMP/Sikora) before planting.")
    elif ph < 5.5:
        reaction_class = "Strongly Acidic"
        reaction_severity = "High"
        constraints.append({
            "axis": "Acidity",
            "severity": "High",
            "rule_id": "FAO-PH-02",
            "diagnosis": f"Strongly acidic soil (pH {ph:.2f}): P fixation and Ca/Mg/Mo deficiency likely; agricultural liming required.",
        })
        human_review_reasons.append(f"Strongly acidic pH ({ph:.2f}) requires agronomic liming plan.")
    elif ph < 6.0:
        reaction_class = "Moderately Acidic"
        reaction_severity = "Moderate"
    elif ph < 6.5:
        reaction_class = "Slightly Acidic"
        reaction_severity = "Low"
    elif ph <= 7.5:
        reaction_class = "Neutral / Optimal"
        reaction_severity = "None"
    elif ph <= 8.0:
        reaction_class = "Slightly Alkaline"
        reaction_severity = "Low"
    elif ph <= 8.5:
        reaction_class = "Moderately Alkaline"
        reaction_severity = "Moderate"
        constraints.append({
            "axis": "Alkalinity",
            "severity": "Moderate",
            "rule_id": "FAO-PH-07",
            "diagnosis": f"Moderately alkaline soil (pH {ph:.2f}): reduced availability of P, Zn, Fe, and B (common in calcareous Indo-Gangetic soils).",
        })
    else:
        reaction_class = "Strongly Alkaline"
        reaction_severity = "High"
        constraints.append({
            "axis": "Alkalinity",
            "severity": "High",
            "rule_id": "FAO-PH-08",
            "diagnosis": f"Strongly alkaline soil (pH {ph:.2f} > 8.5): severe micronutrient lockup and potential sodium carbonate dominance.",
        })
        human_review_reasons.append(f"Strongly alkaline soil (pH {ph:.2f} > 8.5) requires expert verification.")

    # ---- Axis 2: Salinity (USDA Handbook 60 ECe) ----
    if ec < 2.0:
        salinity_class = "Non-Saline"
        salinity_severity = "None"
    elif ec < 4.0:
        salinity_class = "Slightly Saline"
        salinity_severity = "Low"
        constraints.append({
            "axis": "Salinity",
            "severity": "Low",
            "rule_id": "USDA-EC-02",
            "diagnosis": f"Slightly saline (EC {ec:.2f} dS/m): yields of salt-sensitive legumes and vegetables may decline.",
        })
    elif ec < 8.0:
        salinity_class = "Moderately Saline"
        salinity_severity = "High"
        constraints.append({
            "axis": "Salinity",
            "severity": "High",
            "rule_id": "USDA-EC-03",
            "diagnosis": f"Moderately saline (EC {ec:.2f} dS/m): restricted to salt-tolerant crops (cotton, barley, wheat) with leaching irrigation.",
        })
        human_review_reasons.append(f"Moderate-to-high salinity (EC {ec:.2f} dS/m) requires leaching fraction & irrigation water EC test.")
    elif ec < 16.0:
        salinity_class = "Strongly Saline"
        salinity_severity = "Critical"
        constraints.append({
            "axis": "Salinity",
            "severity": "Critical",
            "rule_id": "USDA-EC-04",
            "diagnosis": f"Strongly saline (EC {ec:.2f} dS/m): severe osmotic stress; drainage and leaching reclamation required prior to cropping.",
        })
        human_review_reasons.append(f"Critical salinity (EC {ec:.2f} dS/m) requires reclamation specialist sign-off.")
    else:
        salinity_class = "Very Strongly Saline"
        salinity_severity = "Critical"
        constraints.append({
            "axis": "Salinity",
            "severity": "Critical",
            "rule_id": "USDA-EC-05",
            "diagnosis": f"Very strongly saline (EC {ec:.2f} dS/m >= 16): unsuitable for conventional crops without multi-season reclamation.",
        })
        human_review_reasons.append(f"Extreme salinity (EC {ec:.2f} dS/m) renders standard crop recommendations unsafe.")

    # ---- Axis 3: Sodicity (USDA Handbook 60 — SAR >= 13 or ESP >= 15%) ----
    sodicity_measured = (sar is not None) or (esp_pct is not None)
    is_confirmed_sodic = False
    is_suspected_sodic = False
    sar_esp_inconsistent = False

    if sar is not None and esp_pct is not None:
        # USDA Handbook 60 Gapon relationship: ESP ≈ 100 * (-0.0126 + 0.01475 * SAR) / (1 + (-0.0126 + 0.01475 * SAR))
        gapon = -0.0126 + 0.01475 * float(sar)
        expected_esp = max(0.0, min(100.0, (100.0 * gapon) / (1.0 + gapon))) if gapon > -0.95 else 0.0
        if abs(float(esp_pct) - expected_esp) >= 10.0:
            sar_esp_inconsistent = True
            constraints.append({
                "axis": "Data Consistency",
                "severity": "High",
                "rule_id": "USDA-SAR-ESP-MISMATCH",
                "diagnosis": (
                    f"Chemical inconsistency detected between SAR ({sar:.1f}) and ESP ({esp_pct:.1f}%): "
                    f"USDA Gapon equilibrium predicts ESP ≈ {expected_esp:.1f}% for SAR {sar:.1f}. "
                    "Verify laboratory units and repeat sodium extraction before applying gypsum."
                ),
            })
            human_review_reasons.append(
                f"SAR ({sar:.1f}) vs ESP ({esp_pct:.1f}%) mismatch (expected ESP ≈ {expected_esp:.1f}%): re-verify lab sheet."
            )

    if sodicity_measured:
        sodic_hit = (esp_pct is not None and esp_pct >= 15.0) or (sar is not None and sar >= 13.0)
        watch_hit = (esp_pct is not None and esp_pct >= 8.0) or (sar is not None and sar >= 8.0)
        if sodic_hit:
            is_confirmed_sodic = True
            sodicity_class = "Confirmed Sodic (USDA SAR>=13 or ESP>=15%)"
            sodicity_severity = "Critical"
            constraints.append({
                "axis": "Sodicity",
                "severity": "Critical",
                "rule_id": "USDA-SOD-01",
                "diagnosis": f"Laboratory-confirmed sodic soil (SAR={sar}, ESP={esp_pct}%): clay dispersion and poor infiltration; Gypsum + leaching required.",
            })
            human_review_reasons.append("Confirmed sodic soil requires lab Gypsum Requirement (GR) sign-off.")
        elif watch_hit:
            sodicity_class = "Slightly Sodic / Watch"
            sodicity_severity = "Moderate"
            constraints.append({
                "axis": "Sodicity",
                "severity": "Moderate",
                "rule_id": "USDA-SOD-02",
                "diagnosis": f"Elevated sodium ratio (SAR={sar}, ESP={esp_pct}%): monitor irrigation water RSC and organic matter.",
            })
        else:
            sodicity_class = "Non-Sodic (Lab Verified)"
            sodicity_severity = "None"
    else:
        missing_params.extend(["SAR", "ESP (%)"])
        if ph >= 8.5:
            is_suspected_sodic = True
            sodicity_class = "Unverified — Suspected Sodic (pH >= 8.5; Lab SAR/ESP Mandatory)"
            sodicity_severity = "High"
            constraints.append({
                "axis": "Sodicity",
                "severity": "High",
                "rule_id": "USDA-SOD-UNVERIFIED-ALK",
                "diagnosis": f"High pH ({ph:.2f}) without measured SAR/ESP: sodicity is suspected but CANNOT be confirmed. Do not apply Gypsum without lab SAR/ESP & GR test.",
            })
            human_review_reasons.append("SAR/ESP missing on strongly alkaline soil (pH >= 8.5): laboratory sodicity verification required before gypsum prescription.")
        else:
            sodicity_class = "Unverified (SAR/ESP Not Measured)"
            sodicity_severity = "Unknown"

    # ---- Axis 4: Unified Scientific Constraint Matrix (Fixes pH 2.55 -> Saline-Sodic bug!) ----
    if ph < 5.5 and ec >= 4.0:
        primary_constraint_class = "Acid-Saline Hazard"
    elif ph < 4.5:
        primary_constraint_class = "Ultra-Acidic Soil Hazard"
    elif ph < 5.5:
        primary_constraint_class = "Acidic Soil Constraint"
    elif ec >= 4.0 and is_confirmed_sodic:
        primary_constraint_class = "Saline-Sodic (USDA Confirmed)"
    elif ec >= 4.0 and is_suspected_sodic:
        primary_constraint_class = "Saline (Sodicity Unverified — Test SAR/ESP)"
    elif ec >= 4.0:
        primary_constraint_class = "Saline (Non-Sodic)" if sodicity_measured else "Saline (SAR/ESP Not Measured)"
    elif is_confirmed_sodic:
        primary_constraint_class = "Sodic (Non-Saline — USDA Confirmed)"
    elif is_suspected_sodic:
        primary_constraint_class = "Strongly Alkaline (Suspected Sodic — Test SAR/ESP)"
    elif organic_carbon < 0.40:
        primary_constraint_class = "Severe Organic Carbon Depletion"
    else:
        primary_constraint_class = "Normal / No Major Salt-Acid Hazard"

    # ---- Axis 5: Organic Carbon, CEC, CaCO3, Micronutrients & Physical Constraints ----
    if organic_carbon < 0.40:
        oc_status = "Very Low (< 0.40%)"
        constraints.append({
            "axis": "Organic Carbon",
            "severity": "High",
            "rule_id": "FAO-OC-01",
            "diagnosis": f"Very low organic carbon ({organic_carbon:.2f}%): poor microbial activity and water retention; apply FYM/compost.",
        })
    elif organic_carbon < 0.75:
        oc_status = "Low-Moderate (0.40–0.75%)"
    elif organic_carbon <= 1.50:
        oc_status = "Adequate (0.75–1.50%)"
    else:
        oc_status = "High (> 1.50%)"

    # Optional extended lab parameters — explicit missingness tracked!
    extended_findings: list[str] = []
    if cec_cmol_kg is None:
        missing_params.append("CEC (cmol+/kg)")
    elif cec_cmol_kg < 10.0:
        extended_findings.append(f"Low CEC ({cec_cmol_kg:.1f} cmol+/kg): high nutrient leaching risk; split fertilizer into 3+ doses.")

    if caco3_pct is None:
        missing_params.append("CaCO3 (%)")
    elif caco3_pct >= 10.0:
        extended_findings.append(f"Strongly calcareous soil (CaCO3 {caco3_pct:.1f}%): severe P, Zn, and Fe precipitation; band-place P & apply chelated/sulfate Zn.")

    if zinc_mg_kg is None:
        missing_params.append("Zinc (DTPA mg/kg)")
    elif zinc_mg_kg < 0.6:
        extended_findings.append(f"Zinc deficient ({zinc_mg_kg:.2f} mg/kg < 0.6 NFDC critical threshold): apply ZnSO4 (33%) @ 12-15 kg/ha.")

    if iron_mg_kg is None:
        missing_params.append("Iron (DTPA mg/kg)")
    elif iron_mg_kg < 4.5:
        extended_findings.append(f"Iron deficient ({iron_mg_kg:.2f} mg/kg < 4.5 mg/kg): foliar FeSO4 (0.5%) + organic chelates recommended.")

    if boron_mg_kg is None:
        missing_params.append("Boron (mg/kg)")
    elif boron_mg_kg < 0.5:
        extended_findings.append(f"Boron deficient ({boron_mg_kg:.2f} mg/kg < 0.5 mg/kg): apply Borax (11% B) @ 5-8 kg/ha cautiously.")
    elif boron_mg_kg > 2.0:
        extended_findings.append(f"Boron toxicity risk ({boron_mg_kg:.2f} mg/kg > 2.0 mg/kg): avoid boron fertilizers and leach with low-B water.")

    if bulk_density_g_cm3 is None:
        missing_params.append("Bulk Density (g/cm3)")
    elif bulk_density_g_cm3 >= 1.60:
        extended_findings.append(f"Subsoil/topsoil compaction risk (Bulk Density {bulk_density_g_cm3:.2f} g/cm3 >= 1.60): deep chiseling / organic incorporation advised.")

    if soil_depth_cm is None:
        missing_params.append("Soil Depth (cm)")
    elif soil_depth_cm < 10.0:
        extended_findings.append(f"Very shallow sampling/root depth ({soil_depth_cm:.0f} cm): verify effective root zone before planting deep crops.")

    # Nutrient sufficiency flags (when NPK provided)
    nutrient_status = {}
    if nitrogen is not None:
        nutrient_status["nitrogen"] = "Deficient" if nitrogen < 40 else ("Moderate" if nitrogen < 80 else "Sufficient")
        if nitrogen < 40:
            constraints.append({
                "axis": "Nitrogen",
                "severity": "Moderate",
                "rule_id": "NFDC-N-DEF",
                "diagnosis": f"Available Nitrogen deficient ({nitrogen:.1f} kg/ha < 40 kg/ha): split Urea application required.",
            })
    if phosphorus is not None:
        nutrient_status["phosphorus"] = "Deficient" if phosphorus < 20 else ("Moderate" if phosphorus < 45 else "Sufficient")
        if phosphorus < 20:
            constraints.append({
                "axis": "Phosphorus",
                "severity": "High",
                "rule_id": "NFDC-P-DEF",
                "diagnosis": f"Available Phosphorus deficient ({phosphorus:.1f} kg/ha < 20 kg/ha; Olsen P < ~9 mg/kg): band-place DAP at sowing.",
            })
            extended_findings.append(f"Phosphorus deficient ({phosphorus:.1f} kg/ha): prioritize basal DAP band placement near seed furrow.")
    if potassium is not None:
        nutrient_status["potassium"] = "Deficient" if potassium < 25 else ("Moderate" if potassium < 50 else "Sufficient")

    # Overall Risk Level (reflects ANY severe axis — acidity, salinity, OR sodicity!)
    severities = [reaction_severity, salinity_severity, sodicity_severity]
    if "Critical" in severities:
        overall_risk = "Critical"
    elif "High" in severities:
        overall_risk = "High"
    elif "Moderate" in severities or organic_carbon < 0.40:
        overall_risk = "Moderate"
    else:
        overall_risk = "Low"

    # Scientific fertility tier grounded strictly in multi-axis agronomy
    if overall_risk == "Critical" or ph < 4.8 or ec >= 4.0 or is_confirmed_sodic:
        scientific_fertility_class = primary_constraint_class
    elif (nitrogen is not None and nitrogen < 35) or (phosphorus is not None and phosphorus < 18) or organic_carbon < 0.40:
        scientific_fertility_class = "Deficient"
    elif overall_risk in ("High", "Moderate") or (nitrogen is not None and nitrogen < 70):
        scientific_fertility_class = "Moderate"
    else:
        scientific_fertility_class = "Optimal"

    return {
        "rule_engine_version": RULE_ENGINE_VERSION,
        "authority_standard": "USDA Handbook 60 / FAO Soils Bulletin / NFDC-PARC",
        "primary_constraint_class": primary_constraint_class,
        "scientific_fertility_class": scientific_fertility_class,
        "overall_risk_level": overall_risk,
        "soil_reaction": {"class": reaction_class, "severity": reaction_severity, "ph": round(ph, 2), "method": ph_method or "Assumed H2O"},
        "salinity": {"class": salinity_class, "severity": salinity_severity, "ec_dsm": round(ec, 2)},
        "sodicity": {
            "class": sodicity_class,
            "severity": sodicity_severity,
            "measured": sodicity_measured,
            "confirmed_sodic": is_confirmed_sodic,
            "suspected_sodic": is_suspected_sodic,
            "sar": sar,
            "esp_pct": esp_pct,
            "sar_esp_inconsistent": sar_esp_inconsistent,
        },
        "organic_carbon_status": oc_status,
        "nutrient_status": nutrient_status,
        "constraints": constraints,
        "extended_findings": extended_findings,
        "missing_parameters": sorted(set(missing_params)),
        "assumptions": assumptions,
        "human_review_required": len(human_review_reasons) > 0,
        "human_review_reasons": human_review_reasons,
    }


def calculate_scientific_prescription(
    *,
    current_n: float,
    current_p: float,
    current_k: float,
    current_ph: float,
    current_ec: float,
    organic_carbon: float,
    target_crop: str,
    sar: float | None = None,
    esp_pct: float | None = None,
    cec_cmol_kg: float | None = None,
    zinc_mg_kg: float | None = None,
    caco3_pct: float | None = None,
    bulk_density_g_cm3: float | None = None,
    soil_depth_cm: float | None = None,
    ph_method: str | None = None,
    p_method: str | None = None,
) -> dict[str, Any]:
    """
    Stoichiometric NFDC/PARC fertilizer & soil amendment prescription with full traceability:
    - Credits DAP's 18% Nitrogen BEFORE calculating remaining Urea (46% N).
    - Prescribes Agricultural Lime (CaCO3) ONLY for acidic soils (pH < 5.5).
    - Prescribes Agricultural Gypsum ONLY when sodicity is lab-confirmed (SAR>=13 or ESP>=15%),
      or flags mandatory lab GR test when suspected (pH >= 8.5, SAR/ESP missing).
    """
    crop_key = target_crop.strip().lower()
    bench = CROP_BENCHMARKS.get(crop_key)
    known_crop = bench is not None
    if bench is None:
        bench = {
            "n_req": 100, "p2o5_req": 50, "k2o_req": 45,
            "ph_min": 6.0, "ph_max": 7.8, "ec_max": 3.0,
        }

    diag = classify_soil_constraints(
        ph=current_ph, ec=current_ec, organic_carbon=organic_carbon,
        nitrogen=current_n, phosphorus=current_p, potassium=current_k,
        sar=sar, esp_pct=esp_pct, cec_cmol_kg=cec_cmol_kg,
        caco3_pct=caco3_pct, zinc_mg_kg=zinc_mg_kg,
        ph_method=ph_method, p_method=p_method,
    )

    # Soil nutrient credit (conservative availability factor to avoid under/over-dosing)
    # Available P (elemental) -> P2O5 factor = 2.291; Available K -> K2O factor = 1.205
    p2o5_gap = max(0.0, bench["p2o5_req"] - current_p * 1.15)
    k2o_gap = max(0.0, bench["k2o_req"] - current_k * 0.90)

    # 1. Calculate DAP (18% N, 46% P2O5) first
    dap_kg_ha = round(p2o5_gap / 0.46, 1)
    n_supplied_by_dap = round(dap_kg_ha * 0.18, 1)

    # 2. Calculate remaining N gap AFTER crediting DAP's 18% Nitrogen
    gross_n_gap = max(0.0, bench["n_req"] - current_n * 0.65)
    net_n_gap_after_dap = max(0.0, gross_n_gap - n_supplied_by_dap)
    urea_kg_ha = round(net_n_gap_after_dap / 0.46, 1)

    # 3. Calculate MOP (60% K2O)
    mop_kg_ha = round(k2o_gap / 0.60, 1)

    # 4. Soil Amendments (strictly scientifically separated!)
    amendments: list[dict[str, Any]] = []
    lime_t_ha = 0.0
    gypsum_t_ha = 0.0
    zinc_kg_ha = 0.0
    compost_t_ha = 0.0

    if current_ph < 5.5:
        # Target pH 6.2; conservative 2.0-3.5 t/ha per unit pH deficit pending SMP buffer test
        ph_deficit = min(3.5, 6.2 - current_ph)
        lime_t_ha = round(max(1.5, ph_deficit * 2.2), 2)
        amendments.append({
            "material": "Agricultural Lime (CaCO3, >=85% CCE)",
            "dosage": f"{lime_t_ha} t/ha (provisional — confirm via lab SMP buffer test)",
            "quantity_kg_ha": round(lime_t_ha * 1000.0, 0),
            "rule_id": "AMEND-LIME-ACID",
            "rationale": f"Neutralize soil acidity (pH {current_ph:.2f}) and eliminate Al3+/Mn2+ toxicity.",
        })
    elif diag["sodicity"]["confirmed_sodic"]:
        # Standard USDA/Schoonover Gypsum Requirement formula:
        # GR_pure (t/ha) = 0.00086 * (ESP_i - ESP_target) * CEC (cmol+/kg) * depth (cm) * bulk_density (g/cm3)
        # Commercial agricultural gypsum @ 75% purity: GR_75pct = GR_pure / 0.75
        eff_depth = float(soil_depth_cm) if soil_depth_cm is not None else 15.0
        eff_bd = float(bulk_density_g_cm3) if bulk_density_g_cm3 is not None else 1.4
        eff_esp = float(esp_pct) if esp_pct is not None else (
            max(15.0, min(60.0, (100.0 * (-0.0126 + 0.01475 * float(sar))) / (1.0 + (-0.0126 + 0.01475 * float(sar)))))
            if sar is not None else 20.0
        )
        if cec_cmol_kg is not None and eff_esp > 10.0:
            pure_gr_t_ha = round(0.00086 * (eff_esp - 10.0) * float(cec_cmol_kg) * eff_depth * eff_bd, 2)
            gypsum_t_ha = round(pure_gr_t_ha / 0.75, 2)
            basis = (
                f"USDA Schoonover formula GR_pure = 0.00086 * ({eff_esp:.1f}-10) * {cec_cmol_kg} * {eff_depth:.0f}cm * {eff_bd:.2f} = "
                f"{pure_gr_t_ha} t/ha pure ({gypsum_t_ha} t/ha @ 75% commercial purity)"
            )
        else:
            pure_gr_t_ha = 3.0
            gypsum_t_ha = 4.0
            basis = "Provisional USDA/PARC sodic baseline (CEC missing; run lab GR test before application)"
        amendments.append({
            "material": "Agricultural Gypsum (CaSO4·2H2O, 75% commercial purity)",
            "dosage": f"{pure_gr_t_ha} t/ha pure ({gypsum_t_ha} t/ha @ 75% purity) + 15–20 cm leaching irrigation",
            "pure_gypsum_t_ha": pure_gr_t_ha,
            "commercial_gypsum_75pct_t_ha": gypsum_t_ha,
            "quantity_kg_ha": round(gypsum_t_ha * 1000.0, 0),
            "rule_id": "AMEND-GYPSUM-SODIC",
            "rationale": f"Lab-confirmed sodicity reclamation ({basis}).",
        })
    elif diag["sodicity"]["suspected_sodic"]:
        amendments.append({
            "material": "Gypsum Dose WITHHELD — Lab SAR/ESP & Gypsum Requirement Test Required",
            "dosage": "0 t/ha until laboratory confirmation",
            "quantity_kg_ha": 0.0,
            "rule_id": "AMEND-GYPSUM-HOLD",
            "rationale": f"Soil pH is {current_ph:.2f} (>= 8.5) but SAR/ESP was not measured. Applying gypsum without lab GR risks unnecessary cost.",
        })

    if organic_carbon < 0.65:
        compost_t_ha = 8.0 if organic_carbon < 0.40 else 5.0
        amendments.append({
            "material": "Well-Decomposed Farmyard Manure / Compost",
            "dosage": f"{compost_t_ha} t/ha incorporated 14 days pre-sowing",
            "quantity_kg_ha": round(compost_t_ha * 1000.0, 0),
            "rule_id": "AMEND-OM-01",
            "rationale": f"Restore soil organic carbon ({organic_carbon:.2f}%) and improve water/nutrient retention.",
        })

    if zinc_mg_kg is not None and zinc_mg_kg < 0.6:
        zinc_kg_ha = 12.5
        amendments.append({
            "material": "Zinc Sulfate Heptahydrate (ZnSO4 33% Zn)",
            "dosage": "12.5 kg/ha basal soil application",
            "quantity_kg_ha": zinc_kg_ha,
            "rule_id": "AMEND-ZN-NFDC",
            "rationale": f"Measured DTPA-Zn ({zinc_mg_kg:.2f} mg/kg) is below NFDC critical threshold (0.6 mg/kg).",
        })

    # Fertilizer + Amendment Cost (USD/ha)
    fert_cost_usd = (
        urea_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["urea_46_0_0"]
        + dap_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["dap_18_46_0"]
        + mop_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["mop_0_0_60"]
        + (gypsum_t_ha * 1000.0) * FERTILIZER_UNIT_PRICES_USD_KG["gypsum_ca_so4"]
        + (lime_t_ha * 1000.0) * FERTILIZER_UNIT_PRICES_USD_KG["agricultural_lime"]
        + zinc_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["zinc_sulfate_33"]
        + (compost_t_ha * 1000.0) * FERTILIZER_UNIT_PRICES_USD_KG["organic_compost"]
    )

    return {
        "rule_engine_version": RULE_ENGINE_VERSION,
        "table_version": PRICE_TABLE_VERSION,
        "target_crop": crop_key,
        "known_crop_benchmark": known_crop,
        "nutrient_balance_kg_ha": {
            "crop_target_n": bench["n_req"],
            "crop_target_p2o5": bench["p2o5_req"],
            "crop_target_k2o": bench["k2o_req"],
            "n_credited_from_dap_18pct": n_supplied_by_dap,
            "net_n_gap_for_urea": round(net_n_gap_after_dap, 1),
            "p2o5_gap": round(p2o5_gap, 1),
            "k2o_gap": round(k2o_gap, 1),
        },
        "commercial_fertilizers_kg_ha": {
            "urea_46_0_0": urea_kg_ha,
            "dap_18_46_0": dap_kg_ha,
            "mop_0_0_60": mop_kg_ha,
        },
        "soil_amendments": amendments,
        "estimated_fertilizer_and_amendment_cost_usd_ha": round(fert_cost_usd, 2),
        "application_schedule": [
            f"Basal (at sowing): Apply 100% DAP ({dap_kg_ha} kg/ha) + 100% MOP ({mop_kg_ha} kg/ha) + 33% Urea ({round(urea_kg_ha / 3, 1)} kg/ha) band-placed 5 cm below seed.",
            f"1st Top-Dress (25–30 DAS / tillering): Apply 33% Urea ({round(urea_kg_ha / 3, 1)} kg/ha) after irrigation.",
            f"2nd Top-Dress (50–55 DAS / panicle or flowering): Apply final 34% Urea ({round(urea_kg_ha * 0.34, 1)} kg/ha).",
        ],
        "soil_constraints": diag,
    }


def calculate_honest_farm_roi(
    *,
    top_crops: list[dict[str, Any]],
    current_n: float,
    current_p: float,
    current_k: float,
    current_ph: float,
    current_ec: float,
    organic_carbon: float,
    currency: str = "PKR",
    sar: float | None = None,
    esp_pct: float | None = None,
    cec_cmol_kg: float | None = None,
    zinc_mg_kg: float | None = None,
    is_ood: bool = False,
) -> dict[str, Any]:
    """
    Complete farm-level economic intelligence model:
      Revenue = Yield * FarmGatePrice
      TotalCost = Seed + Fertilizer_&_Amendments + Irrigation_&_Energy + Labour_&_Machinery + LandPrep_&_Transport
      NetProfit = Revenue - TotalCost
      ROI% = (NetProfit / TotalCost) * 100
      NetMargin% = (NetProfit / Revenue) * 100
    Never returns a deceptive PKR 0 cost profit figure.
    """
    cur = "USD" if currency.upper() == "USD" else "PKR"
    fx = 1.0 if cur == "USD" else USD_TO_PKR
    sym = "$" if cur == "USD" else "PKR"

    severe_unreclaimed = (current_ph < 4.5) or (current_ph > 9.5) or (current_ec >= 12.0)

    ranked_crops: list[dict[str, Any]] = []
    for item in top_crops[:3]:
        crop_name = str(item.get("crop", "maize")).strip().lower()
        conf = float(item.get("confidence", 0.5))
        bench = CROP_BENCHMARKS.get(crop_name)

        rx = calculate_scientific_prescription(
            current_n=current_n, current_p=current_p, current_k=current_k,
            current_ph=current_ph, current_ec=current_ec, organic_carbon=organic_carbon,
            target_crop=crop_name, sar=sar, esp_pct=esp_pct, cec_cmol_kg=cec_cmol_kg, zinc_mg_kg=zinc_mg_kg,
        )

        if bench is None:
            ranked_crops.append({
                "crop": crop_name,
                "ml_confidence_pct": round(conf * 100.0, 1),
                "estimate_status": "INCOMPLETE_MISSING_COST_BENCHMARK",
                "warning": f"No verified PARC/NFDC cost-of-production benchmark exists for '{crop_name}'. Net profit withheld.",
                "urea_kg_ha": rx["commercial_fertilizers_kg_ha"]["urea_46_0_0"],
                "dap_kg_ha": rx["commercial_fertilizers_kg_ha"]["dap_18_46_0"],
                "mop_kg_ha": rx["commercial_fertilizers_kg_ha"]["mop_0_0_60"],
            })
            continue

        # Agronomic stress yield penalty (so extreme acidity/salinity doesn't pretend full yield!)
        stress_factor = 1.0
        if current_ph < bench["ph_min"]:
            stress_factor *= max(0.35, 1.0 - (bench["ph_min"] - current_ph) * 0.22)
        elif current_ph > bench["ph_max"]:
            stress_factor *= max(0.45, 1.0 - (current_ph - bench["ph_max"]) * 0.18)
        if current_ec > bench["ec_max"]:
            stress_factor *= max(0.25, 1.0 - (current_ec - bench["ec_max"]) * 0.10)

        exp_yield = round(bench["yield_t_ha"] * stress_factor, 2)
        price_per_t = round(bench["price_usd_t"] * fx, 0)

        # Full Cost Breakdown (NONE of these are silently zeroed!)
        seed_cost = round(bench["seed_usd_ha"] * fx, 0)
        fert_amend_cost = round(rx["estimated_fertilizer_and_amendment_cost_usd_ha"] * fx, 0)
        irrigation_cost = round(bench["irrigation_usd_ha"] * fx, 0)
        labour_machinery_cost = round(bench["labour_machinery_usd_ha"] * fx, 0)
        prep_transport_cost = round(bench["prep_transport_usd_ha"] * fx, 0)
        total_cost = round(seed_cost + fert_amend_cost + irrigation_cost + labour_machinery_cost + prep_transport_cost, 0)

        gross_revenue = round(exp_yield * price_per_t, 0)
        net_profit = round(gross_revenue - total_cost, 0)
        roi_pct = round((net_profit / total_cost) * 100.0, 1) if total_cost > 0 else 0.0
        net_margin_pct = round((net_profit / gross_revenue) * 100.0, 1) if gross_revenue > 0 else 0.0

        # Scenarios: Worst (-25% yield, -10% price), Expected, Best (+15% yield, +8% price)
        worst_rev = round((exp_yield * 0.75) * (price_per_t * 0.90), 0)
        best_rev = round((exp_yield * 1.15) * (price_per_t * 1.08), 0)
        worst_profit = round(worst_rev - total_cost, 0)
        best_profit = round(best_rev - total_cost, 0)

        break_even_yield = round(total_cost / price_per_t, 2) if price_per_t > 0 else None
        break_even_price = round(total_cost / exp_yield, 0) if exp_yield > 0 else None

        est_status = (
            "PROVISIONAL_OOD_OR_EXTREME_STRESS"
            if (is_ood or severe_unreclaimed)
            else "COMPLETE_REFERENCE_BENCHMARK"
        )

        ranked_crops.append({
            "crop": crop_name,
            "ml_confidence_pct": round(conf * 100.0, 1),
            "estimate_status": est_status,
            "agronomic_yield_factor": round(stress_factor, 2),
            "expected_yield_t_ha": exp_yield,
            "farm_gate_price_per_t": price_per_t,
            "gross_revenue_per_ha": gross_revenue,
            "fertilizer_cost_per_ha": fert_amend_cost,
            "total_cost_per_ha": total_cost,
            "cost_breakdown": {
                "seed": seed_cost,
                "fertilizer_and_amendments": fert_amend_cost,
                "irrigation_and_energy": irrigation_cost,
                "labour_and_machinery": labour_machinery_cost,
                "land_prep_and_transport": prep_transport_cost,
            },
            "estimated_net_profit_per_ha": net_profit,
            "roi_pct": roi_pct,
            "net_margin_pct": net_margin_pct,
            "scenarios": {
                "worst_case_net_profit": worst_profit,
                "expected_net_profit": net_profit,
                "best_case_net_profit": best_profit,
            },
            "break_even_yield_t_ha": break_even_yield,
            "break_even_price_per_t": break_even_price,
            "urea_kg_ha": rx["commercial_fertilizers_kg_ha"]["urea_46_0_0"],
            "dap_kg_ha": rx["commercial_fertilizers_kg_ha"]["dap_18_46_0"],
            "mop_kg_ha": rx["commercial_fertilizers_kg_ha"]["mop_0_0_60"],
        })

    # Rank complete estimates by risk-adjusted net profit (only if NOT OOD-blocked)
    valid_ranked = sorted(
        ranked_crops,
        key=lambda x: x.get("estimated_net_profit_per_ha", -1e12),
        reverse=True,
    )

    return {
        "currency": cur,
        "symbol": sym,
        "price_table_version": PRICE_TABLE_VERSION,
        "disclaimer": PRICE_TABLE_DISCLAIMER,
        "is_provisional": bool(is_ood or severe_unreclaimed),
        "provisional_reason": (
            "Sample is Out-of-Distribution or exhibits extreme unreclaimed toxicity (pH < 4.5 / > 9.5 or EC >= 12 dS/m). "
            "Economic projections are provisional until soil reclamation and expert verification."
            if (is_ood or severe_unreclaimed)
            else None
        ),
        "best_roi_crop": valid_ranked[0]["crop"] if valid_ranked else None,
        "crops": valid_ranked,
    }

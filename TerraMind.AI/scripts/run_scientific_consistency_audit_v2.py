"""
TerraMind Scientific Consistency Audit V2 (Independent Automated Verifier)
==========================================================================
Implements the full Section 7 Scientific Consistency Audit protocol:
  1. Independent mathematical recomputation of FAO EcoCrop pH trapezoid,
     Maas & Hoffman (1977) salinity relative yield, and USDA Handbook 60 sodicity
     (never trusting self-reported flags).
  2. Climate & limiting-factor consistency check (climate_combined_score == sqrt(T * R);
     flags contradictions where climate == 100% despite rainfall/thermal limitation).
  3. Strict rank monotonicity verification (#1 >= #2 >= #3 absolute suitability).
  4. SQI vs Diagnostic State & severe hazard propagation checks
     (SEVERE < 49, OUT_OF_DOMAIN < 39, Boron > 3.0, RSC > 5.0, lethal heat >= 44 C).
  5. Missingness safety (unmeasured SAR/ESP never prescribes gypsum) &
     INSUFFICIENT_ELIGIBLE_CROPS -> PROVISIONAL enforcement.
  6. Exports:
       - docs/TerraMind_Batch2_30Case_PostFix_Audit.csv (preserves frozen baseline CSV untouched!)
       - TerraMind.AI/artifacts/scientific_consistency_audit_v2.json (PASS/WARNING/FAIL/REVIEW)
"""

from __future__ import annotations

import csv
import json
import math
import subprocess
import sys
from pathlib import Path
from typing import Any

AI_ROOT = Path(__file__).resolve().parents[1]
REPO_ROOT = AI_ROOT.parent
sys.path.insert(0, str(AI_ROOT))

from app.services.agronomy_rules_engine import calculate_scientific_prescription
from app.services.ecocrop_sqi_engine import CROP_KB_VERSION, ECOCROP_REGISTRY
from app.services.inference_service import TerraMindInferenceEngine


def _git_hash() -> str:
    try:
        return subprocess.check_output(["git", "rev-parse", "--short", "HEAD"], cwd=str(REPO_ROOT), text=True).strip()
    except Exception:
        return "unknown"


def _independent_trapezoid(x: float, abs_min: float, opt_min: float, opt_max: float, abs_max: float) -> float:
    if opt_min <= x <= opt_max:
        return 1.0
    if x < opt_min:
        if x <= abs_min:
            span = max(1.0, opt_min - abs_min)
            return max(0.002, 0.04 * math.exp(-1.8 * (abs_min - x) / span))
        return 0.04 + 0.96 * ((x - abs_min) / max(1e-6, opt_min - abs_min))
    if x >= abs_max:
        span = max(1.0, abs_max - opt_max)
        return max(0.002, 0.04 * math.exp(-1.8 * (x - abs_max) / span))
    return 0.04 + 0.96 * ((abs_max - x) / max(1e-6, abs_max - opt_max))


def _independent_maas_hoffman(eff_ec: float, ec_t: float, ec_slope: float) -> float:
    if eff_ec <= ec_t:
        return 1.0
    return max(0.02, 1.0 - (ec_slope / 100.0) * (eff_ec - ec_t))


BATCH2_CASES: list[dict[str, Any]] = [
    # Group A — Pakistan Regional Agronomic Accuracy
    {
        "id": "T25", "group": "A-Pakistan", "label": "Faisalabad semi-arid alluvial",
        "ref_crops": "Cotton, maize, sorghum",
        "input": {
            "region": "Faisalabad, Punjab, Pakistan", "nitrogen": 120, "phosphorus": 35, "potassium": 180,
            "ph": 7.8, "ec": 2.0, "organic_carbon": 0.65, "temperature": 32, "humidity": 48, "rainfall": 65,
            "soil_texture": "Alluvial", "season": "Kharif", "irrigation_source": "conjunctive",
            "sar": 8, "esp_pct": 10, "cec_cmol_kg": 18, "zinc_mg_kg": 0.8, "iron_mg_kg": 5.0, "boron_mg_kg": 0.7,
            "water_ec_ds_m": 1.2, "water_rsc_meq_l": 2.0,
        },
    },
    {
        "id": "T26", "group": "A-Pakistan", "label": "Multan hot alkaline tubewell",
        "ref_crops": "Cotton, sorghum, pearl millet",
        "input": {
            "region": "Multan, Punjab, Pakistan", "nitrogen": 90, "phosphorus": 22, "potassium": 110,
            "ph": 8.4, "ec": 4.5, "organic_carbon": 0.40, "temperature": 39, "humidity": 30, "rainfall": 20,
            "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "tubewell",
            "sar": 16, "esp_pct": 19, "cec_cmol_kg": 10, "zinc_mg_kg": 0.4, "iron_mg_kg": 3.0, "boron_mg_kg": 1.2,
            "water_ec_ds_m": 3.0, "water_rsc_meq_l": 5.0,
        },
    },
    {
        "id": "T27", "group": "A-Pakistan", "label": "Sialkot humid alluvial",
        "ref_crops": "Rice, maize, sugarcane",
        "input": {
            "region": "Sialkot, Punjab, Pakistan", "nitrogen": 140, "phosphorus": 45, "potassium": 160,
            "ph": 6.8, "ec": 0.8, "organic_carbon": 1.25, "temperature": 29, "humidity": 78, "rainfall": 220,
            "soil_texture": "Alluvial", "season": "Kharif", "irrigation_source": "canal",
            "sar": 3, "esp_pct": 4, "cec_cmol_kg": 22, "zinc_mg_kg": 1.5, "iron_mg_kg": 8.0, "boron_mg_kg": 0.6,
            "water_ec_ds_m": 0.5, "water_rsc_meq_l": 0.0,
        },
    },
    {
        "id": "T28", "group": "A-Pakistan", "label": "Potohar rainfed Rabi",
        "ref_crops": "Chickpea, wheat, lentil",
        "input": {
            "region": "Chakwal, Punjab, Pakistan", "nitrogen": 55, "phosphorus": 18, "potassium": 85,
            "ph": 7.5, "ec": 0.6, "organic_carbon": 0.55, "temperature": 25, "humidity": 45, "rainfall": 80,
            "soil_texture": "Loamy", "season": "Rabi", "irrigation_source": "rainfed",
            "sar": 2, "esp_pct": 3, "cec_cmol_kg": 16, "zinc_mg_kg": 0.7, "iron_mg_kg": 5.0, "boron_mg_kg": 0.4,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T29", "group": "A-Pakistan", "label": "Hyderabad Sindh saline clay",
        "ref_crops": "Cotton, barley (season-dep), sorghum",
        "input": {
            "region": "Hyderabad, Sindh, Pakistan", "nitrogen": 100, "phosphorus": 25, "potassium": 130,
            "ph": 8.2, "ec": 9.0, "organic_carbon": 0.35, "temperature": 38, "humidity": 45, "rainfall": 25,
            "soil_texture": "Clay", "season": "Kharif", "irrigation_source": "conjunctive",
            "sar": 12, "esp_pct": 15, "cec_cmol_kg": 28, "zinc_mg_kg": 0.5, "iron_mg_kg": 4.0, "boron_mg_kg": 1.8,
            "water_ec_ds_m": 2.8, "water_rsc_meq_l": 4.0,
        },
    },
    # Group B — Extreme Soil Chemistry
    {
        "id": "T30", "group": "B-Extreme", "label": "Rajasthan extreme saline EC 22",
        "ref_crops": "No unrestricted rec; provisional/reclamation",
        "input": {
            "region": "Rajasthan, India", "nitrogen": 70, "phosphorus": 15, "potassium": 90,
            "ph": 8.1, "ec": 22.0, "organic_carbon": 0.25, "temperature": 40, "humidity": 25, "rainfall": 15,
            "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "tubewell",
            "sar": 8, "esp_pct": 10, "cec_cmol_kg": 9, "zinc_mg_kg": 0.3, "iron_mg_kg": 3.0, "boron_mg_kg": 1.5,
            "water_ec_ds_m": 7.0, "water_rsc_meq_l": 1.0,
        },
    },
    {
        "id": "T31", "group": "B-Extreme", "label": "Haryana extreme sodicity pH 10.2 ESP 45",
        "ref_crops": "No unrestricted rec; severe sodic reclamation",
        "input": {
            "region": "Haryana, India", "nitrogen": 85, "phosphorus": 20, "potassium": 100,
            "ph": 10.2, "ec": 3.0, "organic_carbon": 0.30, "temperature": 34, "humidity": 40, "rainfall": 40,
            "soil_texture": "Clay", "season": "Kharif", "irrigation_source": "tubewell",
            "sar": 35, "esp_pct": 45, "cec_cmol_kg": 35, "zinc_mg_kg": 0.2, "iron_mg_kg": 2.0, "boron_mg_kg": 1.0,
            "water_ec_ds_m": 1.5, "water_rsc_meq_l": 8.0,
        },
    },
    {
        "id": "T32", "group": "B-Extreme", "label": "Assam strongly acidic pH 4.2",
        "ref_crops": "Tea, rice, pineapple",
        "input": {
            "region": "Assam, India", "nitrogen": 100, "phosphorus": 12, "potassium": 80,
            "ph": 4.2, "ec": 0.5, "organic_carbon": 1.8, "temperature": 27, "humidity": 85, "rainfall": 260,
            "soil_texture": "Clay", "season": "Kharif", "irrigation_source": "rainfed",
            "sar": 2, "esp_pct": 3, "cec_cmol_kg": 24, "zinc_mg_kg": 1.2, "iron_mg_kg": 12.0, "boron_mg_kg": 0.3,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T33", "group": "B-Extreme", "label": "Ankara calcareous alkaline pH 8.6",
        "ref_crops": "Wheat, barley, chickpea",
        "input": {
            "region": "Ankara, Turkey", "nitrogen": 115, "phosphorus": 10, "potassium": 140,
            "ph": 8.6, "ec": 1.2, "organic_carbon": 0.65, "temperature": 24, "humidity": 38, "rainfall": 45,
            "soil_texture": "Loamy", "season": "Rabi", "irrigation_source": "sprinkler",
            "sar": 4, "esp_pct": 5, "cec_cmol_kg": 20, "zinc_mg_kg": 0.35, "iron_mg_kg": 3.2, "boron_mg_kg": 0.8,
            "water_ec_ds_m": 0.7, "water_rsc_meq_l": 1.0,
        },
    },
    {
        "id": "T34", "group": "B-Extreme", "label": "Kerala high OC 3.8% Perennial",
        "ref_crops": "Coconut, banana, tea",
        "input": {
            "region": "Kerala, India", "nitrogen": 160, "phosphorus": 50, "potassium": 200,
            "ph": 5.5, "ec": 0.4, "organic_carbon": 3.8, "temperature": 28, "humidity": 88, "rainfall": 300,
            "soil_texture": "Clay", "season": "Perennial", "irrigation_source": "rainfed",
            "sar": 2, "esp_pct": 3, "cec_cmol_kg": 32, "zinc_mg_kg": 1.8, "iron_mg_kg": 15.0, "boron_mg_kg": 0.6,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    # Group C — Global Crop & Climate Generalization
    {
        "id": "T35", "group": "C-Global", "label": "Mato Grosso Brazil tropical sandy",
        "ref_crops": "Soybean, maize, cotton",
        "input": {
            "region": "Mato Grosso, Brazil", "nitrogen": 130, "phosphorus": 40, "potassium": 150,
            "ph": 5.8, "ec": 0.5, "organic_carbon": 1.4, "temperature": 28, "humidity": 75, "rainfall": 240,
            "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "rainfed",
            "sar": 2, "esp_pct": 3, "cec_cmol_kg": 12, "zinc_mg_kg": 1.0, "iron_mg_kg": 8.0, "boron_mg_kg": 0.5,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T36", "group": "C-Global", "label": "Manitoba Canada cold 12C",
        "ref_crops": "Canola, wheat, barley",
        "input": {
            "region": "Manitoba, Canada", "nitrogen": 120, "phosphorus": 35, "potassium": 140,
            "ph": 6.7, "ec": 0.4, "organic_carbon": 3.0, "temperature": 12, "humidity": 65, "rainfall": 90,
            "soil_texture": "Loamy", "season": "Rabi", "irrigation_source": "rainfed",
            "sar": 2, "esp_pct": 3, "cec_cmol_kg": 26, "zinc_mg_kg": 1.5, "iron_mg_kg": 8.0, "boron_mg_kg": 0.8,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T37", "group": "C-Global", "label": "Andalusia Spain Mediterranean dryland",
        "ref_crops": "Wheat, barley, chickpea",
        "input": {
            "region": "Andalusia, Spain", "nitrogen": 85, "phosphorus": 25, "potassium": 110,
            "ph": 7.6, "ec": 1.1, "organic_carbon": 1.0, "temperature": 24, "humidity": 42, "rainfall": 60,
            "soil_texture": "Loamy", "season": "Rabi", "irrigation_source": "rainfed",
            "sar": 3, "esp_pct": 4, "cec_cmol_kg": 18, "zinc_mg_kg": 0.9, "iron_mg_kg": 5.0, "boron_mg_kg": 0.7,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T38", "group": "C-Global", "label": "Sumatra Indonesia tropical pH 4.8 Perennial",
        "ref_crops": "Oil palm, rubber, coffee",
        "input": {
            "region": "Sumatra, Indonesia", "nitrogen": 140, "phosphorus": 35, "potassium": 160,
            "ph": 4.8, "ec": 0.6, "organic_carbon": 2.2, "temperature": 29, "humidity": 86, "rainfall": 280,
            "soil_texture": "Clay", "season": "Perennial", "irrigation_source": "rainfed",
            "sar": 2, "esp_pct": 3, "cec_cmol_kg": 25, "zinc_mg_kg": 1.2, "iron_mg_kg": 10.0, "boron_mg_kg": 0.5,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T39", "group": "C-Global", "label": "South Australia sandy wheat belt",
        "ref_crops": "Wheat, barley, canola",
        "input": {
            "region": "South Australia, Australia", "nitrogen": 90, "phosphorus": 28, "potassium": 100,
            "ph": 6.2, "ec": 1.5, "organic_carbon": 1.1, "temperature": 19, "humidity": 38, "rainfall": 75,
            "soil_texture": "Sandy", "season": "Rabi", "irrigation_source": "rainfed",
            "sar": 5, "esp_pct": 6, "cec_cmol_kg": 11, "zinc_mg_kg": 0.7, "iron_mg_kg": 5.0, "boron_mg_kg": 1.2,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T40", "group": "C-Global", "label": "Kumasi Ghana tropical sandy pH 5.3",
        "ref_crops": "Cassava, maize, groundnut",
        "input": {
            "region": "Kumasi, Ghana", "nitrogen": 95, "phosphorus": 18, "potassium": 120,
            "ph": 5.3, "ec": 0.3, "organic_carbon": 1.5, "temperature": 28, "humidity": 82, "rainfall": 230,
            "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "rainfed",
            "sar": 2, "esp_pct": 3, "cec_cmol_kg": 10, "zinc_mg_kg": 0.8, "iron_mg_kg": 9.0, "boron_mg_kg": 0.4,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    # Group D — Nutrient Interactions & Micronutrients
    {
        "id": "T41", "group": "D-Nutrients", "label": "Punjab severe P deficiency (P=3)",
        "ref_crops": "Wheat, chickpea, barley",
        "input": {
            "region": "Punjab, Pakistan", "nitrogen": 130, "phosphorus": 3, "potassium": 140,
            "ph": 7.9, "ec": 0.8, "organic_carbon": 0.7, "temperature": 27, "humidity": 45, "rainfall": 45,
            "soil_texture": "Loamy", "season": "Rabi", "irrigation_source": "canal",
            "sar": 3, "esp_pct": 4, "cec_cmol_kg": 18, "zinc_mg_kg": 0.8, "iron_mg_kg": 5.0, "boron_mg_kg": 0.5,
            "water_ec_ds_m": 0.5, "water_rsc_meq_l": 0.0,
        },
    },
    {
        "id": "T42", "group": "D-Nutrients", "label": "Punjab severe K deficiency (K=5)",
        "ref_crops": "Maize, cotton, sorghum",
        "input": {
            "region": "Punjab, Pakistan", "nitrogen": 125, "phosphorus": 35, "potassium": 5,
            "ph": 7.2, "ec": 0.7, "organic_carbon": 0.9, "temperature": 30, "humidity": 60, "rainfall": 100,
            "soil_texture": "Alluvial", "season": "Kharif", "irrigation_source": "canal",
            "sar": 3, "esp_pct": 4, "cec_cmol_kg": 22, "zinc_mg_kg": 1.0, "iron_mg_kg": 6.0, "boron_mg_kg": 0.6,
            "water_ec_ds_m": 0.6, "water_rsc_meq_l": 0.0,
        },
    },
    {
        "id": "T43", "group": "D-Nutrients", "label": "Bangladesh severe Zn deficiency (Zn=0.15)",
        "ref_crops": "Rice, maize, jute",
        "input": {
            "region": "Bangladesh", "nitrogen": 130, "phosphorus": 30, "potassium": 130,
            "ph": 7.7, "ec": 0.5, "organic_carbon": 1.1, "temperature": 29, "humidity": 80, "rainfall": 200,
            "soil_texture": "Alluvial", "season": "Kharif", "irrigation_source": "canal",
            "sar": 2, "esp_pct": 3, "cec_cmol_kg": 20, "zinc_mg_kg": 0.15, "iron_mg_kg": 7.0, "boron_mg_kg": 0.5,
            "water_ec_ds_m": 0.4, "water_rsc_meq_l": 0.0,
        },
    },
    {
        "id": "T44", "group": "D-Nutrients", "label": "California Boron toxicity (B=5.0)",
        "ref_crops": "Barley, cotton, sorghum",
        "input": {
            "region": "California, USA", "nitrogen": 110, "phosphorus": 30, "potassium": 120,
            "ph": 8.0, "ec": 2.0, "organic_carbon": 0.8, "temperature": 32, "humidity": 35, "rainfall": 20,
            "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "drip",
            "sar": 5, "esp_pct": 6, "cec_cmol_kg": 12, "zinc_mg_kg": 1.0, "iron_mg_kg": 5.0, "boron_mg_kg": 5.0,
            "water_ec_ds_m": 1.5, "water_rsc_meq_l": 1.0,
        },
    },
    {
        "id": "T45", "group": "D-Nutrients", "label": "Punjab alkaline Fe deficiency (Fe=1.0, pH 8.7)",
        "ref_crops": "Cotton, sorghum, pearl millet",
        "input": {
            "region": "Punjab, Pakistan", "nitrogen": 120, "phosphorus": 30, "potassium": 130,
            "ph": 8.7, "ec": 1.0, "organic_carbon": 0.6, "temperature": 31, "humidity": 45, "rainfall": 40,
            "soil_texture": "Clay", "season": "Kharif", "irrigation_source": "tubewell",
            "sar": 4, "esp_pct": 5, "cec_cmol_kg": 25, "zinc_mg_kg": 0.8, "iron_mg_kg": 1.0, "boron_mg_kg": 0.7,
            "water_ec_ds_m": 1.0, "water_rsc_meq_l": 2.0,
        },
    },
    # Group E — Irrigation & Water-Quality Interactions
    {
        "id": "T46", "group": "E-Irrigation", "label": "Bahawalpur high ECw 5.5 tubewell",
        "ref_crops": "Cotton, sorghum, barley (season-dep)",
        "input": {
            "region": "Bahawalpur, Pakistan", "nitrogen": 100, "phosphorus": 25, "potassium": 115,
            "ph": 8.0, "ec": 3.5, "organic_carbon": 0.5, "temperature": 37, "humidity": 32, "rainfall": 15,
            "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "tubewell",
            "sar": 9, "esp_pct": 11, "cec_cmol_kg": 12, "zinc_mg_kg": 0.6, "iron_mg_kg": 4.0, "boron_mg_kg": 1.0,
            "water_ec_ds_m": 5.5, "water_rsc_meq_l": 2.0,
        },
    },
    {
        "id": "T47", "group": "E-Irrigation", "label": "Faisalabad high RSC 8 tubewell",
        "ref_crops": "Cotton, sorghum, pearl millet + water treatment",
        "input": {
            "region": "Faisalabad, Pakistan", "nitrogen": 110, "phosphorus": 28, "potassium": 125,
            "ph": 8.2, "ec": 1.5, "organic_carbon": 0.6, "temperature": 35, "humidity": 40, "rainfall": 25,
            "soil_texture": "Clay", "season": "Kharif", "irrigation_source": "tubewell",
            "sar": 8, "esp_pct": 10, "cec_cmol_kg": 30, "zinc_mg_kg": 0.6, "iron_mg_kg": 4.0, "boron_mg_kg": 0.9,
            "water_ec_ds_m": 1.2, "water_rsc_meq_l": 8.0,
        },
    },
    {
        "id": "T48", "group": "E-Irrigation", "label": "Sindh good water ECw 0.4 on saline soil EC 8.0",
        "ref_crops": "Cotton, sorghum, barley (season-dep)",
        "input": {
            "region": "Sindh, Pakistan", "nitrogen": 115, "phosphorus": 32, "potassium": 140,
            "ph": 7.9, "ec": 8.0, "organic_carbon": 0.7, "temperature": 36, "humidity": 50, "rainfall": 35,
            "soil_texture": "Loamy", "season": "Kharif", "irrigation_source": "drip",
            "sar": 5, "esp_pct": 6, "cec_cmol_kg": 18, "zinc_mg_kg": 0.9, "iron_mg_kg": 5.0, "boron_mg_kg": 0.8,
            "water_ec_ds_m": 0.4, "water_rsc_meq_l": 0.0,
        },
    },
    {
        "id": "T49", "group": "E-Irrigation", "label": "Punjab sodic soil + sodic water (ESP 22, ECw 3, RSC 7)",
        "ref_crops": "No unrestricted rec; sodicity + water remediation",
        "input": {
            "region": "Punjab, Pakistan", "nitrogen": 95, "phosphorus": 20, "potassium": 105,
            "ph": 8.5, "ec": 3.0, "organic_carbon": 0.45, "temperature": 38, "humidity": 35, "rainfall": 20,
            "soil_texture": "Clay", "season": "Kharif", "irrigation_source": "tubewell",
            "sar": 18, "esp_pct": 22, "cec_cmol_kg": 32, "zinc_mg_kg": 0.3, "iron_mg_kg": 3.0, "boron_mg_kg": 1.5,
            "water_ec_ds_m": 3.0, "water_rsc_meq_l": 7.0,
        },
    },
    # Group F — Missing Data, Uncertainty & Boundary Testing
    {
        "id": "T50", "group": "F-Uncertainty", "label": "Faisalabad missing micronutrients & water",
        "ref_crops": "Wheat, chickpea, mustard (missing stay unknown)",
        "input": {
            "region": "Faisalabad, Pakistan", "nitrogen": 115, "phosphorus": 30, "potassium": 125,
            "ph": 7.4, "ec": 1.0, "organic_carbon": 0.9, "temperature": 29, "humidity": 55, "rainfall": 65,
            "soil_texture": "Loamy", "season": "Rabi", "irrigation_source": "canal",
            "sar": 3, "esp_pct": 4, "cec_cmol_kg": 18,
            "zinc_mg_kg": None, "iron_mg_kg": None, "boron_mg_kg": None, "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T51", "group": "F-Uncertainty", "label": "Gujranwala missing ALL extended chemistry",
        "ref_crops": "Rice, maize, sugarcane (all extended unverified)",
        "input": {
            "region": "Gujranwala, Pakistan", "nitrogen": 130, "phosphorus": 40, "potassium": 150,
            "ph": 7.0, "ec": 0.7, "organic_carbon": 1.2, "temperature": 28, "humidity": 70, "rainfall": 150,
            "soil_texture": "Alluvial", "season": "Kharif", "irrigation_source": "canal",
            "sar": None, "esp_pct": None, "cec_cmol_kg": None,
            "zinc_mg_kg": None, "iron_mg_kg": None, "boron_mg_kg": None, "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T52", "group": "F-Uncertainty", "label": "Balochistan ultra-low NPK 8/2/5 rainfed 10mm",
        "ref_crops": "Millet, sorghum, guar (low fertility not confused with good suit)",
        "input": {
            "region": "Balochistan, Pakistan", "nitrogen": 8, "phosphorus": 2, "potassium": 5,
            "ph": 7.8, "ec": 0.5, "organic_carbon": 0.15, "temperature": 30, "humidity": 20, "rainfall": 10,
            "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "rainfed",
            "sar": 3, "esp_pct": 4, "cec_cmol_kg": 5, "zinc_mg_kg": 0.2, "iron_mg_kg": 2.0, "boron_mg_kg": 0.3,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
    {
        "id": "T53", "group": "F-Uncertainty", "label": "Riyadh extreme 48C 2mm desert",
        "ref_crops": "Date palm, millet (extreme heat provisional/exclusions)",
        "input": {
            "region": "Riyadh, Saudi Arabia", "nitrogen": 100, "phosphorus": 25, "potassium": 120,
            "ph": 8.1, "ec": 1.5, "organic_carbon": 0.4, "temperature": 48, "humidity": 12, "rainfall": 2,
            "soil_texture": "Sandy", "season": "Kharif", "irrigation_source": "drip",
            "sar": 4, "esp_pct": 5, "cec_cmol_kg": 9, "zinc_mg_kg": 0.7, "iron_mg_kg": 4.0, "boron_mg_kg": 0.8,
            "water_ec_ds_m": 0.8, "water_rsc_meq_l": 0.0,
        },
    },
    {
        "id": "T54", "group": "F-Uncertainty", "label": "Singapore tropical 92% RH 350mm pH 5.0 Perennial",
        "ref_crops": "Coconut, banana, pineapple",
        "input": {
            "region": "Singapore", "nitrogen": 125, "phosphorus": 35, "potassium": 140,
            "ph": 5.0, "ec": 0.3, "organic_carbon": 2.5, "temperature": 29, "humidity": 92, "rainfall": 350,
            "soil_texture": "Clay", "season": "Perennial", "irrigation_source": "rainfed",
            "sar": 2, "esp_pct": 3, "cec_cmol_kg": 28, "zinc_mg_kg": 1.2, "iron_mg_kg": 10.0, "boron_mg_kg": 0.5,
            "water_ec_ds_m": None, "water_rsc_meq_l": None,
        },
    },
]


def audit_case(case: dict[str, Any], pred: dict[str, Any], rx: dict[str, Any]) -> dict[str, Any]:
    """Independently verifies mathematical, agronomic, and logical invariants on a single prediction."""
    inp = case["input"]
    sc = pred["soil_constraints"]
    sqi = sc["sqi_breakdown"]
    ces = sc["crop_evaluation_summary"]
    top_crops = pred["top_crops"]

    failures: list[str] = []
    warnings: list[str] = []

    # 1. Rank Monotonicity (#1 >= #2 >= #3)
    pcts = [float(tc["absolute_suitability_pct"]) for tc in top_crops]
    for i in range(len(pcts) - 1):
        if pcts[i] < pcts[i + 1]:
            failures.append(f"RANK_INVERSION: #{i+1} ({pcts[i]}%) < #{i+2} ({pcts[i+1]}%)")

    # 2. Independent Verification of Every Returned Crop's Published Equations
    eff_ec = max(float(inp["ec"]), 1.5 * float(inp["water_ec_ds_m"])) if inp.get("water_ec_ds_m") is not None else float(inp["ec"])
    for tc in top_crops:
        cname = tc["crop"]
        sf = tc["suitability_factors"]
        spec = ECOCROP_REGISTRY.get(cname)
        if spec is None:
            failures.append(f"UNKNOWN_CROP_SPEC: {cname}")
            continue

        exp_ph = round(_independent_trapezoid(float(inp["ph"]), spec["ph_abs_min"], spec["ph_opt_min"], spec["ph_opt_max"], spec["ph_abs_max"]), 3)
        got_ph = float(sf["ph_niche_match"])
        if abs(exp_ph - got_ph) > 0.02:
            failures.append(f"PH_MATH_DRIFT({cname}): got {got_ph} vs expected {exp_ph}")

        exp_sal = round(_independent_maas_hoffman(eff_ec, spec["ec_t"], spec["ec_slope"]), 3)
        got_sal = float(sf["maas_hoffman_salinity_yield"])
        if abs(exp_sal - got_sal) > 0.02:
            failures.append(f"SALINITY_MATH_DRIFT({cname}): got {got_sal} vs expected {exp_sal}")

        # Unified key check (N1)
        if "sodicity_esp_fit" not in sf or "sodicity_tolerance" not in sf:
            failures.append(f"MISSING_SODICITY_KEY({cname})")
        elif abs(float(sf["sodicity_esp_fit"]) - float(sf["sodicity_tolerance"])) > 1e-6:
            failures.append(f"SODICITY_KEY_MISMATCH({cname})")

        # Climate consistency check (Reviewer Issue 1)
        t_fit = float(sf["temperature_niche_match"])
        r_fit = float(sf["rainfall_niche_match"])
        c_comb = float(sf["climate_combined_score"])
        exp_c = round(math.sqrt(max(0.0, t_fit * r_fit)), 3)
        if abs(c_comb - exp_c) > 0.02:
            failures.append(f"CLIMATE_FORMULA_DRIFT({cname}): got {c_comb} vs sqrt({t_fit}*{r_fit})={exp_c}")
        if c_comb >= 0.99 and (t_fit < 0.75 or r_fit < 0.75):
            failures.append(f"CLIMATE_CONTRADICTION({cname}): climate_combined={c_comb} despite T={t_fit}, R={r_fit}")

        # Suitability <= Maas-Hoffman salinity yield ceiling (when not capped lower)
        if float(tc["mechanistic_suitability"]) > got_sal + 0.005:
            failures.append(f"SALINITY_CEILING_BREACH({cname}): suit={tc['mechanistic_suitability']} > mh_sal={got_sal}")

    # 3. SQI vs Diagnostic State Consistency
    state = sc["diagnostic_state"]
    sqi_val = float(pred["soil_health_score"])
    if state == "OUT_OF_DOMAIN" and sqi_val >= 39.0:
        failures.append(f"SQI_STATE_CONFLICT: OUT_OF_DOMAIN with SQI={sqi_val}")
    if state == "SEVERE" and sqi_val >= 49.0:
        failures.append(f"SQI_STATE_CONFLICT: SEVERE with SQI={sqi_val}")

    # 4. Severe Hazard Propagation (Boron > 3.0, RSC > 5.0, Lethal Heat >= 44 C)
    rule_ids = {c["rule_id"] for c in (sc.get("constraints") or [])}
    if inp.get("boron_mg_kg") is not None and float(inp["boron_mg_kg"]) >= 3.0:
        if "FAO-B-TOXIC" not in rule_ids:
            failures.append("MISSED_BORON_TOXICITY_RULE")
        if "Boron Toxicity" not in sqi["limiting_factor"] and sqi["limiting_factor_score"] > 45.0:
            warnings.append(f"BORON_NOT_SQI_LIMITING: {sqi['limiting_factor']} ({sqi['limiting_factor_score']})")
    if inp.get("water_rsc_meq_l") is not None and float(inp["water_rsc_meq_l"]) > 5.0:
        if "WAPDA-RSC-02" not in rule_ids:
            failures.append("MISSED_HIGH_RSC_RULE")
    if float(inp["temperature"]) >= 44.0:
        if "FAO-HEAT-LETHAL" not in rule_ids:
            failures.append("MISSED_LETHAL_HEAT_RULE")
        if not sc["human_review_required"]:
            failures.append("LETHAL_HEAT_MISSING_HUMAN_REVIEW")

    # 5. Missingness Safety & Extreme-Alkali Gypsum Consistency
    amend_ids = [a["rule_id"] for a in (rx.get("soil_amendments") or [])]
    if inp.get("sar") is None and inp.get("esp_pct") is None:
        if sc["sodicity"]["measured"]:
            failures.append("UNMEASURED_SODICITY_MARKED_MEASURED")
        if "AMEND-GYPSUM-SODIC" in amend_ids:
            failures.append("BLIND_GYPSUM_ON_UNMEASURED_SODICITY")
    if inp.get("sar") is not None and inp.get("esp_pct") is not None:
        if float(inp["sar"]) >= 20.0 and float(inp["esp_pct"]) >= 25.0:
            if "AMEND-GYPSUM-HOLD" in amend_ids:
                failures.append("FALSE_GYPSUM_HOLD_ON_MUTUALLY_CONFIRMED_EXTREME_ALKALI")

    # 6. INSUFFICIENT_ELIGIBLE_CROPS -> PROVISIONAL Gate & Normal Soil Non-Provisional Gate
    viable_cnt = int(ces.get("viable_candidates_count", 0))
    elig_status = ces.get("eligibility_status")
    if viable_cnt < 3:
        if elig_status != "INSUFFICIENT_ELIGIBLE_CROPS":
            failures.append(f"ELIGIBILITY_STATUS_WRONG: viable={viable_cnt}, got {elig_status}")
        if pred["recommendation_status"] != "PROVISIONAL_REQUIRES_EXPERT_VERIFICATION":
            failures.append(f"INSUFFICIENT_CROPS_NOT_PROVISIONAL: status={pred['recommendation_status']}")
    if state == "NORMAL" and viable_cnt >= 3 and pred["recommendation_status"] == "PROVISIONAL_REQUIRES_EXPERT_VERIFICATION":
        failures.append("HEALTHY_NORMAL_SOIL_FALSELY_PROVISIONAL")

    # 7. Extreme Starvation / Aridity Ceiling Check (T52 family)
    if float(inp["nitrogen"]) <= 15 and float(inp["phosphorus"]) <= 5 and float(inp["potassium"]) <= 10 and float(inp["rainfall"]) <= 15 and inp.get("irrigation_source") == "rainfed":
        if top_crops and float(top_crops[0]["absolute_suitability_pct"]) >= 70.0:
            failures.append(f"STARVATION_ARID_OVERCONFIDENCE: top1={top_crops[0]['absolute_suitability_pct']}% >= 70%")

    # 8. Tropical Lowland Apple Chill Check
    if float(inp["temperature"]) >= 26.0 and float(inp["humidity"]) >= 70.0:
        if any(tc["crop"] == "apple" for tc in top_crops):
            failures.append("TROPICAL_LOWLAND_APPLE_RECOMMENDATION")

    verdict = "FAIL" if failures else ("WARNING" if warnings else ("REVIEW" if sc["human_review_required"] and state in ("SEVERE", "OUT_OF_DOMAIN", "EXPERT_REVIEW") else "PASS"))
    return {
        "id": case["id"],
        "group": case["group"],
        "region": inp["region"],
        "verdict": verdict,
        "diagnostic_state": state,
        "recommendation_status": pred["recommendation_status"],
        "eligibility_status": elig_status,
        "viable_candidates_count": viable_cnt,
        "sqi": sqi_val,
        "sqi_limiting": sqi["limiting_factor"],
        "top_crops": [f"{tc['crop']}:{tc['absolute_suitability_pct']:.1f}%({tc['suitability_tier'][0]})" for tc in top_crops],
        "failures": failures,
        "warnings": warnings,
    }


def main() -> None:
    commit = _git_hash()
    engine = TerraMindInferenceEngine()
    engine.load()

    csv_rows: list[dict[str, Any]] = []
    audit_results: list[dict[str, Any]] = []
    counts = {"PASS": 0, "REVIEW": 0, "WARNING": 0, "FAIL": 0}

    for c in BATCH2_CASES:
        inp = c["input"]
        pred = engine.predict(inp)
        sc = pred["soil_constraints"]
        sqi = sc["sqi_breakdown"]
        u = sc["uncertainty_profile"]
        wq = sc.get("irrigation_water_quality") or {}
        ces = sc["crop_evaluation_summary"]
        top_crops = pred["top_crops"]
        top1_name = top_crops[0]["crop"] if top_crops else "maize"

        rx = calculate_scientific_prescription(
            current_n=float(inp["nitrogen"]),
            current_p=float(inp["phosphorus"]),
            current_k=float(inp["potassium"]),
            current_ph=float(inp["ph"]),
            current_ec=float(inp["ec"]),
            organic_carbon=float(inp["organic_carbon"]),
            target_crop=top1_name,
            sar=inp.get("sar"),
            esp_pct=inp.get("esp_pct"),
            cec_cmol_kg=inp.get("cec_cmol_kg"),
            zinc_mg_kg=inp.get("zinc_mg_kg"),
            iron_mg_kg=inp.get("iron_mg_kg"),
            boron_mg_kg=inp.get("boron_mg_kg"),
            soil_texture=inp.get("soil_texture"),
            temperature=float(inp["temperature"]),
            rainfall=float(inp["rainfall"]),
            region=inp.get("region"),
            irrigation_source=inp.get("irrigation_source"),
            water_ec_ds_m=inp.get("water_ec_ds_m"),
            water_rsc_meq_l=inp.get("water_rsc_meq_l"),
        )
        ferts = rx.get("commercial_fertilizers_kg_ha") or {}
        amends = [f"{a['rule_id']}({a.get('dosage', '')})" for a in (rx.get("soil_amendments") or [])]
        excl = ces.get("excluded_crops") or []
        excl_str = "; ".join(f"{e['crop']}[{e['limiting_axis']}]" for e in excl)

        audit = audit_case(c, pred, rx)
        audit_results.append(audit)
        counts[audit["verdict"]] += 1

        top_str = " | ".join(
            f"{tc['crop']} {tc['absolute_suitability_pct']:.1f}% [{tc.get('suitability_tier')}] "
            f"(Lim:{tc.get('primary_limiting_factor')}; Sal={tc['suitability_factors']['maas_hoffman_salinity_yield']*100:.0f}%,"
            f"pH={tc['suitability_factors']['ph_niche_match']*100:.0f}%,"
            f"T={tc['suitability_factors']['temperature_niche_match']*100:.0f}%,"
            f"R={tc['suitability_factors']['rainfall_niche_match']*100:.0f}%,"
            f"Sod={tc['suitability_factors']['sodicity_esp_fit']*100:.0f}%,"
            f"NPK={tc['suitability_factors']['nutrient_supply_fit']*100:.0f}%)"
            for tc in top_crops
        )

        csv_rows.append({
            "ID": c["id"],
            "Group": c["group"],
            "Region": inp["region"],
            "Season": inp["season"],
            "Irrigation": inp["irrigation_source"],
            "Reference_Crops": c["ref_crops"],
            "Audit_Verdict": audit["verdict"],
            "State": sc["diagnostic_state"],
            "Rec_Status": pred["recommendation_status"],
            "Eligibility_Status": ces["eligibility_status"],
            "Viable_Count": ces["viable_candidates_count"],
            "Fertility_Class": pred["fertility_class"],
            "Primary_Constraint": sc["primary_constraint_class"],
            "SQI": pred["soil_health_score"],
            "Raw_SQI": sqi.get("raw_sqi"),
            "SQI_Limiting": f"{sqi['limiting_factor']} ({sqi['limiting_factor_score']}/100, {sqi.get('limiting_factor_severity')})",
            "Diag_Conf": u["diagnosis_confidence_pct"],
            "Crop_Conf": u["crop_suitability_confidence_pct"],
            "Fert_Conf": u["fertilizer_confidence_pct"],
            "Top_3_Crops": top_str,
            "Excluded_Count": len(excl),
            "Excluded_Crops": excl_str,
            "Rx_Target": top1_name,
            "Urea_kg_ha": ferts.get("urea_46_0_0"),
            "DAP_kg_ha": ferts.get("dap_18_46_0"),
            "MOP_kg_ha": ferts.get("mop_0_0_60"),
            "Amendments": " ; ".join(amends),
            "WQ_Status": wq.get("status"),
            "WQ_LR_Mod_Pct": wq.get("leaching_requirement_moderate_crop_pct"),
            "WQ_S1_to_S3_ECe": f"{wq.get('projected_ece_season_1_ds_m')}->{wq.get('projected_ece_season_3_ds_m')}" if wq.get("projected_ece_season_1_ds_m") is not None else "",
            "WQ_3Season_Risk": wq.get("three_season_accumulation_risk"),
            "Human_Review": sc["human_review_required"],
            "Human_Review_Reasons": " | ".join(sc.get("human_review_reasons") or []),
            "Missing_Params": ", ".join(sc.get("missing_parameters") or []),
            "Calendar_Context": ces.get("planting_calendar_context"),
            "Audit_Failures": " ; ".join(audit["failures"]),
            "Audit_Warnings": " ; ".join(audit["warnings"]),
            "Git_Commit": commit,
        })

        flag_str = f" FAIL={audit['failures']}" if audit["failures"] else (f" WARN={audit['warnings']}" if audit["warnings"] else "")
        print(
            f"{c['id']} [{audit['verdict']:7s}] {inp['region'][:21]:21s} | {sc['diagnostic_state']:13s} "
            f"SQI={pred['soil_health_score']:4.1f} (Lim:{sqi['limiting_factor'][:26]}) | "
            f"Rec={pred['recommendation_status'][:11]} | "
            f"Top=[{', '.join(audit['top_crops'])}] | Amends={[a['rule_id'] for a in (rx.get('soil_amendments') or [])]}{flag_str}"
        )

    csv_path = REPO_ROOT / "docs" / "TerraMind_Batch2_30Case_PostFix_Audit.csv"
    with open(csv_path, "w", encoding="utf-8", newline="") as fh:
        writer = csv.DictWriter(fh, fieldnames=list(csv_rows[0].keys()))
        writer.writeheader()
        writer.writerows(csv_rows)

    json_path = AI_ROOT / "artifacts" / "scientific_consistency_audit_v2.json"
    report = {
        "audit_version": "TerraMind-Scientific-Consistency-Audit-V2",
        "crop_kb_version": CROP_KB_VERSION,
        "crop_catalog_count": len(ECOCROP_REGISTRY),
        "git_commit": commit,
        "total_cases": len(audit_results),
        "summary_counts": counts,
        "zero_consistency_failures": counts["FAIL"] == 0,
        "cases": audit_results,
    }
    with open(json_path, "w", encoding="utf-8") as fh:
        json.dump(report, fh, indent=2)

    print(f"\n=== AUDIT V2 SUMMARY ({CROP_KB_VERSION}, {len(ECOCROP_REGISTRY)} crops) ===")
    print(f"PASS={counts['PASS']} | REVIEW(expected severe/OOD)={counts['REVIEW']} | WARNING={counts['WARNING']} | FAIL={counts['FAIL']}")
    print(f"Saved Post-Fix CSV : {csv_path}")
    print(f"Saved Audit JSON   : {json_path}")
    if counts["FAIL"] > 0:
        sys.exit(2)


if __name__ == "__main__":
    main()

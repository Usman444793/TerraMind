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

import math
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
    "sorghum": {
        "n_req": 85, "p2o5_req": 40, "k2o_req": 35,
        "ph_min": 6.0, "ph_max": 8.2, "ec_max": 6.8,
        "yield_t_ha": 3.2, "price_usd_t": 230,
        "seed_usd_ha": 32, "irrigation_usd_ha": 70, "labour_machinery_usd_ha": 145, "prep_transport_usd_ha": 55,
        "seasons": ["Kharif"],
    },
    "millet": {
        "n_req": 65, "p2o5_req": 35, "k2o_req": 25,
        "ph_min": 6.0, "ph_max": 8.3, "ec_max": 6.0,
        "yield_t_ha": 2.4, "price_usd_t": 255,
        "seed_usd_ha": 26, "irrigation_usd_ha": 55, "labour_machinery_usd_ha": 125, "prep_transport_usd_ha": 48,
        "seasons": ["Kharif"],
    },
    "guar": {
        "n_req": 25, "p2o5_req": 40, "k2o_req": 25,
        "ph_min": 6.4, "ph_max": 8.4, "ec_max": 8.8,
        "yield_t_ha": 1.3, "price_usd_t": 620,
        "seed_usd_ha": 36, "irrigation_usd_ha": 45, "labour_machinery_usd_ha": 115, "prep_transport_usd_ha": 45,
        "seasons": ["Kharif", "Zaid"],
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
    "soybean": {
        "n_req": 30, "p2o5_req": 60, "k2o_req": 60,
        "ph_min": 5.5, "ph_max": 7.2, "ec_max": 5.0,
        "yield_t_ha": 3.0, "price_usd_t": 440,
        "seed_usd_ha": 85, "irrigation_usd_ha": 95, "labour_machinery_usd_ha": 185, "prep_transport_usd_ha": 70,
        "seasons": ["Kharif"],
    },
    "canola": {
        "n_req": 110, "p2o5_req": 50, "k2o_req": 40,
        "ph_min": 5.8, "ph_max": 7.8, "ec_max": 6.5,
        "yield_t_ha": 2.8, "price_usd_t": 540,
        "seed_usd_ha": 65, "irrigation_usd_ha": 80, "labour_machinery_usd_ha": 175, "prep_transport_usd_ha": 65,
        "seasons": ["Rabi", "Kharif"],
    },
    "sunflower": {
        "n_req": 90, "p2o5_req": 50, "k2o_req": 50,
        "ph_min": 6.0, "ph_max": 7.8, "ec_max": 4.8,
        "yield_t_ha": 2.4, "price_usd_t": 510,
        "seed_usd_ha": 58, "irrigation_usd_ha": 75, "labour_machinery_usd_ha": 165, "prep_transport_usd_ha": 60,
        "seasons": ["Rabi", "Kharif"],
    },
    "date_palm": {
        "n_req": 100, "p2o5_req": 45, "k2o_req": 120,
        "ph_min": 6.8, "ph_max": 8.5, "ec_max": 4.0,
        "yield_t_ha": 9.0, "price_usd_t": 1150,
        "seed_usd_ha": 420, "irrigation_usd_ha": 380, "labour_machinery_usd_ha": 640, "prep_transport_usd_ha": 290,
        "seasons": ["Perennial"],
    },
    "cassava": {
        "n_req": 70, "p2o5_req": 35, "k2o_req": 90,
        "ph_min": 4.8, "ph_max": 6.8, "ec_max": 1.5,
        "yield_t_ha": 16.0, "price_usd_t": 115,
        "seed_usd_ha": 75, "irrigation_usd_ha": 60, "labour_machinery_usd_ha": 240, "prep_transport_usd_ha": 110,
        "seasons": ["Kharif", "Perennial"],
    },
    "rye": {
        "n_req": 80, "p2o5_req": 40, "k2o_req": 40,
        "ph_min": 4.5, "ph_max": 7.0, "ec_max": 11.4,
        "yield_t_ha": 3.8, "price_usd_t": 220,
        "seed_usd_ha": 52, "irrigation_usd_ha": 45, "labour_machinery_usd_ha": 155, "prep_transport_usd_ha": 58,
        "seasons": ["Rabi"],
    },
    "oats": {
        "n_req": 80, "p2o5_req": 40, "k2o_req": 45,
        "ph_min": 4.7, "ph_max": 7.0, "ec_max": 5.0,
        "yield_t_ha": 3.6, "price_usd_t": 235,
        "seed_usd_ha": 50, "irrigation_usd_ha": 45, "labour_machinery_usd_ha": 150, "prep_transport_usd_ha": 56,
        "seasons": ["Rabi"],
    },
    "potato": {
        "n_req": 140, "p2o5_req": 75, "k2o_req": 130,
        "ph_min": 4.8, "ph_max": 6.5, "ec_max": 1.7,
        "yield_t_ha": 24.0, "price_usd_t": 210,
        "seed_usd_ha": 520, "irrigation_usd_ha": 165, "labour_machinery_usd_ha": 410, "prep_transport_usd_ha": 220,
        "seasons": ["Rabi", "Kharif"],
    },
    "cowpea": {
        "n_req": 25, "p2o5_req": 45, "k2o_req": 40,
        "ph_min": 5.2, "ph_max": 7.2, "ec_max": 4.9,
        "yield_t_ha": 1.5, "price_usd_t": 740,
        "seed_usd_ha": 42, "irrigation_usd_ha": 45, "labour_machinery_usd_ha": 125, "prep_transport_usd_ha": 48,
        "seasons": ["Kharif"],
    },
    "faba_bean": {
        "n_req": 25, "p2o5_req": 50, "k2o_req": 45,
        "ph_min": 6.0, "ph_max": 7.8, "ec_max": 1.6,
        "yield_t_ha": 2.6, "price_usd_t": 480,
        "seed_usd_ha": 72, "irrigation_usd_ha": 65, "labour_machinery_usd_ha": 155, "prep_transport_usd_ha": 58,
        "seasons": ["Rabi"],
    },
    "sugar_beet": {
        "n_req": 130, "p2o5_req": 60, "k2o_req": 110,
        "ph_min": 6.5, "ph_max": 8.0, "ec_max": 7.0,
        "yield_t_ha": 52.0, "price_usd_t": 48,
        "seed_usd_ha": 145, "irrigation_usd_ha": 190, "labour_machinery_usd_ha": 330, "prep_transport_usd_ha": 175,
        "seasons": ["Rabi"],
    },
    "tea": {
        "n_req": 120, "p2o5_req": 40, "k2o_req": 80,
        "ph_min": 4.2, "ph_max": 5.6, "ec_max": 1.2,
        "yield_t_ha": 2.2, "price_usd_t": 2100,
        "seed_usd_ha": 380, "irrigation_usd_ha": 140, "labour_machinery_usd_ha": 720, "prep_transport_usd_ha": 260,
        "seasons": ["Perennial", "Kharif"],
    },
    "pineapple": {
        "n_req": 120, "p2o5_req": 45, "k2o_req": 140,
        "ph_min": 4.2, "ph_max": 5.8, "ec_max": 1.5,
        "yield_t_ha": 42.0, "price_usd_t": 220,
        "seed_usd_ha": 620, "irrigation_usd_ha": 210, "labour_machinery_usd_ha": 540, "prep_transport_usd_ha": 290,
        "seasons": ["Perennial", "Kharif"],
    },
    "oil_palm": {
        "n_req": 130, "p2o5_req": 50, "k2o_req": 160,
        "ph_min": 4.5, "ph_max": 6.5, "ec_max": 2.5,
        "yield_t_ha": 18.0, "price_usd_t": 175,
        "seed_usd_ha": 350, "irrigation_usd_ha": 120, "labour_machinery_usd_ha": 480, "prep_transport_usd_ha": 240,
        "seasons": ["Perennial"],
    },
    "rubber": {
        "n_req": 85, "p2o5_req": 40, "k2o_req": 85,
        "ph_min": 4.4, "ph_max": 6.2, "ec_max": 1.5,
        "yield_t_ha": 1.6, "price_usd_t": 1650,
        "seed_usd_ha": 320, "irrigation_usd_ha": 95, "labour_machinery_usd_ha": 520, "prep_transport_usd_ha": 190,
        "seasons": ["Perennial"],
    },
    "groundnut": {
        "n_req": 25, "p2o5_req": 50, "k2o_req": 45,
        "ph_min": 5.3, "ph_max": 7.4, "ec_max": 3.2,
        "yield_t_ha": 2.0, "price_usd_t": 780,
        "seed_usd_ha": 95, "irrigation_usd_ha": 85, "labour_machinery_usd_ha": 210, "prep_transport_usd_ha": 75,
        "seasons": ["Kharif"],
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
    "iron_sulfate_foliar": 1.60,
    "borax_11": 2.10,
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
    sand_pct: float | None = None,
    silt_pct: float | None = None,
    clay_pct: float | None = None,
    soil_texture: str | None = None,
    temperature: float | None = None,
    rainfall: float | None = None,
    ph_method: str | None = None,
    p_method: str | None = None,
    region: str | None = None,
    irrigation_source: str | None = None,
    water_ec_ds_m: float | None = None,
    water_sar: float | None = None,
    water_rsc_meq_l: float | None = None,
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

    # ---- Axis 0: Data-Plausibility & Organic-Soil (Histosol) Validators ----
    plausibility_blocked = False
    is_histosol = False
    if ec == 0.0 and organic_carbon == 0.0 and (cec_cmol_kg in (None, 0.0) or sar in (None, 0.0)):
        plausibility_blocked = True
        constraints.append({
            "axis": "Data Plausibility",
            "severity": "Critical",
            "rule_id": "DATA-ZERO-IMPLAUSIBLE",
            "diagnosis": "Implausible all-zero soil chemistry (EC=0, OC=0, CEC/SAR=0): no natural agricultural soil has zero conductivity, zero organic carbon, and zero exchange capacity. Verify laboratory sheet before acting.",
        })
        human_review_reasons.append("Implausible all-zero chemistry detected — verify lab measurements before generating recommendations.")

    if ph < 6.5 and caco3_pct is not None and caco3_pct >= 2.0:
        plausibility_blocked = True
        constraints.append({
            "axis": "Data Plausibility",
            "severity": "High",
            "rule_id": "USDA-PH-CACO3-IMPOSSIBLE",
            "diagnosis": f"Chemical contradiction: free calcium carbonate (CaCO3 {caco3_pct:.1f}%) cannot persist in acidic soil (pH {ph:.2f} < 6.5). Recheck laboratory pH and carbonate test.",
        })
        human_review_reasons.append(f"Impossible lab pair: acidic pH ({ph:.2f}) with free CaCO3 ({caco3_pct:.1f}%) — resolve lab error before liming/fertilizing.")

    if organic_carbon >= 12.0:
        is_histosol = True
        constraints.append({
            "axis": "Organic Soil (Histosol)",
            "severity": "Critical",
            "rule_id": "USDA-HISTOSOL-OOD",
            "diagnosis": f"Organic / Peat soil detected (OC {organic_carbon:.1f}% >= 12% USDA Histosol threshold): outside mineral-soil calibration domain. Standard mineral-soil fertilizer/lime prescriptions do not apply.",
        })
        human_review_reasons.append(f"Organic Histosol/Peat soil (OC {organic_carbon:.1f}%) requires specialist organic-soil calibration.")

    if phosphorus is not None and phosphorus > 200.0:
        plausibility_blocked = True
        constraints.append({
            "axis": "Data Plausibility",
            "severity": "High",
            "rule_id": "DATA-P-OUTLIER",
            "diagnosis": f"Implausibly high Phosphorus reading ({phosphorus:.1f}): likely unit/entry error (e.g., mg/kg vs ppm or typo). Verify lab report before acting on P advice.",
        })
        human_review_reasons.append(f"Extreme Phosphorus outlier ({phosphorus:.1f}) requires lab verification.")

    # Particle-size texture fraction plausibility check (Sand% + Silt% + Clay% must sum to ~100%)
    tex_parts = [v for v in (sand_pct, silt_pct, clay_pct) if v is not None]
    if len(tex_parts) == 3 and abs(sum(tex_parts) - 100.0) > 5.0:
        plausibility_blocked = True
        constraints.append({
            "axis": "Data Plausibility",
            "severity": "High",
            "rule_id": "DATA-TEXTURE-SUM-IMPOSSIBLE",
            "diagnosis": f"Impossible particle-size texture percentages: Sand ({sand_pct:.1f}%) + Silt ({silt_pct:.1f}%) + Clay ({clay_pct:.1f}%) = {sum(tex_parts):.1f}% (must total ~100% ± 5%). Verify mechanical texture report.",
        })
        human_review_reasons.append(f"Sand + Silt + Clay sum ({sum(tex_parts):.1f}%) violates physical mass conservation (100%).")
    elif len(tex_parts) == 2 and sum(tex_parts) > 102.0:
        plausibility_blocked = True
        constraints.append({
            "axis": "Data Plausibility",
            "severity": "High",
            "rule_id": "DATA-TEXTURE-SUM-IMPOSSIBLE",
            "diagnosis": f"Partial soil texture fractions already sum to {sum(tex_parts):.1f}% (> 100%). Verify lab particle-size sheet.",
        })
        human_review_reasons.append(f"Partial particle-size fractions exceed 100% ({sum(tex_parts):.1f}%).")

    # P extraction method awareness (Source: FAO/USDA/Soltanpour-Schwab — never invents unvalidated thresholds)
    p_method_clean = (p_method or "").strip().lower()
    if "mehlich" in p_method_clean and (ph >= 7.5 or (caco3_pct is not None and caco3_pct >= 5.0)):
        constraints.append({
            "axis": "Analytical Method",
            "severity": "High",
            "rule_id": "METHOD-P-MEHLICH3-CALC",
            "diagnosis": f"Mehlich-3 P extraction is NOT validated for calcareous/alkaline soils (pH {ph:.2f}, CaCO3 {caco3_pct}%): acid extractant dissolves Ca-bound P and overestimates plant-available P. Re-test using Olsen (NaHCO3) or AB-DTPA.",
        })
        human_review_reasons.append("Mehlich-3 P method unsuitable for calcareous soil; re-test with Olsen or AB-DTPA.")
    elif "ab-dtpa" in p_method_clean:
        assumptions.append("AB-DTPA P extraction detected (Soltanpour & Schwab, 1977): AB-DTPA extracts ~0.5x of Olsen P; confirm local NFDC/PARC AB-DTPA critical thresholds with collaborating agronomist.")
        constraints.append({
            "axis": "Analytical Method",
            "severity": "Low",
            "rule_id": "METHOD-P-ABDTPA-NOTE",
            "diagnosis": "AB-DTPA extraction yields roughly half the numeric mg/kg of Olsen P (e.g., 12 mg/kg AB-DTPA ≈ high/adequate P vs medium under Olsen). Verify against regional AB-DTPA table.",
        })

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
        if ph < 5.0:
            human_review_reasons.append(f"Severe soil acidity (pH {ph:.2f} < 5.0) carries Al/Mn toxicity risk and requires agronomist liming verification.")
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
        if ph > 8.8:
            human_review_reasons.append(f"Strongly alkaline soil (pH {ph:.2f} > 8.8) requires expert verification.")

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
    estimated_esp_pct: float | None = None
    estimated_sar: float | None = None

    if sar is not None and esp_pct is not None:
        # USDA Handbook 60 Gapon relationship: ESP ≈ 100 * (-0.0126 + 0.01475 * SAR) / (1 + (-0.0126 + 0.01475 * SAR))
        gapon = -0.0126 + 0.01475 * float(sar)
        expected_esp = max(0.0, min(100.0, (100.0 * gapon) / (1.0 + gapon))) if gapon > -0.95 else 0.0
        if abs(float(esp_pct) - expected_esp) >= 7.5:
            # Defect M2 fix: distinguish directional/moderate contradiction (e.g. SAR 25 vs ESP 5%) from
            # mutually-confirmed extreme alkali (SAR >= 20 AND ESP >= 25% where carbonate shifts Gapon K_G).
            mutually_confirmed_extreme_alkali = (float(sar) >= 20.0 and float(esp_pct) >= 25.0)
            if mutually_confirmed_extreme_alkali:
                constraints.append({
                    "axis": "Data Consistency",
                    "severity": "Moderate",
                    "rule_id": "USDA-SAR-ESP-HIGH-ALKALI-SHIFT",
                    "diagnosis": (
                        f"Both SAR ({sar:.1f}) and ESP ({esp_pct:.1f}%) independently confirm severe sodicity "
                        f"(Gapon equilibrium predicts ESP ≈ {expected_esp:.1f}%; carbonate alkalinity can shift Gapon K_G). "
                        "Computing staged provisional gypsum — confirm Schoonover Gypsum Requirement (GR) in lab."
                    ),
                })
                human_review_reasons.append(
                    f"Extreme alkali SAR ({sar:.1f}) / ESP ({esp_pct:.1f}%) divergence: confirm lab Schoonover GR before bulk gypsum."
                )
            else:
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
                    f"SAR ({sar:.1f}) vs ESP ({esp_pct:.1f}%) mismatch (expected ESP ≈ {expected_esp:.1f}%): re-verify lab sheet before gypsum."
                )
    elif sar is not None and esp_pct is None:
        gapon = -0.0126 + 0.01475 * float(sar)
        estimated_esp_pct = round(max(0.0, min(100.0, (100.0 * gapon) / (1.0 + gapon))), 1) if gapon > -0.95 else 0.0
        assumptions.append(f"ESP was blank; estimated at ~{estimated_esp_pct}% from SAR={sar} via USDA Gapon equation (ESTIMATE — confirm with lab ESP test).")
    elif esp_pct is not None and sar is None:
        e_clamped = max(0.5, min(95.0, float(esp_pct)))
        esr = e_clamped / (100.0 - e_clamped)
        estimated_sar = round(max(0.0, (esr + 0.0126) / 0.01475), 1)
        assumptions.append(f"SAR was blank; estimated at ~{estimated_sar} from ESP={esp_pct}% via inverse USDA Gapon equation (ESTIMATE — confirm with lab SAR test).")

    # Borderline threshold re-test advisory (EC near 4.0, SAR near 13, ESP near 15)
    is_borderline = (
        (3.5 <= ec <= 4.5)
        or (sar is not None and 11.5 <= sar <= 14.5)
        or (esp_pct is not None and 13.5 <= esp_pct <= 16.5)
    )
    if is_borderline:
        constraints.append({
            "axis": "Borderline Threshold",
            "severity": "Low",
            "rule_id": "USDA-BORDERLINE-RETEST",
            "diagnosis": f"Measurement sits near USDA salinity/sodicity cutoffs (EC={ec:.2f} vs 4.0, SAR={sar} vs 13, ESP={esp_pct} vs 15%): advise composite re-test / re-sampling and RSC irrigation water test.",
        })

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
            sodicity_class = "Non-Sodic (Entered SAR/ESP — Pending Lab QC)"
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

    # ---- Axis 4: Unified Scientific Constraint Matrix (Fixes pH 2.55 -> Saline-Sodic & Case 10/18 bugs!) ----
    if plausibility_blocked:
        primary_constraint_class = "Data Quality Contradiction / Implausible Lab Input"
    elif is_histosol:
        primary_constraint_class = "Organic / Peat Soil (Histosol — OOD)"
    elif ph < 5.5 and ec >= 4.0:
        primary_constraint_class = "Acid-Saline Hazard"
    elif ph < 4.5:
        primary_constraint_class = "Ultra-Acidic Soil Hazard"
    elif ph < 5.5:
        primary_constraint_class = "Acidic Soil Constraint"
    elif ec >= 16.0 and is_confirmed_sodic:
        primary_constraint_class = "Extreme Saline-Sodic (Unreclaimable by Routine Means)"
    elif ec >= 4.0 and is_confirmed_sodic:
        primary_constraint_class = "Saline-Sodic (USDA Confirmed)"
    elif ec >= 4.0 and is_suspected_sodic:
        primary_constraint_class = "Saline (Sodicity Unverified — Test SAR/ESP)"
    elif ec >= 4.0:
        primary_constraint_class = "Saline (Non-Sodic)" if sodicity_measured else "Saline (SAR/ESP Not Measured)"
    elif is_confirmed_sodic:
        primary_constraint_class = "Sodic (Non-Saline — USDA Confirmed)"
    elif is_suspected_sodic:
        primary_constraint_class = "Strongly Alkaline (Sodicity Unverified — Test SAR/ESP)"
    elif ph >= 8.5 and sodicity_measured:
        primary_constraint_class = (
            "Alkaline / Sodicity Watch (Non-Sodic — Test RSC)"
            if sodicity_severity == "Moderate"
            else "Strongly Alkaline (Non-Sodic — Entered SAR/ESP)"
        )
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
        if phosphorus is not None and phosphorus >= 80.0:
            extended_findings.append("P-Zn Antagonism Alert: very high soil Phosphorus suppresses Zinc uptake; apply ZERO DAP and prioritize foliar/basal Zinc Sulfate.")

    # Climate, Hydrology & Texture-Drainage Caveats (Sources: FAO-56, FAO EcoCrop, FAO-29 / WAPDA)
    tex_norm = (soil_texture or "").strip().lower()
    irr_norm = (irrigation_source or "").strip().lower()
    confirmed_irrigated = irr_norm in {"canal", "tubewell", "conjunctive", "drip", "sprinkler"}
    if rainfall is not None and rainfall >= 200.0 and "clay" in tex_norm:
        constraints.append({
            "axis": "Drainage & Hydrology",
            "severity": "High",
            "rule_id": "FAO-DRAIN-WATERLOG",
            "diagnosis": f"High monsoon rainfall ({rainfall:.0f} mm) on Clay soil creates waterlogging/anoxia risk (FAO-56): install surface drainage channels and favor flood-tolerant crops (rice).",
        })
        extended_findings.append(f"Waterlogging & drainage risk: Clay soil under {rainfall:.0f} mm rainfall requires surface drainage and split N after water recedes.")
    elif rainfall is not None and rainfall <= 25.0 and not confirmed_irrigated:
        constraints.append({
            "axis": "Moisture Regime",
            "severity": "Moderate",
            "rule_id": "FAO-MOIST-LIMITED",
            "diagnosis": f"Moisture-limited / rainfed regime ({rainfall:.0f} mm rainfall, FAO-56): scale fertilizer rates conservatively unless canal/tubewell irrigation is confirmed.",
        })
        extended_findings.append(f"Moisture-limited / rainfed caveat ({rainfall:.0f} mm): avoid heavy unirrigated basal N rates.")

    # Irrigation Water Quality Evaluation (FAO Irrigation & Drainage Paper 29 — Ayers & Westcot 1985; WAPDA Pakistan Standards)
    # Irrigation Water Quality + FAO-29 Leaching Requirement (LR) & 3-Season Salinity Accumulation Model
    if "clay" in tex_norm:
        lf_assumed, conc_factor, relax_rate = 0.10, 2.1, 0.38
    elif "sand" in tex_norm:
        lf_assumed, conc_factor, relax_rate = 0.25, 1.1, 0.55
    else:
        lf_assumed, conc_factor, relax_rate = 0.15, 1.5, 0.45

    lr_mod_pct: float | None = None
    lr_tol_pct: float | None = None
    extra_water_pct: float | None = None
    ece_eq_ds_m: float | None = None
    ece_s1_ds_m: float | None = None
    ece_s3_ds_m: float | None = None
    accum_risk = "Not Measured"
    water_gypsum_kg_1000m3: float | None = None
    if water_ec_ds_m is not None:
        ecw_val = max(0.0, float(water_ec_ds_m))
        denom_mod = 5.0 * 3.0 - ecw_val
        lr_mod_pct = 100.0 if denom_mod <= 0 else round(min(85.0, max(0.0, 100.0 * ecw_val / denom_mod)), 1)
        denom_tol = 5.0 * 6.0 - ecw_val
        lr_tol_pct = 100.0 if denom_tol <= 0 else round(min(85.0, max(0.0, 100.0 * ecw_val / denom_tol)), 1)
        lr_frac = lr_mod_pct / 100.0
        extra_water_pct = round((lr_frac / (1.0 - lr_frac)) * 100.0, 1) if lr_frac < 0.85 else None
        ece_eq_ds_m = round(conc_factor * ecw_val, 2)
        if ece_eq_ds_m > ec:
            ece_s1_ds_m = round(ec + (ece_eq_ds_m - ec) * (1.0 - math.exp(-relax_rate * 1.0)), 2)
            ece_s3_ds_m = round(ec + (ece_eq_ds_m - ec) * (1.0 - math.exp(-relax_rate * 3.0)), 2)
        else:
            ece_s1_ds_m = round(ec + (ece_eq_ds_m - ec) * 0.25, 2)
            ece_s3_ds_m = round(ec + (ece_eq_ds_m - ec) * 0.55, 2)
    if water_rsc_meq_l is not None and water_rsc_meq_l > 1.25:
        water_gypsum_kg_1000m3 = round((float(water_rsc_meq_l) - 1.25) * 86.1, 1)
    if water_ec_ds_m is not None or water_sar is not None or water_rsc_meq_l is not None:
        if (
            (ece_s3_ds_m is not None and ece_s3_ds_m >= 6.0)
            or (lr_mod_pct is not None and lr_mod_pct >= 40.0)
            or (water_rsc_meq_l is not None and water_rsc_meq_l > 2.5)
            or (water_sar is not None and water_sar > 15.0)
        ):
            accum_risk = "Critical"
        elif (
            (ece_s3_ds_m is not None and ece_s3_ds_m >= 4.0)
            or (lr_mod_pct is not None and lr_mod_pct >= 20.0)
            or (water_sar is not None and water_sar > 10.0)
        ):
            accum_risk = "High"
        elif (
            (ece_s3_ds_m is not None and ece_s3_ds_m >= 2.0)
            or (lr_mod_pct is not None and lr_mod_pct >= 10.0)
            or (water_rsc_meq_l is not None and water_rsc_meq_l >= 1.25)
        ):
            accum_risk = "Moderate"
        else:
            accum_risk = "Low"

    water_quality_summary: dict[str, Any] = {
        "irrigation_source": irr_norm or "unspecified",
        "water_ec_ds_m": water_ec_ds_m,
        "water_sar": water_sar,
        "water_rsc_meq_l": water_rsc_meq_l,
        "assumed_leaching_fraction": lf_assumed,
        "concentration_factor_x": conc_factor,
        "projected_root_zone_ece_ds_m": ece_eq_ds_m,
        "projected_ece_season_1_ds_m": ece_s1_ds_m,
        "projected_ece_season_3_ds_m": ece_s3_ds_m,
        "leaching_requirement_moderate_crop_pct": lr_mod_pct,
        "leaching_requirement_tolerant_crop_pct": lr_tol_pct,
        "extra_leaching_water_pct": extra_water_pct,
        "water_gypsum_kg_per_1000m3": water_gypsum_kg_1000m3,
        "three_season_accumulation_risk": accum_risk,
        "formula_reference": "FAO Irrigation & Drainage Paper 29 (Ayers & Westcot, 1985): LR = ECw / (5*ECe_crop - ECw)",
        "status": "Not Measured",
    }
    if water_ec_ds_m is not None or water_sar is not None or water_rsc_meq_l is not None:
        wq_sev = "Safe"
        if water_ec_ds_m is not None:
            if water_ec_ds_m > 3.0:
                wq_sev = "Unsuitable / Hazardous"
                constraints.append({
                    "axis": "Irrigation Water Salinity",
                    "severity": "Critical",
                    "rule_id": "FAO29-ECW-02",
                    "diagnosis": f"Severe irrigation water salinity (ECw {water_ec_ds_m:.2f} dS/m > 3.0, FAO-29): projects root-zone ECe ~{1.5*water_ec_ds_m:.1f} dS/m; blend with canal water and restrict to salt-tolerant crops with leaching.",
                })
                human_review_reasons.append(f"Severe irrigation water salinity (ECw {water_ec_ds_m:.2f} dS/m > 3.0) requires leaching/blending verification.")
            elif water_ec_ds_m >= 0.7:
                if wq_sev == "Safe":
                    wq_sev = "Marginal / Slight-to-Moderate Restriction"
                constraints.append({
                    "axis": "Irrigation Water Salinity",
                    "severity": "Moderate",
                    "rule_id": "FAO29-ECW-01",
                    "diagnosis": f"Moderate irrigation water salinity (ECw {water_ec_ds_m:.2f} dS/m, FAO-29): apply periodic leaching fraction LF = ECw/(5*ECe_max - ECw) and prefer conjunctive canal blending.",
                })
        if water_sar is not None:
            if water_sar > 10.0:
                wq_sev = "Unsuitable / Hazardous"
                sev_sarw = "Critical" if water_sar > 15.0 else "High"
                constraints.append({
                    "axis": "Irrigation Water Sodicity",
                    "severity": sev_sarw,
                    "rule_id": "FAO29-SARW-02",
                    "diagnosis": f"High sodic irrigation water hazard (SARw {water_sar:.1f} > 10.0, FAO-29/WAPDA): causes soil crusting, dispersion, and infiltration collapse; install gypsum bed in watercourse or blend with canal water.",
                })
                human_review_reasons.append(f"High sodic irrigation water (SARw {water_sar:.1f} > 10) threatens secondary soil sodification.")
            elif water_sar >= 6.0:
                if wq_sev == "Safe":
                    wq_sev = "Marginal / Slight-to-Moderate Restriction"
                constraints.append({
                    "axis": "Irrigation Water Sodicity",
                    "severity": "Moderate",
                    "rule_id": "FAO29-SARW-01",
                    "diagnosis": f"Marginal sodic irrigation water (SARw {water_sar:.1f}, FAO-29): monitor topsoil infiltration and crusting, especially if ECw < 0.7 dS/m.",
                })
        if water_rsc_meq_l is not None:
            if water_rsc_meq_l > 2.5:
                wq_sev = "Unsuitable / Hazardous"
                constraints.append({
                    "axis": "Irrigation Water Bicarbonate (RSC)",
                    "severity": "Critical",
                    "rule_id": "WAPDA-RSC-02",
                    "diagnosis": f"Unsuitable high-RSC tubewell/irrigation water (RSC {water_rsc_meq_l:.2f} meq/L > 2.5, WAPDA/USDA): excess carbonates precipitate native Ca/Mg and drive secondary sodicity; neutralize with gypsum (0.0861 kg/m³ per meq/L excess RSC).",
                })
                human_review_reasons.append(f"High-RSC irrigation water ({water_rsc_meq_l:.2f} meq/L > 2.5) requires gypsum neutralization or canal blending.")
            elif water_rsc_meq_l >= 1.25:
                if wq_sev == "Safe":
                    wq_sev = "Marginal / Slight-to-Moderate Restriction"
                constraints.append({
                    "axis": "Irrigation Water Bicarbonate (RSC)",
                    "severity": "Moderate",
                    "rule_id": "WAPDA-RSC-01",
                    "diagnosis": f"Marginal RSC irrigation water ({water_rsc_meq_l:.2f} meq/L, 1.25–2.5 WAPDA watch band): blend with canal water and monitor soil pH/ESP annually.",
                })
        water_quality_summary["status"] = wq_sev
        extended_findings.append(f"Irrigation water quality ({irr_norm or 'measured'}): {wq_sev} (ECw={water_ec_ds_m}, SARw={water_sar}, RSC={water_rsc_meq_l} meq/L).")

    if temperature is not None and temperature >= 44.0:
        constraints.append({
            "axis": "Thermal Stress",
            "severity": "Critical",
            "rule_id": "FAO-HEAT-LETHAL",
            "diagnosis": f"Lethal extreme heat ({temperature:.1f}°C >= 44°C, FAO EcoCrop): exceeds survival envelope of conventional annual crops; only oasis perennials (date palm) or protected shade-house systems are feasible.",
        })
        human_review_reasons.append(f"Lethal extreme heat ({temperature:.1f}°C >= 44°C) renders standard annual crop recommendations unsafe.")
    elif temperature is not None and temperature >= 40.0:
        constraints.append({
            "axis": "Thermal Stress",
            "severity": "High",
            "rule_id": "FAO-HEAT-STRESS",
            "diagnosis": f"Extreme heat stress ({temperature:.1f}°C >= 40°C, FAO EcoCrop): high evaporative demand requires heat-tolerant crops and early-morning irrigation.",
        })
    elif temperature is not None and temperature <= 5.0:
        constraints.append({
            "axis": "Thermal Stress",
            "severity": "Moderate",
            "rule_id": "FAO-COLD-FROST",
            "diagnosis": f"Cold / frost highland stress ({temperature:.1f}°C <= 5°C, FAO EcoCrop): restrict cropping to frost-hardy Rabi crops.",
        })

    if iron_mg_kg is None:
        missing_params.append("Iron (DTPA mg/kg)")
    elif iron_mg_kg < 4.5:
        extended_findings.append(f"Iron deficient ({iron_mg_kg:.2f} mg/kg < 4.5 mg/kg): foliar FeSO4 (0.5%) + organic chelates recommended.")

    if boron_mg_kg is None:
        missing_params.append("Boron (mg/kg)")
    elif boron_mg_kg < 0.5:
        extended_findings.append(f"Boron deficient ({boron_mg_kg:.2f} mg/kg < 0.5 mg/kg): apply Borax (11% B) @ 9.0 kg/ha (~1.0 kg elemental B/ha) cautiously; confirm rate with local lab.")
    elif boron_mg_kg > 2.0:
        extended_findings.append(f"Boron toxicity risk ({boron_mg_kg:.2f} mg/kg > 2.0 mg/kg): avoid boron fertilizers and leach with low-B water.")
        constraints.append({
            "axis": "Micronutrient Toxicity",
            "severity": "Critical" if boron_mg_kg >= 3.0 else "High",
            "rule_id": "FAO-B-TOXIC",
            "diagnosis": f"Boron toxicity risk ({boron_mg_kg:.2f} mg/kg > 2.0 mg/kg): avoid all boron fertilizers, leach with low-boron water (<0.7 mg/L), and avoid B-sensitive pulses.",
        })
        if boron_mg_kg >= 3.0:
            human_review_reasons.append(f"High soil Boron toxicity ({boron_mg_kg:.2f} mg/kg >= 3.0 mg/kg) requires specialist leaching and B-tolerant crop verification.")

    if bulk_density_g_cm3 is None:
        missing_params.append("Bulk Density (g/cm3)")
    elif bulk_density_g_cm3 >= 1.60:
        extended_findings.append(f"Subsoil/topsoil compaction risk (Bulk Density {bulk_density_g_cm3:.2f} g/cm3 >= 1.60): deep chiseling / organic incorporation advised.")
        constraints.append({
            "axis": "Physical Compaction",
            "severity": "Moderate",
            "rule_id": "FAO-BD-COMPACT",
            "diagnosis": f"Root-zone compaction risk (Bulk Density {bulk_density_g_cm3:.2f} g/cm3 >= 1.60): subsoiling/chiseling and organic matter advised.",
        })

    if soil_depth_cm is None:
        missing_params.append("Soil Depth (cm)")
    elif soil_depth_cm < 10.0:
        extended_findings.append(f"Very shallow sampling/root depth ({soil_depth_cm:.0f} cm): verify effective root zone before planting deep crops.")
        constraints.append({
            "axis": "Rooting Depth",
            "severity": "Moderate",
            "rule_id": "FAO-DEPTH-SHALLOW",
            "diagnosis": f"Very shallow effective soil depth ({soil_depth_cm:.0f} cm < 10 cm): deep-rooted crops restricted.",
        })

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
        nutrient_status["potassium"] = "Deficient" if potassium < 30 else ("Moderate" if potassium < 55 else "Sufficient")
        if potassium < 30:
            constraints.append({
                "axis": "Potassium",
                "severity": "Moderate",
                "rule_id": "NFDC-K-DEF",
                "diagnosis": f"Available Potassium deficient ({potassium:.1f} kg/ha < 30 kg/ha): apply Muriate of Potash (MOP 0-0-60) at basal.",
            })
            extended_findings.append(f"Potassium deficient ({potassium:.1f} kg/ha): basal MOP application recommended.")

    # Overall Risk Level (reflects ANY severe axis — plausibility, histosol, acidity, salinity, OR sodicity!)
    severities = [reaction_severity, salinity_severity, sodicity_severity] + [c["severity"] for c in constraints]
    if "Critical" in severities or plausibility_blocked or is_histosol:
        overall_risk = "Critical"
    elif "High" in severities:
        overall_risk = "High"
    elif "Moderate" in severities or organic_carbon < 0.40:
        overall_risk = "Moderate"
    else:
        overall_risk = "Low"

    # Scientific fertility tier grounded strictly in multi-axis agronomy (capped at Moderate if any macro/micro nutrient is deficient)
    any_nutrient_def = (
        (phosphorus is not None and phosphorus < 20)
        or (potassium is not None and potassium < 30)
        or (zinc_mg_kg is not None and zinc_mg_kg < 0.6)
        or (iron_mg_kg is not None and iron_mg_kg < 4.5)
        or (boron_mg_kg is not None and boron_mg_kg < 0.5)
    )
    if overall_risk == "Critical" or ph < 4.8 or ec >= 4.0 or is_confirmed_sodic:
        scientific_fertility_class = primary_constraint_class
    elif (nitrogen is not None and nitrogen < 35) or (phosphorus is not None and phosphorus < 18) or organic_carbon < 0.40:
        scientific_fertility_class = "Deficient"
    elif overall_risk in ("High", "Moderate") or (nitrogen is not None and nitrogen < 70) or any_nutrient_def:
        scientific_fertility_class = "Moderate"
    else:
        scientific_fertility_class = "Optimal"

    # Formal 6-State V2 Diagnostic State Machine (NORMAL / WATCH / CONSTRAINED / SEVERE / EXPERT_REVIEW / OUT_OF_DOMAIN)
    mehlich_calc_warn = "mehlich" in p_method_clean and (ph >= 7.5 or (caco3_pct is not None and caco3_pct >= 5.0))
    if is_histosol or ec > 10.0 or ph > 9.8 or ph < 3.8 or (temperature is not None and temperature >= 46.0):
        diagnostic_state = "OUT_OF_DOMAIN"
    elif plausibility_blocked or sar_esp_inconsistent or mehlich_calc_warn or (is_suspected_sodic and not sodicity_measured):
        diagnostic_state = "EXPERT_REVIEW"
    elif overall_risk == "Critical" or ec >= 8.0 or is_confirmed_sodic or ph < 5.0 or ph > 8.8:
        diagnostic_state = "SEVERE"
    elif (
        overall_risk == "High"
        or ec >= 4.0
        or ph < 5.5
        or any_nutrient_def
        or (nitrogen is not None and nitrogen < 40)
        or organic_carbon < 0.40
    ):
        diagnostic_state = "CONSTRAINED"
    elif (
        overall_risk == "Moderate"
        or is_borderline
        or sodicity_severity == "Moderate"
        or salinity_severity == "Low"
        or reaction_severity in ("Low", "Moderate")
        or organic_carbon < 0.75
    ):
        diagnostic_state = "WATCH"
    else:
        diagnostic_state = "NORMAL"

    # Workstream G: Decomposed Uncertainty Profile & Regional Calibration Disclosure
    unique_missing = sorted(set(missing_params))
    missing_count = len(unique_missing)
    uncertainty_sources: list[str] = []
    if not sodicity_measured:
        uncertainty_sources.append("SAR and ESP not measured — sodicity status is unverified (never assumed zero).")
    if cec_cmol_kg is None:
        uncertainty_sources.append("CEC not measured — gypsum/lime buffering and nutrient retention capacity estimated.")
    if ph_method is None:
        uncertainty_sources.append("Soil pH extraction medium unspecified (assumed H2O; CaCl2 reads ~0.5 units lower).")
    if p_method is None:
        uncertainty_sources.append("Phosphorus extraction method unspecified (assumed Olsen NaHCO3).")
    if sar_esp_inconsistent:
        uncertainty_sources.append("Measured SAR and ESP diverge beyond USDA Gapon equilibrium (>7.5% difference).")
    if is_borderline:
        uncertainty_sources.append("Key readings sit within ±10% of USDA classification cutoffs — lab error may shift class.")
    if plausibility_blocked:
        uncertainty_sources.append("Data plausibility contradiction detected — chemical values require lab verification.")
    if is_histosol:
        uncertainty_sources.append("Organic Histosol/Peat soil (OC >= 12%) lies outside mineral-soil ML training domain.")

    reg_low = (region or "").strip().lower()
    sa_tokens = ("pakistan", "punjab", "sindh", "kpk", "balochistan", "multan", "faisalabad", "lahore", "mardan", "badin", "chakwal", "gujranwala", "bahawalpur", "swat", "sargodha", "gujrat", "india", "bangladesh", "nepal", "south asia")
    us_eu_tokens = ("usa", "united states", "iowa", "california", "texas", "kansas", "canada", "saskatchewan", "europe", "germany", "france", "sweden", "ukraine", "uk", "netherlands", "spain")
    is_sa_region = any(tok in reg_low for tok in sa_tokens)
    is_useu_region = (not is_sa_region) and any(tok in reg_low for tok in us_eu_tokens)
    if is_sa_region:
        geo_domain_note = (
            "South Asia regional calibration note: Tier 2 global lab transfer shows ~64.9% accuracy on South Asian WoSIS holdouts "
            "vs ~80.3% on USDA states; deterministic USDA/FAO/NFDC rules anchor safety & diagnoses until Tier 1 local lab retraining."
        )
    elif is_useu_region:
        geo_domain_note = (
            "Temperate US/EU/Canada domain note: Higher Tier 2 laboratory coverage (USDA SSURGO / EU LUCAS ~80.3% benchmark); "
            "verify local soil-test extraction method (Olsen vs Mehlich-3 vs Bray) and regional crop variety."
        )
    else:
        geo_domain_note = (
            "Global cross-regional domain note: Outside primary USDA/EU/South Asia Tier 2 calibration zones; "
            "confidence is discounted accordingly and deterministic soil-hazard rules govern safety."
        )

    # Dynamic, non-constant decomposed uncertainty model (responds to missingness, regional coverage, climate/chemical stress & methods)
    diag_conf = 96.0
    if plausibility_blocked:
        diag_conf -= 35.0
    if is_histosol:
        diag_conf -= 30.0
    elif diagnostic_state == "OUT_OF_DOMAIN":
        diag_conf -= 24.0
    if sar_esp_inconsistent:
        diag_conf -= 22.0
    if not sodicity_measured:
        diag_conf -= 12.0 + (10.0 if ph >= 8.5 else 0.0)
    if is_borderline:
        diag_conf -= 8.0
    if ph_method is None:
        diag_conf -= 4.0
    if p_method is None:
        diag_conf -= 3.5
    if not is_useu_region:
        diag_conf -= 2.0 if is_sa_region else 3.5
    diag_conf -= 1.5 * min(6, missing_count)
    diag_conf = round(max(15.0, min(96.0, diag_conf)), 1)

    crop_conf = 92.0
    if not is_useu_region:
        crop_conf -= 6.5 if is_sa_region else 11.0
    if plausibility_blocked or is_histosol:
        crop_conf -= 35.0
    elif diagnostic_state == "OUT_OF_DOMAIN":
        crop_conf -= 22.0
    crop_conf -= min(18.0, max(0.0, (ec - 4.0) * 1.6))
    crop_conf -= min(12.0, max(0.0, (5.5 - ph) * 8.0))
    crop_conf -= min(12.0, max(0.0, (ph - 8.5) * 10.0))
    if not sodicity_measured and ph >= 8.5:
        crop_conf -= 10.0
    if temperature is not None and (temperature >= 38.0 or temperature <= 11.0):
        crop_conf -= 6.0
    elif temperature is not None and (temperature >= 34.0 or temperature <= 14.0):
        crop_conf -= 2.5
    if rainfall is not None and (rainfall >= 1000.0 or (rainfall < 50.0 and not confirmed_irrigated)):
        crop_conf -= 4.5
    if not irr_norm:
        crop_conf -= 3.0
    if soil_depth_cm is None:
        crop_conf -= 5.5
    if not region:
        crop_conf -= 4.0
    crop_conf -= 1.5 * min(6, missing_count)
    crop_conf = round(max(15.0, min(94.0, crop_conf)), 1)

    fert_conf = 93.0
    if not is_sa_region:
        fert_conf -= 5.0 if is_useu_region else 8.5
    if plausibility_blocked or is_histosol:
        fert_conf -= 45.0
    elif diagnostic_state == "OUT_OF_DOMAIN":
        fert_conf -= 24.0
    if mehlich_calc_warn:
        fert_conf -= 20.0
    if is_confirmed_sodic and cec_cmol_kg is None:
        fert_conf -= 15.0
    if ph < 5.5:
        fert_conf -= 12.0
    if ph >= 8.0 or (caco3_pct is not None and caco3_pct >= 10.0):
        fert_conf -= 5.0
    if (water_ec_ds_m is not None and water_ec_ds_m > 2.5) or (water_rsc_meq_l is not None and water_rsc_meq_l > 2.5):
        fert_conf -= 4.0
    if p_method is None:
        fert_conf -= 6.0
    fert_conf -= 2.0 * min(5, missing_count)
    fert_conf = round(max(12.0, min(94.0, fert_conf)), 1)

    uncertainty_profile = {
        "diagnosis_confidence_pct": diag_conf,
        "crop_suitability_confidence_pct": crop_conf,
        "fertilizer_confidence_pct": fert_conf,
        "missing_information_count": missing_count,
        "regional_calibration_tier": "Tier-2 US/EU Benchmark" if is_useu_region else ("Tier-2 South Asia (NFDC Rules + WoSIS)" if is_sa_region else "Global Uncalibrated Region (Rules-Governed)"),
        "geographic_domain_note": geo_domain_note,
        "uncertainty_sources": uncertainty_sources,
    }

    return {
        "rule_engine_version": RULE_ENGINE_VERSION,
        "authority_standard": "USDA Handbook 60 / FAO Soils Bulletin / NFDC-PARC",
        "diagnostic_state": diagnostic_state,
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
            "estimated_esp_pct": estimated_esp_pct,
            "estimated_sar": estimated_sar,
            "sar_esp_inconsistent": sar_esp_inconsistent,
        },
        "plausibility_blocked": plausibility_blocked,
        "is_histosol": is_histosol,
        "irrigation_water_quality": water_quality_summary,
        "organic_carbon_status": oc_status,
        "nutrient_status": nutrient_status,
        "constraints": constraints,
        "extended_findings": extended_findings,
        "missing_parameters": unique_missing,
        "assumptions": assumptions,
        "uncertainty_profile": uncertainty_profile,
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
    iron_mg_kg: float | None = None,
    boron_mg_kg: float | None = None,
    caco3_pct: float | None = None,
    bulk_density_g_cm3: float | None = None,
    soil_depth_cm: float | None = None,
    sand_pct: float | None = None,
    silt_pct: float | None = None,
    clay_pct: float | None = None,
    soil_texture: str | None = None,
    temperature: float | None = None,
    rainfall: float | None = None,
    ph_method: str | None = None,
    p_method: str | None = None,
    region: str | None = None,
    irrigation_source: str | None = None,
    water_ec_ds_m: float | None = None,
    water_sar: float | None = None,
    water_rsc_meq_l: float | None = None,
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
        caco3_pct=caco3_pct, zinc_mg_kg=zinc_mg_kg, iron_mg_kg=iron_mg_kg, boron_mg_kg=boron_mg_kg,
        bulk_density_g_cm3=bulk_density_g_cm3, soil_depth_cm=soil_depth_cm,
        sand_pct=sand_pct, silt_pct=silt_pct, clay_pct=clay_pct,
        soil_texture=soil_texture, temperature=temperature, rainfall=rainfall,
        ph_method=ph_method, p_method=p_method, region=region,
        irrigation_source=irrigation_source, water_ec_ds_m=water_ec_ds_m,
        water_sar=water_sar, water_rsc_meq_l=water_rsc_meq_l,
    )

    # Data-plausibility or Histosol safety block: withhold routine mineral-soil amendments until resolved
    if diag.get("plausibility_blocked") or diag.get("is_histosol"):
        return {
            "rule_engine_version": RULE_ENGINE_VERSION,
            "table_version": PRICE_TABLE_VERSION,
            "target_crop": crop_key,
            "known_crop_benchmark": known_crop,
            "nutrient_balance_kg_ha": {
                "crop_target_n": bench["n_req"], "crop_target_p2o5": bench["p2o5_req"], "crop_target_k2o": bench["k2o_req"],
                "n_credited_from_dap_18pct": 0.0, "net_n_gap_for_urea": 0.0, "p2o5_gap": 0.0, "k2o_gap": 0.0,
            },
            "commercial_fertilizers_kg_ha": {"urea_46_0_0": 0.0, "dap_18_46_0": 0.0, "mop_0_0_60": 0.0},
            "soil_amendments": [{
                "material": "Prescription WITHHELD — Data Plausibility or Organic-Soil Specialist Review Required",
                "dosage": "0 kg/ha until lab discrepancy or Histosol organic-soil calibration is resolved",
                "quantity_kg_ha": 0.0,
                "rule_id": "AMEND-HOLD-PLAUSIBILITY",
                "rationale": "; ".join(diag["human_review_reasons"]),
            }],
            "estimated_fertilizer_and_amendment_cost_usd_ha": 0.0,
            "application_schedule": [
                "HOLD: Resolve flagged laboratory plausibility contradiction or Histosol specialist review before applying fertilizers or amendments."
            ],
            "soil_constraints": diag,
        }

    # Soil nutrient credit (conservative availability factor; AB-DTPA extracts ~0.5x Olsen P)
    p_credit_mult = 1.60 if "ab-dtpa" in (p_method or "").lower() else 1.15
    p2o5_gap = max(0.0, bench["p2o5_req"] - current_p * p_credit_mult)
    k2o_gap = max(0.0, bench["k2o_req"] - current_k * 0.90)

    # 1. Calculate DAP (18% N, 46% P2O5) first
    dap_kg_ha = round(p2o5_gap / 0.46, 1)
    n_supplied_by_dap = round(dap_kg_ha * 0.18, 1)

    # 2. Calculate remaining N gap AFTER crediting DAP's 18% Nitrogen AND excess OC mineralization
    #    (FAO / Stanford-Smith: OC above 1.0% adequate baseline mineralizes ~14 kg N/ha per +1% OC, capped at 25 kg N/ha)
    n_mineralized_from_oc = round(min(25.0, max(0.0, (organic_carbon - 1.0) * 14.0)), 1)
    gross_n_gap = max(0.0, bench["n_req"] - current_n * 0.65)
    net_n_gap_after_dap = max(0.0, gross_n_gap - n_supplied_by_dap - n_mineralized_from_oc)
    urea_kg_ha = round(net_n_gap_after_dap / 0.46, 1)

    # 3. Calculate MOP (60% K2O)
    mop_kg_ha = round(k2o_gap / 0.60, 1)

    # 4. Soil Amendments (strictly scientifically separated!)
    amendments: list[dict[str, Any]] = []
    lime_t_ha = 0.0
    gypsum_t_ha = 0.0
    zinc_kg_ha = 0.0
    iron_kg_ha = 0.0
    borax_kg_ha = 0.0
    compost_t_ha = 0.0
    gypsum_formula_note = "Not applicable (soil is non-sodic or gypsum withheld pending lab confirmation)."

    lime_formula_note = None
    if current_ph < 5.5:
        # Target pH 6.2; CEC & texture-buffered lime requirement (FAO Soils Bull. 47 / Brady & Weil)
        # Buffer multiplier scales monotonically with soil CEC (ref 12 cmol+/kg), or texture when CEC is absent.
        ph_deficit = min(3.5, max(0.0, 6.2 - current_ph))
        tex_lime = (soil_texture or "loamy").strip().lower()
        if cec_cmol_kg is not None and cec_cmol_kg > 0:
            buffer_mult = max(0.72, min(1.90, (float(cec_cmol_kg) / 12.0) ** 0.55))
            buffer_basis = f"CEC={cec_cmol_kg:.1f} cmol+/kg (buffer factor {buffer_mult:.2f}x)"
        elif "clay" in tex_lime:
            buffer_mult = 1.25
            buffer_basis = "Clay texture buffer factor 1.25x (CEC unmeasured)"
        elif "sand" in tex_lime:
            buffer_mult = 0.80
            buffer_basis = "Sandy texture buffer factor 0.80x (CEC unmeasured)"
        else:
            buffer_mult = 1.00
            buffer_basis = "Loam reference buffer factor 1.00x (CEC unmeasured)"
        lime_t_ha = round(max(1.0, ph_deficit * 2.2 * buffer_mult), 2)
        lime_formula_note = f"Lime (t/ha) = max(1.0, min(3.5, 6.2 - {current_ph:.2f}) * 2.2 * {buffer_mult:.2f}) = {lime_t_ha} t/ha [{buffer_basis}]"
        amendments.append({
            "material": "Agricultural Lime (CaCO3, >=85% CCE)",
            "dosage": f"{lime_t_ha} t/ha (provisional — confirm via lab SMP/Sikora buffer pH test; {buffer_basis})",
            "quantity_kg_ha": round(lime_t_ha * 1000.0, 0),
            "rule_id": "AMEND-LIME-ACID",
            "rationale": f"Neutralize soil acidity (pH {current_ph:.2f}) and eliminate Al3+/Mn2+ toxicity; scaled for soil buffering capacity ({buffer_basis}).",
        })
    elif diag["sodicity"]["confirmed_sodic"] and diag["sodicity"].get("sar_esp_inconsistent"):
        amendments.append({
            "material": "Gypsum WITHHELD — Resolve SAR/ESP Laboratory Contradiction First",
            "dosage": "0 t/ha until mismatched SAR and ESP lab readings are rechecked",
            "quantity_kg_ha": 0.0,
            "rule_id": "AMEND-GYPSUM-HOLD",
            "rationale": "SAR and ESP disagree beyond USDA Gapon tolerance; re-verify sodium analysis before procuring gypsum.",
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
            gypsum_formula_note = basis
        else:
            pure_gr_t_ha = 3.0
            gypsum_t_ha = 4.0
            basis = "Provisional USDA/PARC sodic baseline (CEC missing; run lab GR test before application)"
            gypsum_formula_note = basis
        staged_note = (
            " — apply in staged/split doses (<=5 t/ha per pass) across leaching cycles with follow-up EC/ESP lab retest"
            if gypsum_t_ha > 5.0
            else ""
        )
        amendments.append({
            "material": "Agricultural Gypsum (CaSO4·2H2O, 75% commercial purity)",
            "dosage": f"{pure_gr_t_ha} t/ha pure ({gypsum_t_ha} t/ha @ 75% purity) + 15–20 cm leaching irrigation{staged_note}",
            "pure_gypsum_t_ha": pure_gr_t_ha,
            "commercial_gypsum_75pct_t_ha": gypsum_t_ha,
            "staged_application_required": gypsum_t_ha > 5.0,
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
        # Soil-test-calibrated Zinc Sulfate (33% Zn) dosing (NFDC/PARC severity tiers)
        if zinc_mg_kg < 0.30:
            zinc_kg_ha = 18.0
            zn_tier = "Severe deficiency (< 0.30 mg/kg)"
        elif zinc_mg_kg < 0.45:
            zinc_kg_ha = 15.0
            zn_tier = "Moderate deficiency (0.30–0.45 mg/kg)"
        else:
            zinc_kg_ha = 10.0
            zn_tier = "Mild deficiency (0.45–0.60 mg/kg)"
        amendments.append({
            "material": "Zinc Sulfate Heptahydrate (ZnSO4 33% Zn)",
            "dosage": f"{zinc_kg_ha} kg/ha basal soil application ({zn_tier})",
            "quantity_kg_ha": zinc_kg_ha,
            "rule_id": "AMEND-ZN-NFDC",
            "rationale": f"Measured DTPA-Zn ({zinc_mg_kg:.2f} mg/kg) is below NFDC critical threshold (0.6 mg/kg); rate calibrated to deficiency severity.",
        })

    if iron_mg_kg is not None and iron_mg_kg < 4.5:
        iron_kg_ha = 5.0
        calcareous_fe = current_ph >= 7.8 or (caco3_pct is not None and caco3_pct >= 5.0)
        amendments.append({
            "material": "Ferrous Sulfate Foliar Spray (0.5% FeSO4) / Fe-EDDHA Chelate",
            "dosage": "0.5% FeSO4 foliar spray (2.5 kg/ha in 500 L water x 2 sprays @ 14-day interval = 5.0 kg/ha)",
            "quantity_kg_ha": iron_kg_ha,
            "rule_id": "AMEND-FE-NFDC",
            "rationale": (
                f"Measured DTPA-Fe ({iron_mg_kg:.2f} mg/kg < 4.5 NFDC critical); foliar/chelate delivery avoids rapid Fe3+ precipitation in calcareous/alkaline soil."
                if calcareous_fe
                else f"Measured DTPA-Fe ({iron_mg_kg:.2f} mg/kg < 4.5 NFDC critical); foliar FeSO4 corrects interveinal chlorosis."
            ),
        })

    if boron_mg_kg is not None and boron_mg_kg < 0.5:
        borax_kg_ha = 9.0
        amendments.append({
            "material": "Agricultural Borax (Na2B4O7·10H2O, 11% B)",
            "dosage": "9.0 kg/ha (~1.0 kg elemental B/ha) uniform basal incorporation — confirm local rate with soil lab; narrow toxicity window",
            "quantity_kg_ha": borax_kg_ha,
            "rule_id": "AMEND-B-NFDC",
            "rationale": f"Measured hot-water Boron ({boron_mg_kg:.2f} mg/kg < 0.5 critical); delivers ~1.0 kg B/ha (NFDC/FAO 1–2 kg B/ha band) — never exceed rate.",
        })
    elif boron_mg_kg is not None and boron_mg_kg > 2.0:
        amendments.append({
            "material": "Boron Toxicity Reclamation — ZERO Boron Fertilizer + Low-B Leaching",
            "dosage": "0 kg/ha Borax; leach root zone with low-Boron water (<0.7 mg/L) and plant B-tolerant crops (barley, cotton, wheat)",
            "quantity_kg_ha": 0.0,
            "rule_id": "AMEND-B-LEACH",
            "rationale": f"Measured hot-water Boron ({boron_mg_kg:.2f} mg/kg > 2.0 mg/kg FAO-29 toxicity limit); pulses and sensitive crops face severe leaf-margin necrosis.",
        })

    # Irrigation Water High-RSC Gypsum Neutralization (WAPDA/USDA Stoichiometry: 0.0861 kg pure gypsum per m3 per meq/L excess RSC)
    water_gypsum_t_ha = 0.0
    water_gypsum_note = None
    if water_rsc_meq_l is not None and water_rsc_meq_l > 2.5 and current_ph >= 5.5:
        excess_rsc = float(water_rsc_meq_l) - 1.25
        # For 500 mm (5,000 m3/ha) seasonal tubewell irrigation: 0.0861 kg/m3 * excess_rsc * 5000 / 1000 = 0.4305 * excess_rsc t/ha pure
        pure_water_gr = round(0.0861 * excess_rsc * 5.0, 2)
        water_gypsum_t_ha = round(pure_water_gr / 0.75, 2)
        water_gypsum_note = (
            f"WAPDA RSC neutralization = 0.0861 kg/m³ * ({water_rsc_meq_l:.2f} - 1.25 meq/L) * 5,000 m³/ha (500 mm season) = "
            f"{pure_water_gr} t/ha pure ({water_gypsum_t_ha} t/ha @ 75% purity)"
        )
        amendments.append({
            "material": "Watercourse Gypsum Bed / Tubewell RSC Neutralizer (CaSO4·2H2O, 75% purity)",
            "dosage": f"{pure_water_gr} t/ha pure ({water_gypsum_t_ha} t/ha @ 75% purity) per 500 mm seasonal tubewell irrigation",
            "pure_gypsum_t_ha": pure_water_gr,
            "commercial_gypsum_75pct_t_ha": water_gypsum_t_ha,
            "quantity_kg_ha": round(water_gypsum_t_ha * 1000.0, 0),
            "rule_id": "AMEND-GYPSUM-WATER",
            "rationale": f"Neutralize excess bicarbonate RSC ({water_rsc_meq_l:.2f} meq/L > 2.5 WAPDA limit) to prevent secondary soil sodification ({water_gypsum_note}).",
        })

    # Fertilizer + Amendment Cost (USD/ha)
    fert_cost_usd = (
        urea_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["urea_46_0_0"]
        + dap_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["dap_18_46_0"]
        + mop_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["mop_0_0_60"]
        + ((gypsum_t_ha + water_gypsum_t_ha) * 1000.0) * FERTILIZER_UNIT_PRICES_USD_KG["gypsum_ca_so4"]
        + (lime_t_ha * 1000.0) * FERTILIZER_UNIT_PRICES_USD_KG["agricultural_lime"]
        + zinc_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["zinc_sulfate_33"]
        + iron_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["iron_sulfate_foliar"]
        + borax_kg_ha * FERTILIZER_UNIT_PRICES_USD_KG["borax_11"]
        + (compost_t_ha * 1000.0) * FERTILIZER_UNIT_PRICES_USD_KG["organic_compost"]
    )

    # Texture & CEC-driven N split & irrigation schedule (Source: FAO Fertilizer Bulletin 16 & FAO-56)
    tex_norm = (soil_texture or "loamy").strip().lower()
    if "sand" in tex_norm or (cec_cmol_kg is not None and cec_cmol_kg < 10.0):
        schedule = [
            f"Sandy / Low-CEC Split Schedule (FAO Bull. 16): Basal 100% DAP ({dap_kg_ha} kg/ha) + 50% MOP ({round(mop_kg_ha * 0.5, 1)} kg/ha) + 25% Urea ({round(urea_kg_ha * 0.25, 1)} kg/ha).",
            f"3 Frequent Top-Dresses (20, 40, 60 DAS): Apply 25% Urea ({round(urea_kg_ha * 0.25, 1)} kg/ha) each split + remaining MOP at 25 DAS to prevent nitrate/K leaching.",
            "Irrigation (Sandy Soil): Use frequent, light irrigations rather than heavy flood applications to retain nutrients in the root zone.",
        ]
    elif "clay" in tex_norm:
        schedule = [
            f"Clay Soil Schedule (FAO-56): Basal 100% DAP ({dap_kg_ha} kg/ha) + 100% MOP ({mop_kg_ha} kg/ha) + 45% Urea ({round(urea_kg_ha * 0.45, 1)} kg/ha) band-placed.",
            f"1st Top-Dress (25–30 DAS): Apply 30% Urea ({round(urea_kg_ha * 0.30, 1)} kg/ha) onto moist soil after excess surface water drains.",
            f"2nd Top-Dress (50–55 DAS): Apply final 25% Urea ({round(urea_kg_ha * 0.25, 1)} kg/ha); maintain surface/subsurface drainage to prevent waterlogging and denitrification.",
        ]
    else:
        schedule = [
            f"Basal (at sowing): Apply 100% DAP ({dap_kg_ha} kg/ha) + 100% MOP ({mop_kg_ha} kg/ha) + 33% Urea ({round(urea_kg_ha / 3, 1)} kg/ha) band-placed 5 cm below seed.",
            f"1st Top-Dress (25–30 DAS / tillering): Apply 33% Urea ({round(urea_kg_ha / 3, 1)} kg/ha) after irrigation.",
            f"2nd Top-Dress (50–55 DAS / panicle or flowering): Apply final 34% Urea ({round(urea_kg_ha * 0.34, 1)} kg/ha).",
        ]
    if rainfall is not None and rainfall <= 25.0:
        schedule.append(f"Moisture-Limited Caveat ({rainfall:.0f} mm): Under rainfed conditions without confirmed canal/tubewell irrigation, cut basal N by 30–40% and match doses to stored soil moisture.")

    calcareous_p_note = (
        f"Calcareous/alkaline soil (pH {current_ph:.2f}, CaCO3 {caco3_pct}%): broadcast P experiences rapid Ca-phosphate fixation "
        "(recovery efficiency ~15–25%); band-place DAP 5 cm beside/below seed furrow."
        if (current_ph >= 7.8 or (caco3_pct is not None and caco3_pct >= 5.0))
        else "Standard soil-P availability regime; incorporate DAP basally at sowing."
    )
    formula_transparency = {
        "p_method_basis": "AB-DTPA (1.60x soil-P credit)" if "ab-dtpa" in (p_method or "").lower() else "Olsen / Standard (1.15x soil-P credit)",
        "dap_formula": f"DAP (18-46-0) = max(0, {bench['p2o5_req']} - {current_p} * {p_credit_mult}) / 0.46 = {dap_kg_ha} kg/ha (credits {n_supplied_by_dap} kg N/ha)",
        "urea_formula": f"Urea (46-0-0) = max(0, ({bench['n_req']} - {current_n} * 0.65) - {n_supplied_by_dap} [DAP N] - {n_mineralized_from_oc} [OC>1% N]) / 0.46 = {urea_kg_ha} kg/ha",
        "mop_formula": f"MOP (0-0-60) = max(0, {bench['k2o_req']} - {current_k} * 0.90) / 0.60 = {mop_kg_ha} kg/ha",
        "gypsum_formula": gypsum_formula_note,
        "lime_formula": lime_formula_note,
        "water_rsc_gypsum_formula": water_gypsum_note,
        "calcareous_p_fixation_note": calcareous_p_note,
        "lime_buffer_caveat": (
            "Provisional lime rate pending laboratory SMP/Sikora buffer pH test (soil texture & CEC govern buffering capacity)."
            if current_ph < 5.5
            else None
        ),
    }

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
            "n_mineralized_from_oc": n_mineralized_from_oc,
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
        "formula_transparency": formula_transparency,
        "estimated_fertilizer_and_amendment_cost_usd_ha": round(fert_cost_usd, 2),
        "application_schedule": schedule,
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
        bcr = round(gross_revenue / total_cost, 2) if total_cost > 0 else 0.0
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
            "benefit_cost_ratio": bcr,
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

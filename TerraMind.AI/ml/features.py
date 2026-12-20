from __future__ import annotations
import hashlib
from typing import Any
import numpy as np
import pandas as pd
SOIL_TEXTURES = ["Loamy", "Clay", "Sandy", "Silty", "Alluvial"]
SEASONS = ["Kharif", "Rabi", "Zaid", "Perennial"]
RAW_NUMERIC_COLUMNS = [
    "N",
    "P",
    "K",
    "temperature",
    "humidity",
    "ph",
    "rainfall",
    "ec",
    "organic_carbon",
]
ENGINEERED_COLUMNS = [
    "np_ratio",
    "nk_ratio",
    "pk_ratio",
    "npk_total",
    "aridity_index",
    "ph_deviation",
    "salinity_alkalinity_stress",
    "nutrient_balance_idx",
]
CATEGORICAL_COLUMNS = ["soil_texture", "season"]
FEATURE_DISPLAY_NAMES = {
    "N": "Nitrogen (N)",
    "P": "Phosphorus (P)",
    "K": "Potassium (K)",
    "temperature": "Temperature (°C)",
    "humidity": "Relative Humidity (%)",
    "ph": "Soil pH",
    "rainfall": "Annual Rainfall (mm)",
    "ec": "Electrical Conductivity (dS/m)",
    "organic_carbon": "Organic Carbon (%)",
    "np_ratio": "N:P Ratio",
    "nk_ratio": "N:K Ratio",
    "pk_ratio": "P:K Ratio",
    "npk_total": "Total NPK Index",
    "aridity_index": "Moisture-Aridity Index",
    "ph_deviation": "pH Deviation from Neutral",
    "salinity_alkalinity_stress": "Salinity-Alkalinity Stress",
    "nutrient_balance_idx": "Nutrient Balance Score",
    "texture_code": "Soil Texture Class",
    "season_code": "Cropping Season",
}
MODEL_FEATURE_COLUMNS = (
    RAW_NUMERIC_COLUMNS
    + ENGINEERED_COLUMNS
    + ["texture_code", "season_code"]
)
CROP_AGRONOMY_PRIORS: dict[str, dict[str, Any]] = {
    "rice": {"season": "Kharif", "texture": "Clay", "ec_mean": 1.1, "oc_mean": 0.92},
    "maize": {"season": "Kharif", "texture": "Loamy", "ec_mean": 0.9, "oc_mean": 0.78},
    "chickpea": {"season": "Rabi", "texture": "Loamy", "ec_mean": 1.2, "oc_mean": 0.62},
    "kidneybeans": {"season": "Kharif", "texture": "Loamy", "ec_mean": 0.8, "oc_mean": 0.75},
    "pigeonpeas": {"season": "Kharif", "texture": "Sandy", "ec_mean": 1.1, "oc_mean": 0.58},
    "mothbeans": {"season": "Zaid", "texture": "Sandy", "ec_mean": 1.8, "oc_mean": 0.42},
    "mungbean": {"season": "Zaid", "texture": "Loamy", "ec_mean": 1.0, "oc_mean": 0.68},
    "blackgram": {"season": "Kharif", "texture": "Clay", "ec_mean": 1.2, "oc_mean": 0.70},
    "lentil": {"season": "Rabi", "texture": "Alluvial", "ec_mean": 1.1, "oc_mean": 0.65},
    "pomegranate": {"season": "Perennial", "texture": "Loamy", "ec_mean": 1.9, "oc_mean": 0.60},
    "banana": {"season": "Perennial", "texture": "Alluvial", "ec_mean": 0.9, "oc_mean": 1.05},
    "mango": {"season": "Perennial", "texture": "Alluvial", "ec_mean": 1.0, "oc_mean": 0.85},
    "grapes": {"season": "Perennial", "texture": "Loamy", "ec_mean": 1.5, "oc_mean": 0.74},
    "watermelon": {"season": "Zaid", "texture": "Sandy", "ec_mean": 1.3, "oc_mean": 0.55},
    "muskmelon": {"season": "Zaid", "texture": "Sandy", "ec_mean": 1.4, "oc_mean": 0.58},
    "apple": {"season": "Perennial", "texture": "Loamy", "ec_mean": 0.7, "oc_mean": 1.10},
    "orange": {"season": "Perennial", "texture": "Loamy", "ec_mean": 1.0, "oc_mean": 0.88},
    "papaya": {"season": "Perennial", "texture": "Alluvial", "ec_mean": 0.9, "oc_mean": 0.95},
    "coconut": {"season": "Perennial", "texture": "Sandy", "ec_mean": 2.1, "oc_mean": 0.80},
    "cotton": {"season": "Kharif", "texture": "Clay", "ec_mean": 2.4, "oc_mean": 0.64},
    "jute": {"season": "Kharif", "texture": "Alluvial", "ec_mean": 0.8, "oc_mean": 1.02},
    "coffee": {"season": "Perennial", "texture": "Silty", "ec_mean": 0.6, "oc_mean": 1.25},
}
def engineer_soil_features(df: pd.DataFrame) -> pd.DataFrame:
    """Compute domain-engineered agronomic ratios and encode categorical features."""
    out = df.copy()
    if "ec" not in out.columns:
        out["ec"] = 1.2
    if "organic_carbon" not in out.columns:
        out["organic_carbon"] = 0.75
    if "soil_texture" not in out.columns:
        out["soil_texture"] = "Loamy"
    if "season" not in out.columns:
        out["season"] = "Kharif"
    for col in RAW_NUMERIC_COLUMNS:
        out[col] = pd.to_numeric(out[col], errors="coerce")
    out["np_ratio"] = out["N"] / (out["P"] + 1.0)
    out["nk_ratio"] = out["N"] / (out["K"] + 1.0)
    out["pk_ratio"] = out["P"] / (out["K"] + 1.0)
    out["npk_total"] = out["N"] + out["P"] + out["K"]
    out["aridity_index"] = out["rainfall"] / (out["temperature"] + 10.0)
    out["ph_deviation"] = (out["ph"] - 6.75).abs()
    out["salinity_alkalinity_stress"] = out["ec"] * np.maximum(0.0, out["ph"] - 7.0)
    out["nutrient_balance_idx"] = (
        np.minimum(out["N"] / 80.0, 1.5) * 0.40
        + np.minimum(out["P"] / 50.0, 1.5) * 0.30
        + np.minimum(out["K"] / 50.0, 1.5) * 0.30
    )
    texture_map = {name: idx for idx, name in enumerate(SOIL_TEXTURES)}
    season_map = {name: idx for idx, name in enumerate(SEASONS)}
    out["texture_code"] = (
        out["soil_texture"]
        .astype(str)
        .str.strip()
        .str.title()
        .map(texture_map)
        .fillna(0)
        .astype(float)
    )
    out["season_code"] = (
        out["season"]
        .astype(str)
        .str.strip()
        .str.title()
        .map(season_map)
        .fillna(0)
        .astype(float)
    )
    return out[MODEL_FEATURE_COLUMNS]
def build_soil_embedding_128d(
    scaled_features: np.ndarray,
    soil_texture: str,
    season: str,
    fertility_class: str,
    top_crop: str,
) -> list[float]:
    """
    Generate a deterministic, unit-L2-normalized 128-dimensional soil profile vector
    for PostgreSQL pgvector cosine similarity search (HNSW index).
    Combines standardized physicochemical signals, interaction harmonics, and categorical encodings.
    """
    vec = np.zeros(128, dtype=np.float32)
    n_feat = min(len(scaled_features), 19)
    vec[:n_feat] = np.clip(scaled_features[:n_feat], -5.0, 5.0) * 1.4
    for i in range(n_feat):
        val = float(scaled_features[i])
        vec[19 + i] = np.tanh(val * 0.7)
        vec[38 + i] = np.sin(val * 0.5) * 0.6
    for i in range(n_feat):
        val = float(scaled_features[i])
        vec[57 + i] = np.clip((val * val) / 10.0, 0.0, 2.0) * 0.4
    if soil_texture in SOIL_TEXTURES:
        vec[76 + SOIL_TEXTURES.index(soil_texture)] = 1.2
    if season in SEASONS:
        vec[81 + SEASONS.index(season)] = 1.2
    fertility_levels = [
        "Optimal",
        "Moderate",
        "Deficient",
        "Marginal / Saline-Sodic Risk",
    ]
    if fertility_class in fertility_levels:
        vec[86 + fertility_levels.index(fertility_class)] = 1.5
    seed_str = f"{top_crop.lower()}|{soil_texture.lower()}|{season.lower()}|{fertility_class.lower()}"
    digest = hashlib.sha256(seed_str.encode("utf-8")).digest()
    for idx in range(38):
        byte_val = digest[idx % len(digest)]
        vec[90 + idx] = ((byte_val / 255.0) * 2.0 - 1.0) * 0.35
    norm = float(np.linalg.norm(vec))
    if norm > 1e-8:
        vec = vec / norm
    return [round(float(x), 6) for x in vec]
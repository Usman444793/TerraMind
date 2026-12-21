from __future__ import annotations
import re
from typing import Any, Literal
from pydantic import BaseModel, Field, field_validator
XSS_PATTERN = re.compile(r"<\s*script|javascript:|on\w+\s*=", re.IGNORECASE)
class SoilSampleInput(BaseModel):
    nitrogen: float = Field(..., ge=0.0, le=400.0, description="Available Nitrogen (kg/ha)")
    phosphorus: float = Field(..., ge=0.0, le=300.0, description="Available Phosphorus (kg/ha)")
    potassium: float = Field(..., ge=0.0, le=400.0, description="Available Potassium (kg/ha)")
    temperature: float = Field(..., ge=-10.0, le=60.0, description="Ambient Temperature (°C)")
    humidity: float = Field(..., ge=0.0, le=100.0, description="Relative Humidity (%)")
    ph: float = Field(..., ge=2.5, le=11.5, description="Soil pH")
    rainfall: float = Field(..., ge=0.0, le=5000.0, description="Annual Rainfall (mm)")
    ec: float = Field(1.2, ge=0.0, le=25.0, description="Electrical Conductivity (dS/m)")
    organic_carbon: float = Field(0.75, ge=0.0, le=45.0, description="Organic Carbon (%) — mineral soils <12%, organic/peat Histosols >=12%")
    soil_texture: Literal["Loamy", "Clay", "Sandy", "Silty", "Alluvial"] = "Loamy"
    season: Literal["Kharif", "Rabi", "Zaid", "Perennial"] = "Kharif"
    region: str | None = Field(default=None, max_length=120)
    # Extended Laboratory Chemistry & Physical Parameters (EXPLICIT MISSINGNESS: None != 0!)
    sar: float | None = Field(default=None, ge=0.0, le=150.0, description="Sodium Adsorption Ratio (unitless)")
    esp_pct: float | None = Field(default=None, ge=0.0, le=100.0, description="Exchangeable Sodium Percentage (%)")
    cec_cmol_kg: float | None = Field(default=None, ge=0.0, le=120.0, description="Cation Exchange Capacity (cmol+/kg)")
    caco3_pct: float | None = Field(default=None, ge=0.0, le=80.0, description="Calcium Carbonate Equivalent (%)")
    calcium_cmol_kg: float | None = Field(default=None, ge=0.0, le=100.0)
    magnesium_cmol_kg: float | None = Field(default=None, ge=0.0, le=60.0)
    sulphur_mg_kg: float | None = Field(default=None, ge=0.0, le=500.0)
    zinc_mg_kg: float | None = Field(default=None, ge=0.0, le=100.0, description="DTPA Extractable Zinc (mg/kg)")
    iron_mg_kg: float | None = Field(default=None, ge=0.0, le=500.0, description="DTPA Extractable Iron (mg/kg)")
    boron_mg_kg: float | None = Field(default=None, ge=0.0, le=50.0, description="Hot-Water Extractable Boron (mg/kg)")
    sand_pct: float | None = Field(default=None, ge=0.0, le=100.0)
    silt_pct: float | None = Field(default=None, ge=0.0, le=100.0)
    clay_pct: float | None = Field(default=None, ge=0.0, le=100.0)
    bulk_density_g_cm3: float | None = Field(default=None, ge=0.4, le=2.4)
    soil_depth_cm: float | None = Field(default=None, ge=5.0, le=300.0)
    water_holding_capacity_pct: float | None = Field(default=None, ge=1.0, le=80.0)
    # Laboratory Analytical Methods & Provenance
    ph_method: str | None = Field(default=None, max_length=60)
    p_method: str | None = Field(default=None, max_length=60)
    k_method: str | None = Field(default=None, max_length=60)
    data_provenance: str | None = Field(default=None, max_length=80)
    # Irrigation Source & Water Quality (FAO Irrigation & Drainage Paper 29 / WAPDA Standards)
    irrigation_source: Literal["canal", "tubewell", "conjunctive", "drip", "sprinkler", "rainfed"] | None = Field(
        default=None, description="Irrigation supply type (canal, tubewell, conjunctive, drip, sprinkler, rainfed)"
    )
    water_ec_ds_m: float | None = Field(default=None, ge=0.0, le=20.0, description="Irrigation water ECw (dS/m)")
    water_sar: float | None = Field(default=None, ge=0.0, le=60.0, description="Irrigation water SARw (meq/L)^0.5")
    water_rsc_meq_l: float | None = Field(default=None, ge=0.0, le=25.0, description="Irrigation water Residual Sodium Carbonate RSC (meq/L)")
    @field_validator("region")
    @classmethod
    def reject_xss_in_region(cls, v: str | None) -> str | None:
        if v is not None and XSS_PATTERN.search(v):
            raise ValueError("Potentially unsafe markup detected in region field.")
        return v.strip() if v else v
class BatchPredictRequest(BaseModel):
    samples: list[SoilSampleInput] = Field(..., min_length=1, max_length=250)
class AdvisoryRequest(BaseModel):
    soil_sample: SoilSampleInput
    question: str | None = Field(default=None, max_length=800)
    language: Literal["en", "ur"] = "en"
    currency: Literal["PKR", "USD"] = "PKR"
    target_crop: str | None = Field(default=None, max_length=40)
    environmental_telemetry: dict[str, Any] | None = None
    @field_validator("question")
    @classmethod
    def reject_xss_in_question(cls, v: str | None) -> str | None:
        if v is not None and XSS_PATTERN.search(v):
            raise ValueError("Potentially unsafe markup detected in question field.")
        return v.strip() if v else v
    @field_validator("target_crop")
    @classmethod
    def clean_target_crop(cls, v: str | None) -> str | None:
        if v is None:
            return None
        cleaned = re.sub(r"[^a-zA-Z\s_-]", "", v).strip().lower()
        return cleaned or None
class GeoClimateRequest(BaseModel):
    latitude: float = Field(..., ge=-85.0, le=85.0)
    longitude: float = Field(..., ge=-180.0, le=180.0)
class DriftEvaluateRequest(BaseModel):
    samples: list[dict[str, Any]] = Field(..., min_length=1, max_length=1000)
class CropCandidate(BaseModel):
    crop: str
    confidence: float
    absolute_suitability_pct: float | None = None
    tie_band: str | None = None
    rank: int
    is_provisional: bool = False
    scientific_name: str | None = None
    mechanistic_suitability: float | None = None
    ml_signal: float | None = None
    primary_limiting_factor: str | None = None
    evidence_level: str | None = None
    threshold_source: str | None = None
    suitability_factors: dict[str, float] | None = None
class ShapAttribution(BaseModel):
    feature: str
    display_name: str
    raw_value: float
    shap_value: float
    direction: Literal["positive", "negative"]
class PredictionResponse(BaseModel):
    fertility_class: str
    fertility_confidence: float
    fertility_probabilities: dict[str, float]
    soil_health_score: float
    recommendation_status: str = "STANDARD"
    soil_constraints: dict[str, Any] = Field(default_factory=dict)
    top_crops: list[CropCandidate]
    shap_crop_attributions: list[ShapAttribution]
    shap_fertility_attributions: list[ShapAttribution]
    embedding_128d: list[float]
    ood_assessment: dict[str, Any]
    model_metadata: dict[str, Any]
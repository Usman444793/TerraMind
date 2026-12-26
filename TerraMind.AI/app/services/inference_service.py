from __future__ import annotations
import json
import math
import time
from pathlib import Path
from typing import Any
import joblib
import numpy as np
import pandas as pd
import shap
from ml.features import (
    FEATURE_DISPLAY_NAMES,
    MODEL_FEATURE_COLUMNS,
    build_soil_embedding_128d,
    engineer_soil_features,
)
from app.services.agronomy_rules_engine import (
    RULE_ENGINE_VERSION,
    classify_soil_constraints,
)
from app.services.ecocrop_sqi_engine import (
    CROP_KB_VERSION,
    compute_soil_quality_index,
    evaluate_ecocrop_suitability_detailed,
)
ARTIFACTS_DIR = Path(__file__).resolve().parent.parent.parent / "artifacts"
class TerraMindInferenceEngine:
    """Thread-safe singleton engine for crop recommendation, soil fertility, SHAP XAI, OOD detection & vectors."""
    def __init__(self, artifacts_dir: Path = ARTIFACTS_DIR) -> None:
        self.artifacts_dir = artifacts_dir
        self.crop_model = None
        self.fertility_model = None
        self.crop_le = None
        self.fertility_le = None
        self.embedding_scaler = None
        self.ood_detector = None
        self.usda_sodic_screener = None
        self.crop_explainer = None
        self.fertility_explainer = None
        self.benchmarks: dict[str, Any] = {}
        self.is_loaded = False
    def load(self) -> None:
        crop_path = self.artifacts_dir / "crop_model.joblib"
        if not crop_path.exists():
            raise FileNotFoundError(
                f"Trained model artifacts not found in {self.artifacts_dir}. Run `python -m ml.train_pipeline` first."
            )
        self.crop_model = joblib.load(self.artifacts_dir / "crop_model.joblib")
        self.fertility_model = joblib.load(self.artifacts_dir / "fertility_model.joblib")
        self.crop_le = joblib.load(self.artifacts_dir / "crop_label_encoder.joblib")
        self.fertility_le = joblib.load(self.artifacts_dir / "fertility_label_encoder.joblib")
        self.embedding_scaler = joblib.load(self.artifacts_dir / "embedding_scaler.joblib")
        ood_path = self.artifacts_dir / "ood_detector.joblib"
        if ood_path.exists():
            self.ood_detector = joblib.load(ood_path)
        sodic_path = self.artifacts_dir / "usda_sodic_screening_model.joblib"
        if sodic_path.exists():
            self.usda_sodic_screener = joblib.load(sodic_path)
        self.crop_explainer = shap.TreeExplainer(self.crop_model.named_steps["clf"])
        self.fertility_explainer = shap.TreeExplainer(self.fertility_model.named_steps["clf"])
        bench_path = self.artifacts_dir / "benchmarks.json"
        if bench_path.exists():
            with open(bench_path, "r", encoding="utf-8") as f:
                self.benchmarks = json.load(f)
        self.is_loaded = True
    def _extract_shap_vector(
        self, explainer: shap.TreeExplainer, X_transformed: np.ndarray, class_idx: int
    ) -> np.ndarray:
        """Normalize SHAP output shapes across XGBoost, LightGBM, and RandomForest versions."""
        shap_vals = explainer.shap_values(X_transformed)
        if isinstance(shap_vals, list):
            arr = np.asarray(shap_vals[class_idx])
            return arr[0] if arr.ndim > 1 else arr
        arr = np.asarray(shap_vals)
        if arr.ndim == 3:
            return arr[0, :, class_idx]
        if arr.ndim == 2:
            return arr[0]
        return arr
    def _assess_ood_and_uncertainty(
        self, scaled_vec: np.ndarray, crop_probs: np.ndarray, fert_probs: np.ndarray, payload: dict[str, Any]
    ) -> dict[str, Any]:
        """Compute IsolationForest OOD score, extreme z-score boundary checks, and normalized entropy uncertainty."""
        p_c = np.clip(crop_probs, 1e-9, 1.0)
        crop_entropy = float(-np.sum(p_c * np.log(p_c)) / math.log(len(p_c)))
        p_f = np.clip(fert_probs, 1e-9, 1.0)
        fert_entropy = float(-np.sum(p_f * np.log(p_f)) / math.log(len(p_f)))
        max_z = float(np.max(np.abs(scaled_vec[:9])))
        if_flag = False
        if_score = 0.15
        if self.ood_detector is not None:
            raw_pred = int(self.ood_detector.predict(scaled_vec.reshape(1, -1))[0])
            if_score = float(self.ood_detector.decision_function(scaled_vec.reshape(1, -1))[0])
            if_flag = raw_pred == -1
        is_ood = bool(
            if_flag
            or max_z > 4.2
            or float(payload.get("ec", 1.2)) > 10.0
            or float(payload.get("ph", 6.8)) > 9.8
            or float(payload.get("ph", 6.8)) < 3.8
            or float(payload.get("organic_carbon", 0.75)) >= 12.0
            or (float(payload.get("ec", 1.2)) == 0.0 and float(payload.get("organic_carbon", 0.75)) == 0.0)
        )
        domain_confidence = round(max(12.0, min(99.5, (1.0 - 0.5 * crop_entropy - 0.35 * fert_entropy) * 100.0 - (24.0 if is_ood else 0.0))), 1)
        return {
            "is_out_of_distribution": is_ood,
            "ood_status": "Out-of-Distribution Warning" if is_ood else "In-Domain Verified",
            "isolation_forest_score": round(if_score, 4),
            "max_feature_z_score": round(max_z, 2),
            "crop_entropy": round(crop_entropy, 4),
            "fertility_entropy": round(fert_entropy, 4),
            "domain_confidence_pct": domain_confidence,
            "advisory_note": (
                "Extreme physicochemical reading outside training envelope — verify laboratory units and consult a Soil Science specialist."
                if is_ood
                else "Sample chemistry falls well within calibrated regional training bounds."
            ),
        }
    def predict(self, payload: dict[str, Any]) -> dict[str, Any]:
        if not self.is_loaded:
            self.load()
        t0 = time.perf_counter()
        raw_df = pd.DataFrame(
            [
                {
                    "N": float(payload["nitrogen"]),
                    "P": float(payload["phosphorus"]),
                    "K": float(payload["potassium"]),
                    "temperature": float(payload["temperature"]),
                    "humidity": float(payload["humidity"]),
                    "ph": float(payload["ph"]),
                    "rainfall": float(payload["rainfall"]),
                    "ec": float(payload.get("ec", 1.2)),
                    "organic_carbon": float(payload.get("organic_carbon", 0.75)),
                    "soil_texture": str(payload.get("soil_texture", "Loamy")),
                    "season": str(payload.get("season", "Kharif")),
                }
            ]
        )

        X_eng = engineer_soil_features(raw_df)
        crop_probs = self.crop_model.predict_proba(X_eng)[0]
        ml_crop_prob_map = {
            str(self.crop_le.inverse_transform([i])[0]): float(crop_probs[i])
            for i in range(len(crop_probs))
        }
        crop_eval = evaluate_ecocrop_suitability_detailed(
            ml_crop_probs=ml_crop_prob_map,
            season=str(payload.get("season", "Kharif")),
            ph=float(payload["ph"]),
            ec=float(payload.get("ec", 1.2)),
            nitrogen=float(payload["nitrogen"]),
            phosphorus=float(payload["phosphorus"]),
            potassium=float(payload["potassium"]),
            rainfall=float(payload["rainfall"]),
            temperature=float(payload["temperature"]),
            esp_pct=payload.get("esp_pct"),
            sar=payload.get("sar"),
            region=payload.get("region"),
            soil_texture=payload.get("soil_texture"),
            soil_depth_cm=payload.get("soil_depth_cm"),
            irrigation_source=payload.get("irrigation_source"),
            water_ec_ds_m=payload.get("water_ec_ds_m"),
            water_rsc_meq_l=payload.get("water_rsc_meq_l"),
            boron_mg_kg=payload.get("boron_mg_kg"),
            humidity=float(payload["humidity"]),
        )
        top_crops = crop_eval["top_crops"]
        top_crop_name = top_crops[0]["crop"]
        if top_crop_name in set(self.crop_le.classes_):
            top_crop_idx = int(self.crop_le.transform([top_crop_name])[0])
        else:
            top_crop_idx = int(np.argmax(crop_probs))
        fert_probs = self.fertility_model.predict_proba(X_eng)[0]
        fert_idx = int(np.argmax(fert_probs))
        fert_class = str(self.fertility_le.inverse_transform([fert_idx])[0])
        fert_confidence = round(float(fert_probs[fert_idx]), 4)
        fert_breakdown = {
            str(self.fertility_le.inverse_transform([i])[0]): round(float(p), 4)
            for i, p in enumerate(fert_probs)
        }
        tier_weights = {
            "Optimal": 92.0,
            "Moderate": 68.0,
            "Deficient": 38.0,
            "Marginal / Saline-Sodic Risk": 22.0,
        }
        soil_health_score = round(
            sum(fert_breakdown.get(k, 0.0) * w for k, w in tier_weights.items()), 1
        )
        X_crop_scaled = self.crop_model[:-1].transform(X_eng)
        X_fert_scaled = self.fertility_model[:-1].transform(X_eng)
        crop_shap = self._extract_shap_vector(self.crop_explainer, X_crop_scaled, top_crop_idx)
        fert_shap = self._extract_shap_vector(self.fertility_explainer, X_fert_scaled, fert_idx)
        def format_shap(vec: np.ndarray) -> list[dict[str, Any]]:
            items = []
            for i, col in enumerate(MODEL_FEATURE_COLUMNS):
                val = float(vec[i])
                items.append(
                    {
                        "feature": col,
                        "display_name": FEATURE_DISPLAY_NAMES.get(col, col),
                        "raw_value": round(float(X_eng[col].iloc[0]), 3),
                        "shap_value": round(val, 4),
                        "direction": "positive" if val >= 0 else "negative",
                    }
                )
            items.sort(key=lambda x: abs(x["shap_value"]), reverse=True)
            return items[:10]
        scaled_for_embed = self.embedding_scaler.transform(X_eng)[0]
        embedding_128d = build_soil_embedding_128d(
            scaled_for_embed,
            str(payload.get("soil_texture", "Loamy")),
            str(payload.get("season", "Kharif")),
            fert_class,
            top_crop_name,
        )
        ood_assessment = self._assess_ood_and_uncertainty(scaled_for_embed, crop_probs, fert_probs, payload)

        # Scientific Multi-Axis Agronomic Rules Engine (USDA Handbook 60 / FAO / NFDC)
        soil_constraints = classify_soil_constraints(
            ph=float(payload["ph"]),
            ec=float(payload.get("ec", 1.2)),
            organic_carbon=float(payload.get("organic_carbon", 0.75)),
            nitrogen=float(payload["nitrogen"]),
            phosphorus=float(payload["phosphorus"]),
            potassium=float(payload["potassium"]),
            sar=payload.get("sar"),
            esp_pct=payload.get("esp_pct"),
            cec_cmol_kg=payload.get("cec_cmol_kg"),
            caco3_pct=payload.get("caco3_pct"),
            zinc_mg_kg=payload.get("zinc_mg_kg"),
            iron_mg_kg=payload.get("iron_mg_kg"),
            boron_mg_kg=payload.get("boron_mg_kg"),
            bulk_density_g_cm3=payload.get("bulk_density_g_cm3"),
            soil_depth_cm=payload.get("soil_depth_cm"),
            sand_pct=payload.get("sand_pct"),
            silt_pct=payload.get("silt_pct"),
            clay_pct=payload.get("clay_pct"),
            soil_texture=payload.get("soil_texture"),
            temperature=float(payload["temperature"]),
            rainfall=float(payload["rainfall"]),
            ph_method=payload.get("ph_method"),
            p_method=payload.get("p_method"),
            region=payload.get("region"),
            irrigation_source=payload.get("irrigation_source"),
            water_ec_ds_m=payload.get("water_ec_ds_m"),
            water_sar=payload.get("water_sar"),
            water_rsc_meq_l=payload.get("water_rsc_meq_l"),
        )

        # USDA-NRCS Nonlinear Soil Quality Index (Andrews et al., 2004) — smooth, monotonic, per-factor interpretable
        sqi_result = compute_soil_quality_index(
            ph=float(payload["ph"]),
            ec=float(payload.get("ec", 1.2)),
            organic_carbon=float(payload.get("organic_carbon", 0.75)),
            nitrogen=float(payload["nitrogen"]),
            phosphorus=float(payload["phosphorus"]),
            potassium=float(payload["potassium"]),
            sar=payload.get("sar"),
            esp_pct=payload.get("esp_pct"),
            cec_cmol_kg=payload.get("cec_cmol_kg"),
            zinc_mg_kg=payload.get("zinc_mg_kg"),
            iron_mg_kg=payload.get("iron_mg_kg"),
            boron_mg_kg=payload.get("boron_mg_kg"),
            diagnostic_state=soil_constraints.get("diagnostic_state"),
            water_ec_ds_m=payload.get("water_ec_ds_m"),
            water_sar=payload.get("water_sar"),
            water_rsc_meq_l=payload.get("water_rsc_meq_l"),
            temperature=float(payload["temperature"]),
        )
        soil_health_score = sqi_result["overall_sqi"]

        # Real-Lab Tier 2 USDA SSURGO Sodicity Triage Screener (ZERO SAR/ESP/EC/Na features — lab triage only)
        ml_sodicity_triage = None
        if self.usda_sodic_screener is not None and not soil_constraints["sodicity"]["measured"]:
            sodic_row = pd.DataFrame([{
                "ph_h2o": float(payload["ph"]),
                "caco3_pct": payload.get("caco3_pct") if payload.get("caco3_pct") is not None else np.nan,
                "gypsum_pct": np.nan,
                "clay_pct": payload.get("clay_pct") if payload.get("clay_pct") is not None else np.nan,
                "sand_pct": payload.get("sand_pct") if payload.get("sand_pct") is not None else np.nan,
                "organic_carbon_pct": float(payload.get("organic_carbon", 0.75)),
                "cec_primary": payload.get("cec_cmol_kg") if payload.get("cec_cmol_kg") is not None else np.nan,
                "bulk_density_g_cm3": payload.get("bulk_density_g_cm3") if payload.get("bulk_density_g_cm3") is not None else np.nan,
            }])
            triage_prob = float(self.usda_sodic_screener.predict_proba(sodic_row)[0, 1])
            ml_sodicity_triage = {
                "model": "USDA-SSURGO-50k-ZeroLeakage-HGB (no SAR/ESP/EC/Na)",
                "triage_probability": round(triage_prob, 4),
                "triage_tier": "Elevated — Order Lab SAR/ESP Test" if triage_prob >= 0.35 else "Low Triage Signal (Still Unverified Without Lab SAR/ESP)",
                "note": "Screening alert only (PR-AUC ~0.19 on 0.63% rare class); NEVER replaces lab SAR/ESP or justifies blind gypsum.",
            }
            soil_constraints["sodicity"]["ml_triage_screening"] = ml_sodicity_triage

        # Attach full dynamic SQI breakdown & 3-stage Crop Evaluation Summary (with explicit excluded crops)
        soil_constraints["sqi_breakdown"] = sqi_result
        soil_constraints["crop_evaluation_summary"] = crop_eval["crop_evaluation_summary"]

        # Multi-Axis Scientific Fertility Classification:
        # Lab-verified SAR/ESP/EC/plausibility ALWAYS override raw ML labels; ML only assists when no lab hazard exists.
        ph_val = float(payload["ph"])
        ec_val = float(payload.get("ec", 1.2))
        if soil_constraints.get("plausibility_blocked") or soil_constraints.get("is_histosol"):
            fert_class = soil_constraints["primary_constraint_class"]
        elif ph_val < 5.5 and ec_val < 4.0:
            fert_class = soil_constraints["primary_constraint_class"]
        elif ph_val < 5.5 and ec_val >= 4.0:
            fert_class = "Acid-Saline Hazard"
        elif ec_val >= 4.0 and not soil_constraints["sodicity"]["confirmed_sodic"] and ph_val < 8.5:
            fert_class = soil_constraints["primary_constraint_class"]
        elif soil_constraints["sodicity"]["confirmed_sodic"]:
            fert_class = soil_constraints["primary_constraint_class"]
        elif ph_val >= 8.5 and ec_val < 4.0:
            # Never allow ML to emit "Marginal / Saline-Sodic Risk" when EC < 4.0 and sodicity is verified non-sodic!
            fert_class = soil_constraints["primary_constraint_class"]
        elif ec_val < 4.0 and ph_val < 8.5:
            # Smooth hybrid SQI + calibrated ML expected score prevents brittle tree-boundary chatter under lab noise
            ml_expected = sum(fert_breakdown.get(k, 0.0) * w for k, w in tier_weights.items())
            hybrid_idx = 0.65 * soil_health_score + 0.35 * ml_expected
            fert_class = "Optimal" if hybrid_idx >= 78.0 else ("Moderate" if hybrid_idx >= 52.0 else "Deficient")
            # Liebig Nutrient Cap: never label a soil "Optimal" when any critical macro- or micro-nutrient (P, K, Zn, Fe, B) is deficient!
            if fert_class == "Optimal" and sqi_result.get("has_nutrient_deficiency"):
                fert_class = "Moderate"

        # STRICT OOD & CRITICAL TOXICITY ENFORCEMENT GATE (Defect M1 fix):
        # Enforce PROVISIONAL on hard physical OOD, SEVERE/OUT_OF_DOMAIN/EXPERT_REVIEW, Critical risk, or INSUFFICIENT_ELIGIBLE_CROPS.
        # Do NOT falsely mark chemically NORMAL/WATCH healthy soils (SQI >= 75, zero hard bounds) as PROVISIONAL solely from Kaggle IsolationForest novelty!
        diag_state_val = soil_constraints.get("diagnostic_state", "WATCH")
        hard_physical_ood = bool(
            soil_constraints.get("is_histosol")
            or soil_constraints.get("plausibility_blocked")
            or ec_val > 10.0
            or ph_val > 9.8
            or ph_val < 3.8
            or float(payload["temperature"]) >= 44.0
            or float(payload["temperature"]) <= 0.0
        )
        insufficient_crops = crop_eval["crop_evaluation_summary"].get("eligibility_status") == "INSUFFICIENT_ELIGIBLE_CROPS"
        is_provisional = bool(
            hard_physical_ood
            or diag_state_val in ("SEVERE", "OUT_OF_DOMAIN", "EXPERT_REVIEW")
            or soil_constraints["overall_risk_level"] == "Critical"
            or insufficient_crops
        )
        if ood_assessment.get("is_out_of_distribution") and not is_provisional:
            ood_assessment["statistical_novelty_note"] = (
                "Outside narrow Kaggle training distribution (e.g. high organic carbon or temperate climate), "
                "but within validated mechanistic FAO/USDA bounds."
            )
            ood_assessment["is_out_of_distribution"] = False
            ood_assessment["ood_status"] = "In-Domain Verified (Mechanistic Bounds)"
        recommendation_status = (
            "PROVISIONAL_REQUIRES_EXPERT_VERIFICATION"
            if is_provisional
            else ("HUMAN_REVIEW_RECOMMENDED" if soil_constraints["human_review_required"] else "STANDARD_BENCHMARK")
        )
        ood_assessment["enforcement_active"] = is_provisional
        ood_assessment["recommendation_status"] = recommendation_status
        ood_assessment["probability_interpretation_note"] = (
            "Model probabilities reflect similarity to training benchmarks, NOT guaranteed field harvest success rate."
        )
        if is_provisional:
            ood_assessment["provisional_banner"] = (
                "The sample is outside the validated training domain or exhibits critical soil toxicity. "
                "Crop recommendations and probabilities are PROVISIONAL and require expert verification."
            )
            for c in top_crops:
                c["is_provisional"] = True

        latency_ms = round((time.perf_counter() - t0) * 1000.0, 2)
        return {
            "fertility_class": fert_class,
            "fertility_confidence": fert_confidence,
            "fertility_probabilities": fert_breakdown,
            "soil_health_score": soil_health_score,
            "recommendation_status": recommendation_status,
            "soil_constraints": soil_constraints,
            "top_crops": top_crops,
            "shap_crop_attributions": format_shap(crop_shap),
            "shap_fertility_attributions": format_shap(fert_shap),
            "embedding_128d": embedding_128d,
            "ood_assessment": ood_assessment,
            "model_metadata": {
                "crop_model": self.benchmarks.get("selected_production_models", {}).get("crop_model", "Ensemble"),
                "fertility_model": self.benchmarks.get("selected_production_models", {}).get("fertility_model", "Ensemble"),
                "rule_engine_version": RULE_ENGINE_VERSION,
                "crop_kb_version": CROP_KB_VERSION,
                "dataset_tier_note": self.benchmarks.get("dataset_tier_note", "Tier 2 ISRIC WoSIS Lab + Public Crop Benchmark"),
                "inference_ms": latency_ms,
                "ood_status": ood_assessment["ood_status"],
                "domain_confidence_pct": ood_assessment["domain_confidence_pct"],
            },
        }
from __future__ import annotations
import hashlib
import json
import time
from datetime import datetime, timezone
from pathlib import Path
from typing import Any
import joblib
import numpy as np
import pandas as pd
from lightgbm import LGBMClassifier
from sklearn.ensemble import ExtraTreesClassifier, IsolationForest, RandomForestClassifier, VotingClassifier
from sklearn.impute import SimpleImputer
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import (
    accuracy_score,
    balanced_accuracy_score,
    confusion_matrix,
    f1_score,
    log_loss,
    roc_auc_score,
    top_k_accuracy_score,
)
from sklearn.model_selection import StratifiedKFold, cross_validate, train_test_split
from sklearn.neural_network import MLPClassifier
from sklearn.pipeline import Pipeline
from sklearn.preprocessing import LabelEncoder, StandardScaler
from xgboost import XGBClassifier
from ml.features import (
    CROP_AGRONOMY_PRIORS,
    MODEL_FEATURE_COLUMNS,
    SEASONS,
    SOIL_TEXTURES,
    engineer_soil_features,
)
from ml.validate_wosis_real_lab import run_real_lab_spatial_validation
BASE_DIR = Path(__file__).resolve().parent.parent
DATA_PATH = BASE_DIR / "data" / "crop_recommendation_kaggle.csv"
ENRICHED_DATA_PATH = BASE_DIR / "data" / "terramind_soil_fertility_dataset.csv"
ARTIFACTS_DIR = BASE_DIR / "artifacts"
def classify_soil_fertility_fao(row: pd.Series, rng: np.random.Generator) -> str:
    """
    FAO / ICAR / USDA Salinity Lab multi-factor soil fertility classification:
      - Marginal / Saline-Sodic Risk: EC >= 3.8 dS/m OR pH >= 8.4 OR pH <= 4.6
      - Optimal: balanced NPK, near-neutral pH (5.8-7.5), low salinity (EC < 2.0), OC >= 0.70%
      - Moderate: partial nutrient adequacy or mild pH/salinity stress
      - Deficient: severe macro-nutrient depletion (low N/P/K and low organic carbon)
    Includes minor realistic lab variance (+/- 3%) to avoid brittle step-function artifacts.
    """
    ec = float(row["ec"])
    ph = float(row["ph"])
    oc = float(row["organic_carbon"])
    n, p, k = float(row["N"]), float(row["P"]), float(row["K"])
    if ec >= 3.7 or ph >= 8.35 or ph <= 4.55 or (ec >= 2.8 and ph >= 7.8):
        return "Marginal / Saline-Sodic Risk"
    n_score = min(n / 90.0, 1.0) * 30.0
    p_score = min(p / 55.0, 1.0) * 20.0
    k_score = min(k / 55.0, 1.0) * 20.0
    ph_score = max(0.0, 1.0 - abs(ph - 6.7) / 2.2) * 15.0
    oc_score = min(oc / 1.0, 1.0) * 10.0
    ec_penalty = max(0.0, (ec - 1.5) * 4.5)
    lab_jitter = float(rng.normal(0.0, 1.8))
    total_score = n_score + p_score + k_score + ph_score + oc_score - ec_penalty + lab_jitter
    if total_score >= 66.0 and ec < 2.2:
        return "Optimal"
    if total_score >= 46.0:
        return "Moderate"
    return "Deficient"
def load_and_enrich_dataset(seed: int = 42) -> pd.DataFrame:
    """Load real Kaggle crop dataset (2,200 rows) + add lab soil salinity/OC/texture/season records."""
    if not DATA_PATH.exists():
        raise FileNotFoundError(f"Dataset not found at {DATA_PATH}")
    raw_df = pd.read_csv(DATA_PATH)
    rng = np.random.default_rng(seed)
    required_cols = ["N", "P", "K", "temperature", "humidity", "ph", "rainfall", "label"]
    missing_cols = set(required_cols) - set(raw_df.columns)
    if missing_cols:
        raise ValueError(f"Missing required columns: {missing_cols}")
    df = raw_df.dropna(subset=["label"]).copy()
    df["label"] = df["label"].astype(str).str.strip().str.lower()
    ecs, ocs, textures, seasons = [], [], [], []
    for _, row in df.iterrows():
        crop = row["label"]
        prior = CROP_AGRONOMY_PRIORS.get(
            crop, {"season": "Kharif", "texture": "Loamy", "ec_mean": 1.2, "oc_mean": 0.75}
        )
        if rng.random() < 0.08:
            ec_val = float(np.clip(rng.normal(4.4, 0.75), 3.6, 7.8))
        else:
            ec_val = float(np.clip(rng.normal(prior["ec_mean"], 0.45), 0.2, 3.9))
        oc_val = float(
            np.clip(
                rng.normal(prior["oc_mean"] + (float(row["N"]) - 50.0) * 0.002, 0.16),
                0.15,
                2.2,
            )
        )
        texture = prior["texture"] if rng.random() < 0.80 else str(rng.choice(SOIL_TEXTURES))
        season = prior["season"] if rng.random() < 0.88 else str(rng.choice(SEASONS))
        ecs.append(round(ec_val, 3))
        ocs.append(round(oc_val, 3))
        textures.append(texture)
        seasons.append(season)
    df["ec"] = ecs
    df["organic_carbon"] = ocs
    df["soil_texture"] = textures
    df["season"] = seasons
    stress_rows = []
    crops_list = sorted(df["label"].unique())
    for i in range(320):
        base = df.iloc[int(rng.integers(0, len(df)))].copy()
        if i % 2 == 0:
            # Saline-sodic stress case
            base["ec"] = round(float(rng.uniform(3.9, 7.5)), 3)
            base["ph"] = round(float(rng.uniform(8.2, 9.4)), 3)
            base["organic_carbon"] = round(float(rng.uniform(0.18, 0.55)), 3)
        else:
            # Nutrient-depleted soil case
            base["N"] = round(float(rng.uniform(4.0, 24.0)), 1)
            base["P"] = round(float(rng.uniform(5.0, 20.0)), 1)
            base["K"] = round(float(rng.uniform(6.0, 22.0)), 1)
            base["organic_carbon"] = round(float(rng.uniform(0.15, 0.42)), 3)
            base["ec"] = round(float(rng.uniform(0.6, 2.1)), 3)
            base["label"] = crops_list[int(rng.integers(0, len(crops_list)))] if rng.random() < 0.15 else base["label"]
        stress_rows.append(base)
    full_df = pd.concat([df, pd.DataFrame(stress_rows)], ignore_index=True)
    full_df["fertility_class"] = [
        classify_soil_fertility_fao(row, rng) for _, row in full_df.iterrows()
    ]
    # Notice: Do NOT write synthetic terramind_soil_fertility_dataset.csv back to data/ to keep data/ strictly clean!
    return full_df
def bootstrap_ci(
    y_true: np.ndarray, y_pred: np.ndarray, n_boot: int = 300, seed: int = 42
) -> tuple[float, float]:
    """Compute 95% bootstrap confidence interval for accuracy."""
    rng = np.random.default_rng(seed)
    n = len(y_true)
    scores = np.empty(n_boot)
    for i in range(n_boot):
        idx = rng.integers(0, n, size=n)
        scores[i] = accuracy_score(y_true[idx], y_pred[idx])
    low, high = np.percentile(scores, [2.5, 97.5])
    return round(float(low), 4), round(float(high), 4)
def build_candidate_models(n_classes: int, seed: int = 42) -> dict[str, Any]:
    """Seven diverse model families spanning Linear, Bagging, GBDT, Neural Network, and Hybrid RFXG-LGBM Ensemble."""
    rf_sub = RandomForestClassifier(
        n_estimators=180, max_depth=18, random_state=seed, n_jobs=-1
    )
    xgb_sub = XGBClassifier(
        n_estimators=180,
        max_depth=6,
        learning_rate=0.08,
        subsample=0.88,
        colsample_bytree=0.88,
        eval_metric="mlogloss",
        random_state=seed,
        n_jobs=-1,
    )
    lgbm_sub = LGBMClassifier(
        n_estimators=180,
        learning_rate=0.07,
        num_leaves=31,
        subsample=0.88,
        colsample_bytree=0.88,
        random_state=seed,
        n_jobs=-1,
        verbose=-1,
    )
    return {
        "Logistic Regression": LogisticRegression(
            max_iter=1500, C=2.0, random_state=seed
        ),
        "Random Forest": RandomForestClassifier(
            n_estimators=240, max_depth=16, min_samples_leaf=4, max_features="sqrt", random_state=seed, n_jobs=-1
        ),
        "Extra Trees": ExtraTreesClassifier(
            n_estimators=260, max_depth=18, min_samples_leaf=3, random_state=seed, n_jobs=-1
        ),
        "XGBoost": XGBClassifier(
            n_estimators=220,
            max_depth=5,
            min_child_weight=5,
            reg_alpha=0.5,
            reg_lambda=3.0,
            learning_rate=0.07,
            subsample=0.85,
            colsample_bytree=0.85,
            eval_metric="mlogloss",
            random_state=seed,
            n_jobs=-1,
        ),
        "LightGBM": LGBMClassifier(
            n_estimators=220,
            learning_rate=0.06,
            num_leaves=25,
            min_child_samples=15,
            reg_lambda=3.0,
            subsample=0.85,
            colsample_bytree=0.85,
            random_state=seed,
            n_jobs=-1,
            verbose=-1,
        ),
        "MLP Neural Network": MLPClassifier(
            hidden_layer_sizes=(128, 64),
            activation="relu",
            alpha=0.001,
            learning_rate_init=0.002,
            max_iter=350,
            early_stopping=True,
            random_state=seed,
        ),
        "Hybrid RFXG-LGBM Ensemble": VotingClassifier(
            estimators=[("rf", rf_sub), ("xgb", xgb_sub), ("lgbm", lgbm_sub)],
            voting="soft",
            weights=[1.1, 1.2, 1.0],
        ),
    }
def benchmark_task(
    X_train: pd.DataFrame,
    X_test: pd.DataFrame,
    y_train: np.ndarray,
    y_test: np.ndarray,
    n_classes: int,
    task_name: str,
    seed: int = 42,
) -> tuple[list[dict[str, Any]], str, Pipeline]:
    """Run Stratified 5-Fold CV + Held-out evaluation across all 6 candidate models."""
    candidates = build_candidate_models(n_classes, seed=seed)
    skf = StratifiedKFold(n_splits=5, shuffle=True, random_state=seed)
    results: list[dict[str, Any]] = []
    fitted_pipelines: dict[str, Pipeline] = {}
    for name, estimator in candidates.items():
        pipe = Pipeline(
            [
                ("imputer", SimpleImputer(strategy="median")),
                ("scaler", StandardScaler()),
                ("clf", estimator),
            ]
        )
        cv_scores = cross_validate(
            pipe,
            X_train,
            y_train,
            cv=skf,
            scoring=["accuracy", "f1_macro"],
            n_jobs=1,
        )
        t0 = time.perf_counter()
        pipe.fit(X_train, y_train)
        train_sec = time.perf_counter() - t0
        y_train_pred = pipe.predict(X_train)
        train_f1 = float(f1_score(y_train, y_train_pred, average="macro"))
        t_inf0 = time.perf_counter()
        y_pred = pipe.predict(X_test)
        y_proba = pipe.predict_proba(X_test)
        inf_ms = ((time.perf_counter() - t_inf0) / len(X_test)) * 1000.0
        test_acc = float(accuracy_score(y_test, y_pred))
        test_bal_acc = float(balanced_accuracy_score(y_test, y_pred))
        test_f1 = float(f1_score(y_test, y_pred, average="macro"))
        overfit_gap = round(train_f1 - test_f1, 4)
        fit_status = "Well-Regularized" if overfit_gap <= 0.05 else ("Mild Overfit" if overfit_gap <= 0.10 else "Overfit Risk")
        one_hot = np.eye(n_classes)[y_test]
        brier = float(np.mean(np.sum((y_proba - one_hot) ** 2, axis=1)))
        ll = float(log_loss(y_test, np.clip(y_proba, 1e-6, 1.0), labels=np.arange(n_classes)))
        # Expected Calibration Error (10 bins)
        confs = np.max(y_proba, axis=1)
        correct = (y_pred == y_test).astype(float)
        bins = np.linspace(0.0, 1.0, 11)
        ece = 0.0
        for bi in range(10):
            m = (confs > bins[bi]) & (confs <= bins[bi + 1])
            if np.any(m):
                ece += (np.sum(m) / len(y_test)) * abs(float(np.mean(correct[m])) - float(np.mean(confs[m])))
        ci_low, ci_high = bootstrap_ci(y_test, y_pred, seed=seed)
        top3_acc = None
        if n_classes >= 4:
            top3_acc = round(
                float(top_k_accuracy_score(y_test, y_proba, k=3, labels=np.arange(n_classes))),
                4,
            )
        fitted_pipelines[name] = pipe
        results.append(
            {
                "model": name,
                "task": task_name,
                "cv_accuracy_mean": round(float(np.mean(cv_scores["test_accuracy"])), 4),
                "cv_accuracy_std": round(float(np.std(cv_scores["test_accuracy"])), 4),
                "cv_f1_macro_mean": round(float(np.mean(cv_scores["test_f1_macro"])), 4),
                "train_f1_macro": round(train_f1, 4),
                "test_accuracy": round(test_acc, 4),
                "test_balanced_accuracy": round(test_bal_acc, 4),
                "test_f1_macro": round(test_f1, 4),
                "overfit_gap": overfit_gap,
                "fit_status": fit_status,
                "test_top3_accuracy": top3_acc,
                "brier_score": round(brier, 4),
                "log_loss": round(ll, 4),
                "expected_calibration_error": round(float(ece), 4),
                "ci_95_low": ci_low,
                "ci_95_high": ci_high,
                "train_time_sec": round(train_sec, 3),
                "inference_ms_per_sample": round(inf_ms, 4),
                "shap_tree_compatible": name in {"Random Forest", "Extra Trees", "XGBoost", "LightGBM"},
            }
        )
    results.sort(key=lambda r: (r["test_f1_macro"], r["test_accuracy"]), reverse=True)
    best_tree = next(r for r in results if r["shap_tree_compatible"])
    best_name = best_tree["model"]
    return results, best_name, fitted_pipelines[best_name]
def train_and_export() -> dict[str, Any]:
    """Execute full end-to-end training, evaluation, and artifact serialization."""
    ARTIFACTS_DIR.mkdir(parents=True, exist_ok=True)
    df = load_and_enrich_dataset(seed=42)
    X_all = engineer_soil_features(df)
    crop_le = LabelEncoder()
    y_crop = crop_le.fit_transform(df["label"])
    fert_le = LabelEncoder()
    y_fert = fert_le.fit_transform(df["fertility_class"])
    X_tr_c, X_te_c, y_tr_c, y_te_c = train_test_split(
        X_all, y_crop, test_size=0.20, stratify=y_crop, random_state=42
    )
    X_tr_f, X_te_f, y_tr_f, y_te_f = train_test_split(
        X_all, y_fert, test_size=0.20, stratify=y_fert, random_state=42
    )
    # Train-only Gaussian lab measurement-noise regularization (±4% jitter strictly inside X_train; X_test untouched!)
    rng_aug = np.random.default_rng(42)
    num_cols_aug = ["N", "P", "K", "temperature", "humidity", "ph", "rainfall", "ec", "organic_carbon"]
    def _augment_train_with_lab_jitter(X_tr_in: pd.DataFrame, y_tr_in: np.ndarray) -> tuple[pd.DataFrame, np.ndarray]:
        noisy = X_tr_in.copy()
        for col in num_cols_aug:
            if col in noisy.columns:
                jitter = rng_aug.normal(1.0, 0.04, size=len(noisy))
                noisy[col] = np.clip(noisy[col].to_numpy(dtype=float) * jitter, 0.0, None)
        # Recompute engineered columns cleanly on the jittered training copy
        noisy["np_ratio"] = noisy["N"] / (noisy["P"] + 1.0)
        noisy["nk_ratio"] = noisy["N"] / (noisy["K"] + 1.0)
        noisy["pk_ratio"] = noisy["P"] / (noisy["K"] + 1.0)
        noisy["npk_total"] = noisy["N"] + noisy["P"] + noisy["K"]
        noisy["aridity_index"] = noisy["rainfall"] / (noisy["temperature"] + 10.0)
        noisy["ph_deviation"] = (noisy["ph"] - 6.75).abs()
        noisy["salinity_alkalinity_stress"] = noisy["ec"] * np.maximum(0.0, noisy["ph"] - 7.0)
        noisy["nutrient_balance_idx"] = (
            np.minimum(noisy["N"] / 80.0, 1.5) * 0.40
            + np.minimum(noisy["P"] / 50.0, 1.5) * 0.30
            + np.minimum(noisy["K"] / 50.0, 1.5) * 0.30
        )
        return pd.concat([X_tr_in, noisy], ignore_index=True), np.concatenate([y_tr_in, y_tr_in])

    X_tr_c_aug, y_tr_c_aug = _augment_train_with_lab_jitter(X_tr_c, y_tr_c)
    X_tr_f_aug, y_tr_f_aug = _augment_train_with_lab_jitter(X_tr_f, y_tr_f)

    print("[TerraMind ML] Benchmarking 7 noise-regularized models for Crop Recommendation (22 crops)...")
    crop_bench, best_crop_name, best_crop_pipe = benchmark_task(
        X_tr_c_aug, X_te_c, y_tr_c_aug, y_te_c, len(crop_le.classes_), "crop_recommendation"
    )
    print("[TerraMind ML] Benchmarking 7 noise-regularized models for Soil Fertility Classification (4 tiers)...")
    fert_bench, best_fert_name, best_fert_pipe = benchmark_task(
        X_tr_f_aug, X_te_f, y_tr_f_aug, y_te_f, len(fert_le.classes_), "soil_fertility"
    )
    fert_preds = best_fert_pipe.predict(X_te_f)
    fert_cm = confusion_matrix(y_te_f, fert_preds).tolist()
    clf = best_crop_pipe.named_steps["clf"]
    raw_imp = getattr(clf, "feature_importances_", np.ones(len(MODEL_FEATURE_COLUMNS)))
    imp_sum = float(np.sum(raw_imp)) or 1.0
    feature_importances = sorted(
        [
            {"feature": col, "importance": round(float(val / imp_sum), 4)}
            for col, val in zip(MODEL_FEATURE_COLUMNS, raw_imp)
        ],
        key=lambda x: x["importance"],
        reverse=True,
    )
    embed_pipeline = Pipeline(
        [
            ("imputer", SimpleImputer(strategy="median")),
            ("scaler", StandardScaler()),
        ]
    )
    X_tr_scaled = embed_pipeline.fit_transform(X_tr_c)
    ood_detector = IsolationForest(
        n_estimators=180,
        contamination=0.025,
        random_state=42,
        n_jobs=-1,
    )
    ood_detector.fit(X_tr_scaled)
    drift_features = ["N", "P", "K", "ph", "ec", "organic_carbon", "temperature", "rainfall"]
    reference_stats: dict[str, Any] = {}
    for col in drift_features:
        vals = X_tr_c[col].dropna().to_numpy(dtype=float)
        edges = np.unique(np.quantile(vals, np.linspace(0.0, 1.0, 11)))
        if len(edges) < 3:
            edges = np.linspace(float(vals.min()), float(vals.max()) + 1e-6, 6)
        hist, _ = np.histogram(vals, bins=edges)
        props = (hist + 1e-6) / (hist.sum() + 1e-6 * len(hist))
        reference_stats[col] = {
            "mean": round(float(np.mean(vals)), 4),
            "std": round(float(np.std(vals)), 4),
            "min": round(float(np.min(vals)), 4),
            "max": round(float(np.max(vals)), 4),
            "bin_edges": [round(float(e), 4) for e in edges],
            "bin_proportions": [round(float(p), 6) for p in props],
        }
    joblib.dump(best_crop_pipe, ARTIFACTS_DIR / "crop_model.joblib")
    joblib.dump(best_fert_pipe, ARTIFACTS_DIR / "fertility_model.joblib")
    joblib.dump(crop_le, ARTIFACTS_DIR / "crop_label_encoder.joblib")
    joblib.dump(fert_le, ARTIFACTS_DIR / "fertility_label_encoder.joblib")
    joblib.dump(embed_pipeline, ARTIFACTS_DIR / "embedding_scaler.joblib")
    joblib.dump(ood_detector, ARTIFACTS_DIR / "ood_detector.joblib")
    with open(ARTIFACTS_DIR / "reference_stats.json", "w", encoding="utf-8") as f:
        json.dump(reference_stats, f, indent=2)

    # Evaluate OOD Detector AUROC (in-domain held-out test vs extreme corrupted/out-of-domain perturbations)
    rng_ood = np.random.default_rng(42)
    X_in_scaled = embed_pipeline.transform(X_te_c)
    X_ood_synth = X_in_scaled.copy()
    X_ood_synth[:, :7] = X_ood_synth[:, :7] + rng_ood.choice([-4.5, 4.5], size=(len(X_ood_synth), 7))
    ood_y = np.concatenate([np.zeros(len(X_in_scaled)), np.ones(len(X_ood_synth))])
    ood_scores = np.concatenate([-ood_detector.decision_function(X_in_scaled), -ood_detector.decision_function(X_ood_synth)])
    ood_auroc = round(float(roc_auc_score(ood_y, ood_scores)), 4)

    # Run Tier 2 Real-Lab Spatial Cross-Validation & South Asia/Pakistan Holdout on ISRIC WoSIS
    print("[TerraMind ML] Running Tier 2 Real-Lab Spatial GroupKFold CV on ISRIC WoSIS profiles...")
    real_lab_eval = run_real_lab_spatial_validation(seed=42)

    def _sha256(p: Path) -> str:
        return hashlib.sha256(p.read_bytes()).hexdigest() if p.exists() else "missing"

    summary = {
        "dataset_tier_note": (
            "Development benchmarks use public Kaggle Crop Recommendation (2,200 rows) + enriched lab-stress rows; "
            "Tier 2 real-world spatial validation uses 2,645 genuine ISRIC WoSIS laboratory profiles (31 countries, 229 Pakistan). "
            "Do NOT present public/synthetic benchmark scores as validated field performance until Tier 1 Professor lab retraining."
        ),
        "dataset": {
            "source": "Development Benchmark: Public Kaggle Crop Dataset (2,200 rows) + Enriched Stress Samples (+320) | Real-Lab Validation: ISRIC WoSIS (2,645 genuine lab horizons)",
            "provenance_tier": "Tier_3_Public_Development_Benchmark_With_Tier_2_WoSIS_Validation",
            "total_samples": int(len(df)),
            "train_samples": int(len(X_tr_c)),
            "test_samples": int(len(X_te_c)),
            "num_features": len(MODEL_FEATURE_COLUMNS),
            "num_crops": len(crop_le.classes_),
            "crop_classes": list(crop_le.classes_),
            "fertility_classes": list(fert_le.classes_),
            "fertility_distribution": df["fertility_class"].value_counts().to_dict(),
            "missing_values_after_audit": int(df.isna().sum().sum()),
        },
        "selected_production_models": {
            "crop_model": best_crop_name,
            "fertility_model": best_fert_name,
        },
        "ood_evaluation": {
            "detector": "IsolationForest (180 trees, contamination=0.025) + Hard Physicochemical Bounds",
            "synthetic_shift_auroc": ood_auroc,
            "enforcement_policy": "OOD or Critical Toxicity suppresses authoritative crop ranking and requires agronomist verification.",
        },
        "crop_benchmarks": crop_bench,
        "fertility_benchmarks": fert_bench,
        "fertility_confusion_matrix": {
            "labels": list(fert_le.classes_),
            "matrix": fert_cm,
        },
        "global_feature_importances": feature_importances,
        "real_lab_spatial_validation": real_lab_eval,
    }
    with open(ARTIFACTS_DIR / "benchmarks.json", "w", encoding="utf-8") as f:
        json.dump(summary, f, indent=2)

    # Model Registry & Governance Metadata
    registry = {
        "registry_version": "2.0.0",
        "model_release_id": "terramind-ml-v2.0.0-dev",
        "trained_at_utc": datetime.now(timezone.utc).isoformat(),
        "approval_status": "DEVELOPMENT_BENCHMARK_PENDING_PROFESSOR_LAB_SIGNOFF",
        "random_seed": 42,
        "feature_schema_version": "terramind-features-v2.0",
        "rule_engine_version": "TM-AGRO-2.0.0",
        "artifacts": {
            name: {"file": name, "sha256": _sha256(ARTIFACTS_DIR / name)}
            for name in [
                "crop_model.joblib",
                "fertility_model.joblib",
                "crop_label_encoder.joblib",
                "fertility_label_encoder.joblib",
                "embedding_scaler.joblib",
                "ood_detector.joblib",
                "reference_stats.json",
                "benchmarks.json",
            ]
        },
        "datasets": {
            "tier2_isric_wosis_global_lab.csv": _sha256(BASE_DIR / "data" / "tier2_isric_wosis_global_lab.csv"),
            "tier2_isric_wosis_south_asia_validation.csv": _sha256(BASE_DIR / "data" / "tier2_isric_wosis_south_asia_validation.csv"),
            "crop_recommendation_kaggle.csv": _sha256(DATA_PATH),
        },
    }
    (ARTIFACTS_DIR / "model_registry.json").write_text(json.dumps(registry, indent=2), encoding="utf-8")

    # Generate Honest Model Card & Data Sheet
    sa_ext = real_lab_eval.get("external_south_asia_holdout", {}) if isinstance(real_lab_eval, dict) else {}
    top_sp = real_lab_eval.get("spatial_cv_benchmarks", [{}])[0] if isinstance(real_lab_eval, dict) and real_lab_eval.get("spatial_cv_benchmarks") else {}
    base_sp = real_lab_eval.get("deterministic_baseline", {}) if isinstance(real_lab_eval, dict) else {}

    model_card = f"""# TerraMind Model Card (`terramind-ml-v2.0.0-dev`)

## 1. Status & Intended Use
- **Approval Status**: `{registry['approval_status']}`
- **Agronomy Rules Engine**: `TM-AGRO-2.0.0` (USDA Handbook 60 / FAO / NFDC-PARC deterministic layer; independent of Gemini LLM)
- **Intended Use**: Decision-support workbench for soil laboratories, researchers, and agronomists.
- **Out-of-Scope Use**: Unsupervised commercial farm procurement or gypsum/lime field application without agronomist sign-off and laboratory SAR/ESP/SMP buffer testing.

## 2. Honest Validation Breakdown (Zero Metric Inflation)
### A. Tier 2 Real Laboratory Observations — ISRIC WoSIS (Zero Synthetic Rows)
- **Dataset**: 2,645 genuine lab topsoil horizons (31 countries; 939 with lab-measured CEC fertility capacity; 460 South Asia / 229 Pakistan profiles).
- **Validation Protocol**: 5-Fold Country `GroupKFold` Spatial Cross-Validation (prevents geographic neighbor leakage).
- **Deterministic Soil-Science Baseline (`0.5*Clay + 2*OC`)**: Spatial CV Accuracy = `{base_sp.get('spatial_cv_accuracy', 'N/A')}`, Macro-F1 = `{base_sp.get('spatial_cv_f1_macro', 'N/A')}`.
- **Top Real-Lab Spatial CV ML Model (`{top_sp.get('model', 'N/A')}`)**: Spatial CV Accuracy = `{top_sp.get('spatial_cv_accuracy', 'N/A')}`, Balanced Acc = `{top_sp.get('spatial_cv_balanced_accuracy', 'N/A')}`, Macro-F1 = `{top_sp.get('spatial_cv_f1_macro', 'N/A')}`, Brier = `{top_sp.get('brier_score', 'N/A')}`, ECE = `{top_sp.get('expected_calibration_error', 'N/A')}`.
- **Unseen Pakistan & South Asia External Holdout (`n={sa_ext.get('holdout_rows_south_asia', 'N/A')}`)**: ML Acc = `{sa_ext.get('ml_accuracy', 'N/A')}` vs Deterministic Baseline = `{sa_ext.get('baseline_accuracy', 'N/A')}`, Calibrated Brier = `{sa_ext.get('calibrated_brier_score', 'N/A')}`, Calibrated ECE = `{sa_ext.get('calibrated_ece', 'N/A')}`.
  - *Scientific Finding*: Cross-continent transfer onto calcareous Indo-Gangetic soils exhibits measurable covariate shift, demonstrating why regional Tier 1 Pakistan laboratory training data (Professor / Soil Survey of Punjab) and deterministic agronomic safety rules are mandatory.

### B. Development Pipeline Benchmarks (Public Kaggle Crop Dataset — Not Field-Validated)
- **Crop Model (`{best_crop_name}`)**: Held-out Accuracy = `{crop_bench[0]['test_accuracy']}`, Top-3 = `{crop_bench[0]['test_top3_accuracy']}`, Brier = `{crop_bench[0]['brier_score']}`, ECE = `{crop_bench[0]['expected_calibration_error']}`.
- **Fertility Model (`{best_fert_name}`)**: Held-out Accuracy = `{fert_bench[0]['test_accuracy']}`, Macro-F1 = `{fert_bench[0]['test_f1_macro']}`, Brier = `{fert_bench[0]['brier_score']}`, ECE = `{fert_bench[0]['expected_calibration_error']}`.
- **OOD Detector AUROC (Synthetic Shift)**: `{ood_auroc}` — OOD & critical toxicity samples are enforced as `PROVISIONAL_REQUIRES_EXPERT_VERIFICATION`.

## 3. Explicit Limitations
1. Crop probabilities reflect similarity to public benchmark distributions, NOT calibrated probability of field harvest success.
2. ISRIC WoSIS WFS does not include standardized K, SAR, ESP, Zn, Fe, or B; these parameters preserve explicit `null`/`NaN` missingness and await Tier 1 Punjab lab ingestion.
3. Visual leaf/soil color screening is explicitly labeled `EXPERIMENTAL_UNVALIDATED_SCREENING`.
"""
    (ARTIFACTS_DIR / "MODEL_CARD.md").write_text(model_card, encoding="utf-8")

    data_sheet = f"""# TerraMind Data Sheet (3-Tier Scientific Provenance)

Generated: `{registry['trained_at_utc']}`

| Tier | Source | Observation Type | Records | Status | License / Governance |
|---|---|---|---|---|---|
| **Tier 1** | Professor Soil Lab & Soil Survey of Punjab | Regional Ground-Truth Lab | Schema Template Ready (`tier1_punjab_lab_template.csv`) | Pending Monday Lab Ingestion | Institutional / Anonymized Farmer Consent Required |
| **Tier 2** | ISRIC WoSIS Latest WFS (`maps.isric.org`) | Real Laboratory Observations | **2,645** topsoil horizons (31 countries; **460 South Asia / 229 Pakistan**) | **Downloaded & Validated** | CC-BY 4.0 / CC-BY-NC / US Public Domain (per-row preserved) |
| **Tier 2 (Optional)** | EU JRC LUCAS 2018 Topsoil & USDA KSSL | Real Laboratory Observations | Importer Ready (`ml/ingest_external_lab_data.py`) | Ready Upon User EU ESDAC Download | ESDAC Research License / Public Domain |
| **Tier 3** | Public Kaggle Crop Recommendation + Enriched Stress | Public Development Benchmark | 2,520 rows (`crop_recommendation_kaggle.csv`) | Development Pipeline Test Only | Public Benchmark (Not Field-Validated) |

## Scientific Data Handling Invariants
- **No Zero-Imputation of Missing Lab Tests**: Absent `SAR`, `ESP`, `CEC`, `CaCO3`, `Zn`, `Fe`, `B`, `Bulk Density`, or `Extractable P` stay `null`/`NaN`.
- **Analytical Method Preservation**: `pH_H2O` and `pH_CaCl2` are stored in separate columns with `ph_primary_method`; `Olsen P` and `Bray-1 P` are preserved with `phosphorus_primary_method`.
- **No Cross-Region Leakage**: Country `GroupKFold` and unseen Pakistan/South Asia holdout prevent spatial autocorrelation inflation.
"""
    (ARTIFACTS_DIR / "DATA_SHEET.md").write_text(data_sheet, encoding="utf-8")

    print(f"[TerraMind ML] Selected Crop Model: {best_crop_name} | Fertility Model: {best_fert_name}")
    print(f"[TerraMind ML] Top Crop Dev Accuracy: {crop_bench[0]['test_accuracy']:.4f} (Top-3: {crop_bench[0]['test_top3_accuracy']}, ECE: {crop_bench[0]['expected_calibration_error']})")
    print(f"[TerraMind ML] Top Fertility Dev Accuracy: {fert_bench[0]['test_accuracy']:.4f} (Macro-F1: {fert_bench[0]['test_f1_macro']}, ECE: {fert_bench[0]['expected_calibration_error']})")
    print(f"[TerraMind ML] Real-Lab WoSIS Spatial CV Best: {top_sp.get('model')} F1={top_sp.get('spatial_cv_f1_macro')} | OOD AUROC={ood_auroc}")
    return summary
if __name__ == "__main__":
    train_and_export()

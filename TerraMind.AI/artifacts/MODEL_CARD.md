# TerraMind Model Card (`terramind-ml-v2.0.0-dev`)

## 1. Status & Intended Use
- **Approval Status**: `DEVELOPMENT_BENCHMARK_PENDING_PROFESSOR_LAB_SIGNOFF`
- **Agronomy Rules Engine**: `TM-AGRO-2.0.0` (USDA Handbook 60 / FAO / NFDC-PARC deterministic layer; independent of Gemini LLM)
- **Intended Use**: Decision-support workbench for soil laboratories, researchers, and agronomists.
- **Out-of-Scope Use**: Unsupervised commercial farm procurement or gypsum/lime field application without agronomist sign-off and laboratory SAR/ESP/SMP buffer testing.

## 2. Honest Validation Breakdown (Zero Metric Inflation)
### A. Tier 2 Real Laboratory Observations — ISRIC WoSIS (Zero Synthetic Rows)
- **Dataset**: 2,645 genuine lab topsoil horizons (31 countries; 939 with lab-measured CEC fertility capacity; 460 South Asia / 229 Pakistan profiles).
- **Validation Protocol**: 5-Fold Country `GroupKFold` Spatial Cross-Validation (prevents geographic neighbor leakage).
- **Deterministic Soil-Science Baseline (`0.5*Clay + 2*OC`)**: Spatial CV Accuracy = `0.5728`, Macro-F1 = `0.5442`.
- **Top Real-Lab Spatial CV ML Model (`LightGBM (Regularized)`)**: Spatial CV Accuracy = `0.5719`, Balanced Acc = `0.5788`, Macro-F1 = `0.5729`, Brier = `0.5413`, ECE = `0.0942`.
- **Unseen Pakistan & South Asia External Holdout (`n=276`)**: ML Acc = `0.6486` vs Deterministic Baseline = `0.7319`, Calibrated Brier = `0.4728`, Calibrated ECE = `0.0962`.
  - *Scientific Finding*: Cross-continent transfer onto calcareous Indo-Gangetic soils exhibits measurable covariate shift, demonstrating why regional Tier 1 Pakistan laboratory training data (Professor / Soil Survey of Punjab) and deterministic agronomic safety rules are mandatory.

### B. Development Pipeline Benchmarks (Public Kaggle Crop Dataset — Not Field-Validated)
- **Crop Model (`XGBoost`)**: Held-out Accuracy = `0.9742`, Top-3 = `0.9821`, Brier = `0.0427`, ECE = `0.0205`.
- **Fertility Model (`XGBoost`)**: Held-out Accuracy = `0.9266`, Macro-F1 = `0.9307`, Brier = `0.1049`, ECE = `0.0169`.
- **OOD Detector AUROC (Synthetic Shift)**: `0.9835` — OOD & critical toxicity samples are enforced as `PROVISIONAL_REQUIRES_EXPERT_VERIFICATION`.

## 3. Explicit Limitations
1. Crop probabilities reflect similarity to public benchmark distributions, NOT calibrated probability of field harvest success.
2. ISRIC WoSIS WFS does not include standardized K, SAR, ESP, Zn, Fe, or B; these parameters preserve explicit `null`/`NaN` missingness and await Tier 1 Punjab lab ingestion.
3. Visual leaf/soil color screening is explicitly labeled `EXPERIMENTAL_UNVALIDATED_SCREENING`.

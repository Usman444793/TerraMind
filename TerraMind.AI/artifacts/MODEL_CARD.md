# TerraMind Model Card (`terramind-ml-v3.3.0-global`)

## 1. Status & Intended Use
- **Approval Status**: `DEVELOPMENT_BENCHMARK_PENDING_PROFESSOR_LAB_SIGNOFF`
- **Release Tag & Governance**: `v3.3.0-validation-governance` | Threshold Governance Registry `TM-GOV-3.3.0` ([threshold_governance.json](../data/threshold_governance.json)) covering 6 priority global regions and explicit separation of *Deterministic Rule Certainty* vs. *Statistical Model Confidence*
- **Agronomy Rules Engine**: `TM-AGRO-2.0.0` (USDA Handbook 60 / FAO-29 Leaching, Boron & Salt Drift / WAPDA RSC / NFDC-PARC deterministic layer; independent of Gemini LLM)
- **Crop Knowledge Base**: `TM-CROP-KB-3.2.0` — **45-crop** global biophysical Maas-Hoffman, USDA Handbook 60 ESP, FAO-29 Table 16 Boron, and FAO EcoCrop thermal/moisture registry (with 3-stage hard monthly+annual hydro-climatic eligibility, tropical chill exclusion, cool-temperate spring cereal physics, Liebig NPK/aridity ceilings, strict rank monotonicity, `INSUFFICIENT_ELIGIBLE_CROPS` gating, planting calendar context, absolute suitability, 3-tier viability & tie bands)
- **Intended Use**: Decision-support workbench for soil laboratories, researchers, and agronomists.
- **Out-of-Scope Use**: Unsupervised commercial farm procurement or gypsum/lime field application without agronomist sign-off and laboratory SAR/ESP/SMP buffer testing.

## 2. Honest Validation Breakdown (Zero Metric Inflation)
### A. Global Reference Soil Catalog vs. Model CV Training Subsets
- **Ingested Global Reference Profiles**: **269,656 profiles** compiled across ISRIC WoSIS (156 countries, direct laboratory profiles), USDA SSURGO (county soil-survey horizon estimates — note: predominantly representative horizon estimates rather than raw plot lab assays), and EU LUCAS topsoil surveys.
- **Per-Model CV Training Subsets**: Individual spatial-CV and sodicity-triage models evaluate on **40,000–50,000** clean labeled rows per task (not all 269,656 reference profiles simultaneously).
- **Tier 2 Real Laboratory Spatial-CV Benchmark — ISRIC WoSIS (Zero Synthetic Rows)**:
  - **Dataset**: 2,645 genuine lab topsoil horizons (31 countries; 939 with lab-measured CEC fertility capacity; 460 South Asia / 229 Pakistan profiles).
  - **Validation Protocol**: 5-Fold Country `GroupKFold` Spatial Cross-Validation (prevents geographic neighbor leakage).
  - **Deterministic Soil-Science Baseline (`0.5*Clay + 2*OC`)**: Spatial CV Accuracy = `57.28%`, Macro-F1 = `54.42%`.
  - **Top Real-Lab Spatial CV ML Model (`LightGBM Regularized`)**: Spatial CV Accuracy = `57.19%`, Balanced Acc = `57.88%`, Macro-F1 = `57.29%`, Brier = `0.5413`, ECE = `0.0942`.
  - **Cross-Regional Transfer Gap**: Unseen **South Asia / Pakistan WoSIS holdout (`n=276`)** ML Accuracy = `64.86%` (vs USDA state spatial benchmark `80.3%` and deterministic baseline `73.19%`; calibrated Brier `0.4728`, ECE `0.0962`).
  - *Scientific Finding*: Cross-continent transfer onto calcareous Indo-Gangetic soils exhibits measurable covariate shift, proving why deterministic USDA/FAO/NFDC agronomic safety rules govern all prescriptions and why Tier 1 local Punjab laboratory retraining with Professor sign-off is required prior to field deployment.

### B. Development Pipeline Benchmarks (Public Kaggle Crop Dataset — Not Field-Validated)
- **Crop Model (`XGBoost`, 22-class ML signal fused via neutral-prior Stage 3 into 29-crop biophysical engine)**: Held-out Accuracy = `97.22%` (`Hybrid Ensemble: 97.42%`), Top-3 = `98.21%`, Brier = `0.0417`, ECE = `0.0246`.
- **Fertility Model (`XGBoost`)**: Held-out Accuracy = `92.66%`, Macro-F1 = `93.07%`, Brier = `0.1049`, ECE = `0.0169`.
- **OOD Detector AUROC (Synthetic Shift)**: `0.9835` — OOD, Histosol (`OC >= 12%`), and critical toxicity samples are enforced as `OUT_OF_DOMAIN` / `EXPERT_REVIEW`.

### C. Independent Deterministic Agronomy Audits (Dimensions 1–4)
- **Dimension 1 (40-Case Soil Diagnosis)**: Post-fix **40/40** (`0` critical, `0` major).
- **Dimension 2 (40-Case Crop Ranking + 8 Sealed Holdouts)**: Post-fix **40/40** (`8/8` holdouts; Maas-Hoffman yield ceiling error <= 0.4 pts).
- **Dimension 3 (30 Hand-Calculated Fertilizer/Amendment Cases + 2 Bonus + 6 Sealed Holdouts)**:
  - Frozen Baseline (`dim3-baseline`, `cbf44b4`): **29/30** Core (`1` critical defect — Case 18 lime ignored CEC/Clay buffering), **2/2** Bonus, **6/6** Holdout.
  - Post-Fix (`v2.4.0-dim3-verified-prod`): **30/30** Core (`0` critical defects — CEC/texture-buffered lime, staged gypsum >5 t/ha, 9.0 kg/ha Borax ~1.0 kg B/ha, FAO-29 Boron tolerance & `AMEND-B-LEACH`, frost pulse exclusion, neutral ML prior for staple cereals), **2/2** Bonus (explicit `benefit_cost_ratio`), **6/6** Sealed Holdout.
- **Batch 2 Global & Edge-Case Audit (30 Scenarios, `T25`–`T54`) & Scientific Consistency Audit V2**:
  - Frozen Pre-Fix Baseline (`ea180a2`, `docs/TerraMind_Batch2_30Case_Honest_Audit.csv`): uncovered 8 real defects (`C1` monthly tropical AEZ & apple in Kerala, `C2` rank inversions, `C3` starvation/arid over-scoring, `M1` false Kaggle IsolationForest `PROVISIONAL` on healthy soils, `M2` false gypsum hold on mutually-confirmed extreme alkali, `M3` Boron/RSC/48 °C missing from SQI/OOD, `M4` 5 missing tropical crops & canola/humid-paddy calibration, `N1` Python/C# sodicity key name drift).
  - Post-Fix V3.2 (`v3.2.0-scientific-consistency-v2`, `docs/TerraMind_Batch2_30Case_PostFix_Audit.csv` & `TerraMind.AI/artifacts/scientific_consistency_audit_v2.json`): **30/30 verified** (`18 PASS`, `12 REVIEW` for expected severe/OOD hazards, **`0 WARNING`, `0 FAIL`**) by the independent mathematical consistency checker (`run_scientific_consistency_audit_v2.py`).
- **External Blind Validation Readiness (`V3.3`)**:
  - Standalone zero-leakage evaluator (`TerraMind.AI/scripts/evaluate_blind_external_dataset.py`) ready for unseen university/lab CSVs (`docs/TerraMind_Blind_External_Validation_Template.csv`), computing independent reference physics cross-checks, diagnosis/fertility precision-recall, Top-1/Top-3 agronomist agreement, Kendall's Tau / Spearman's rho, fertilizer MAE/RMSE, and Brier/ECE/reliability curves stratified by region and missing-data %.
  - Production deployment verification exposed via `GET /healthz`, `GET /api/system/version`, and `GET /metrics` (`git_commit`, `release_tag`, `rule_engine_version`, `crop_kb_version`, live request/5xx/latency telemetry).
- **Cross-Engine Parity & Mutation Testing**: **500/500** Python↔C# differential parity (`0` mismatches), **12/12** mutation kill score (`100%`), **2,000-soil** property test (`0` violations).

## 3. Explicit Limitations
1. Crop scores reflect **absolute biophysical suitability (0–100%) with explicit tie bands**, NOT calibrated probability of field harvest success.
2. ISRIC WoSIS WFS does not include standardized K, SAR, ESP, Zn, Fe, or B; these parameters preserve explicit `null`/`NaN` missingness and await Tier 1 Punjab lab ingestion.
3. Agricultural lime rates remain provisional pending laboratory SMP/Sikora buffer pH testing; reference fertilizer/crop prices (`NFDC-PARC-Punjab-Ref-2026Q1`) are static benchmarks, not a live mandi feed.
4. Visual leaf/soil color screening is explicitly labeled `EXPERIMENTAL_UNVALIDATED_SCREENING`.

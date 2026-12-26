# TerraMind V3.3 — External Blind Validation & Regional Calibration Protocol

> **Purpose**: Measure TerraMind's *real-world agronomic accuracy and statistical calibration* against independently collected laboratory soil samples, agronomist rankings, and observed field yields — completely sealed from model training, threshold tuning, and software development.

## 1. Rules for True Independent Validation
1. **Zero Data Leakage**: Do NOT tune thresholds, crop parameters, or ML weights on the external dataset before running the frozen baseline report.
2. **Preserve Missingness**: Leave unmeasured laboratory columns (`sar`, `esp_pct`, `cec_cmol_kg`, `zinc_mg_kg`, `iron_mg_kg`, `boron_mg_kg`, `water_ec_ds_m`, `water_rsc_meq_l`) **blank** — never fill missing lab tests with `0`.
3. **Record Laboratory Methods**: Always populate `ph_method` (`1:2.5 H2O`, `1:1 H2O`, `CaCl2`, `paste`) and `p_method` (`Olsen`, `AB-DTPA`, `Mehlich-3`, `Bray-1`, `CAL`).
4. **Geographic & Temporal Splits**: When collecting 500–1,000 samples, tag `subregion` (district) and `collection_date` so performance is evaluated across unseen districts and seasons.

## 2. How to Run the Blind Evaluator on Your Professor's CSV
1. Fill rows in [TerraMind_Blind_External_Validation_Template.csv](file:///d:/C%23%20codes/TerraMind/docs/TerraMind_Blind_External_Validation_Template.csv) (50–1,000 real lab records).
2. Run the standalone evaluator (zero edits to TerraMind engines):

```bash
"D:\C# codes\TerraMind\TerraMind.AI\.venv\Scripts\python.exe" "D:\C# codes\TerraMind\TerraMind.AI\scripts\evaluate_blind_external_dataset.py" --input path/to/professor_blind_lab_dataset.csv --output docs/TerraMind_V33_External_Validation_Report.json
```

## 3. Metrics Computed Automatically (No Synthetic Inflation)
| Validation Dimension | Exact Metrics Reported |
|---|---|
| **Independent Physics Reference Check** | Standalone re-computation (outside TerraMind's rule helpers) of Maas-Hoffman salinity yield, USDA Gapon ESP/SAR equilibrium, Schoonover Gypsum Requirement, and DAP 18% N credit — flags any drift > 1%. |
| **Soil Diagnosis & Fertility Accuracy** | Accuracy, Macro-F1, Per-Class Precision & Recall against `expert_diagnosis_state` and `expert_fertility_class`. |
| **Crop Ranking Validity** | Top-1 Agreement, Top-3 Hit Rate, Per-Crop Precision & Recall, **Kendall's Tau** and **Spearman's rho** against independent agronomist crop rankings (`expert_top1_crop`..`expert_top3_crop`) or observed yields. |
| **Fertilizer & Amendment Accuracy** | MAE and RMSE (kg/ha or t/ha) against `expert_urea_kg_ha`, `expert_dap_kg_ha`, `expert_mop_kg_ha`, `expert_gypsum_t_ha`, `expert_lime_t_ha`. |
| **True Statistical Calibration** | **Brier Score**, **Expected Calibration Error (ECE)**, **10-bin Reliability Diagram** table, plus calibration stratified by **Geographic Region** and **Missing-Data % tier** (`0%`, `1-25%`, `>25%`). |
| **Certainty vs. Confidence Separation** | Reports **Deterministic Rule Certainty** (`MEASURED_LAB_CONFIRMED` / `UNVERIFIED_MISSING` / `EXPERT_REVIEW`) separately from **Statistical Model Confidence** (`ECE` / `Brier`). |

## 4. Production Deployment Verification (Render)
Verify which exact commit, rule engine, and crop KB your live Render deployment is serving at any time:
- `GET https://<your-render-url>/healthz` → returns `git_commit`, `release_tag`, `rule_engine_version`, `crop_kb_version`, `crop_count`, and live uptime.
- `GET https://<your-render-url>/api/system/version` → returns full build provenance, live request/error/latency telemetry, and `uncertainty_disclosure`.
- `GET https://<your-render-url>/metrics` → Prometheus scrape endpoint for latency, request volume, and 4xx/5xx error tracking.

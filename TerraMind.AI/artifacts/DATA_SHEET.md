# TerraMind Data Sheet (3-Tier Scientific Provenance)

Generated: `2026-12-20T16:48:46.941143+00:00`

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

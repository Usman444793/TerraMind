# TerraMind V3.1 — Production Operations & Independent Scientific Validation Guide

**Release Baseline:** `v3.1.0-industrial-final` | **Rules:** `TM-AGRO-2.0.0` | **Crop KB:** `TM-CROP-KB-3.0.0` (40 Global Crops) | **Data Schema:** `TM-DATA-V3.1.0`

---

## 1. Six Strictly Separated Versioned Dataset Collections

Defined in `TerraMind.AI/data/v3_collections/schema_manifest.json` and enforced by `TerraMind.AI/app/services/dataset_registry_v3.py`:

| Collection | Purpose | Ground Truth? | Hard Anti-Leakage Guard |
| :--- | :--- | :---: | :--- |
| `soil_lab_observations` | Direct laboratory soil assays (WoSIS, EU LUCAS, University Lab) | Yes | Rejects SoilGrids / GAEZ / synthetic rows; requires `extraction_method_p` whenever P is populated |
| `soil_spatial_predictions` | Gridded ML layers (SoilGrids 2.0 250 m / 1 km) | **No** | Spatial covariates & gap-filling ONLY — never evaluated as lab truth |
| `climate_observations` | NASA POWER, CHIRPS 0.05°, synoptic weather | Yes | Coordinates, date, units, QC flag mandatory |
| `crop_suitability_reference` | FAO GAEZ v5 / EcoCrop modeled suitability | **No** | Tagged `is_modeled_reference = true` — never treated as harvest ground truth |
| `crop_yield_observations` | Actual harvested yield (`t/ha`) paired with soil assays | Yes | Rejects GAEZ / EcoCrop / synthetic rows; separate objective from suitability |
| `fertilizer_response_trials` | Controlled control-vs-treated N/P/K/Gypsum/Lime field trials | Yes | Rejects rule-generated/synthetic rows |

### Validate Any Incoming Real-World Dataset Before Ingestion
```bash
python -c "from app.services.dataset_registry_v3 import validate_v3_collection_csv; import json; print(json.dumps(validate_v3_collection_csv('soil_lab_observations', 'path/to/professor_lab.csv'), indent=2))"
```

---

## 2. Independent Evaluation & Confidence Sensitivity Protocol

1. **One-at-a-Time (OAT) Confidence Sensitivity Audit** (verifies Diagnosis, Crop Fit, and Fertilizer confidences respond monotonically to real uncertainty drivers):
   ```bash
   python TerraMind.AI/scripts/run_v3_independent_evaluation.py
   ```
2. **Real-World Crop Yield & Ranking Evaluation** (computes Top-1 Accuracy, Top-3 Recall, NDCG@3, Macro-F1, Yield MAE/RMSE `t/ha`, Brier Score, and 5-bin ECE):
   ```bash
   python TerraMind.AI/scripts/run_v3_independent_evaluation.py --yield-csv path/to/crop_yield_observations.csv
   ```
3. **Live In-App Phase 5 Field Validation**:
   - Farmers / researchers log actual harvested yield, post-season lab pH/EC/ESP, and blind agronomist verdicts via `POST /api/v1/soil-samples/{id}/feedback`.
   - Live MAE, RMSE, Top-1/Top-3 match, Brier Score, ECE, and post-season `ΔEC` are served at `GET /api/v1/soil-samples/validation-metrics` and exported CSV-injection-safely via `GET /api/v1/soil-samples/validation-outcomes.csv`.

---

## 3. Production Reliability, Monitoring & Rollback Runbook (Render + Neon)

| Operational Control | Endpoint / Mechanism | Target / Procedure |
| :--- | :--- | :--- |
| **Liveness / Health Probe** | `GET /healthz` | HTTP `200 OK`, JSON `{ status: "ok", service: "TerraMind.Server" }` |
| **Prometheus Telemetry** | `GET /metrics` | Track p50/p95/p99 latency, 4xx/5xx rates, OOD trigger rate |
| **Data Drift Monitoring** | `GET /api/v1/models/drift` | Alert when Population Stability Index (PSI) > `0.25` |
| **Database Backups & PITR** | Neon Serverless PostgreSQL (`ap-southeast-1`) | Automated continuous WAL history (Point-in-Time Restore via Neon Console → Branches → Restore from timestamp); verify monthly by branching & running `SELECT COUNT(*) FROM "SoilSamples"` |
| **Schema Upgrades** | Startup `MigrateAsync` + idempotent `PgVectorStoreHelper.EnsurePgVectorSchemaAsync` | Zero-downtime additive `ADD COLUMN IF NOT EXISTS` on boot |
| **Application Rollback** | Git tags (`v2.5.0`, `v2.6.0`, `v3.0.0`, `v3.1.0`) + Render Deploy History | In Render Dashboard → Events → click **Rollback to this deploy** on last verified green image |
| **Secrets Hygiene** | Environment variables ONLY (`ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Security__AtRestEncryptionKeyBase64`, `Gemini__ApiKey`, OAuth secrets) | Never commit `appsettings.json` or `.env`; rotate JWT/AES keys via staged dual-key migration |

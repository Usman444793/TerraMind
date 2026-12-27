# TerraMind V4 — Global Soil Intelligence, LIMS & Precision Crop Advisory Platform

> **Group No. 7 — Soil Fertility Classification & Crop Recommendation System**  
> **Team Members:** Amna Rehman (Leader), Hadia Imran, Maham Munir, Sibgha Mushtaq, M. Talal, Tayyaba, Samra Khalid, M. Haris, Momina Imran, M. Usman Amjad  
> **Live Production App:** [https://terramind-922g.onrender.com](https://terramind-922g.onrender.com/) | **Live Health & Telemetry:** [/healthz](https://terramind-922g.onrender.com/healthz) · [/api/system/version](https://terramind-922g.onrender.com/api/system/version)  
> **Release:** `v4.0.0-production-intelligence` | **Rules:** `TM-AGRO-2.0.0` | **Crop KB:** `TM-CROP-KB-3.2.0` (**45 Global Crops**) | **Governance:** `TM-GOV-3.3.0`  
> **Complete V4 Documentation & Viva Guide:** [TerraMind_Complete_Documentation_and_Viva_Guide_v4.docx](docs/TerraMind_Complete_Documentation_and_Viva_Guide_v4.docx) | **External Validation Protocol:** [TERRAMIND_V33_EXTERNAL_VALIDATION_PROTOCOL.md](docs/TERRAMIND_V33_EXTERNAL_VALIDATION_PROTOCOL.md)

**TerraMind V4** is a 100% free-stack, end-to-end **Laboratory Information Management System (LIMS) + Precision Agriculture Decision-Support Platform** deployed on **Render (Docker)** + **Neon Serverless PostgreSQL (`pgvector`)**. It combines real laboratory soil chemistry, live **10-year NASA POWER seasonal climatology (GDD & rainfall variability)**, **ISRIC SoilGrids 2.0** geospatial context (strictly isolated from measured lab values), a **45-crop FAO EcoCrop + Maas-Hoffman + USDA Handbook 60 + FAO-29** physics-governed suitability engine, calibrated ML with **SHAP TreeExplainer**, **tamper-evident SHA-256 QR QuestPDF reports & JSON Reproducible Audit Bundles**, live **p50/p95/p99 production observability**, and grounded **English / Urdu (`اردو`)** **Google Gemini (`gemini-2.5-flash`) + FastMCP** advisory.

---

## 1. System Architecture

| Layer | Technology Stack | Core V4 Capabilities |
|---|---|---|
| **Frontend PWA** | React 19, Vite 8, `Schibsted Grotesk` + `Commissioner` + `Source Code Pro` + `Noto Sans Arabic`, Leaflet, Service Worker (`v4`) | Emerald + Obsidian Bento UI (Dark & Light Mode), Slide-Over Soil Input Modal, 45-crop absolute suitability + tie-band + `INSUFFICIENT_ELIGIBLE_CROPS` badges, live **10-Year NASA Seasonal GDD** & **ISRIC SoilGrids 2.0 (Modelled — Never Overwrites Lab)** strip, 7-Day Spray & Urea Planner, Interactive What-If Simulator, 3-Season Crop Rotation & Harvest Outcome Log, Street/Satellite Leaflet GPS Plot Map, Offline Rural PWA Queue, Bilingual EN/اردو + Voice + WhatsApp Share, one-click **Audit JSON** & **QuestPDF** downloads, `/verify/:sampleCode` certificate page. |
| **Enterprise API** | ASP.NET Core (`.NET 10`), C#, Entity Framework Core, QuestPDF | Protected REST Controllers, HS512 JWT + Rotating Refresh Tokens with reuse-attack family revocation, **Google / Microsoft / Meta** OAuth 2.0, **RFC 6238 QR TOTP 2FA** + 8 one-time recovery codes, **AES-256-GCM** at-rest encryption, strict per-account tenant isolation, full C# mirror of `TM-AGRO-2.0.0` & `TM-CROP-KB-3.2.0`, **`GET /healthz`**, **`GET /api/system/version`** (live `git_commit`, `p50/p95/p99` latency, AI fallback rate, unusual lab inputs, DB latency), **`GET /metrics`** (Prometheus), and **`GET /api/v1/soil-samples/{id}/audit-bundle`** (canonical SHA-256 reproducible JSON). |
| **Database & Vectors** | PostgreSQL 18 (Local or **Neon Serverless**) + `pgvector` (`HNSW vector_cosine_ops`) | User accounts, AES-256-GCM encrypted soil lab records, LIMS batch ingestion, post-harvest feedback & empirical calibration logs, security audit trails, and 128D unit-normalized agronomic vectors for semantic Soil Twin matching. |
| **Scientific AI & XAI** | Python 3.14, FastAPI, Scikit-Learn, XGBoost, LightGBM, SHAP, IsolationForest | **45-crop** 3-stage biophysical suitability engine (`TM-CROP-KB-3.2.0`), 6-state diagnostic gate (`NORMAL` / `WATCH` / `CONSTRAINED` / `SEVERE` / `EXPERT_REVIEW` / `OUT_OF_DOMAIN`), USDA-NRCS nonlinear SQI, live SHAP TreeExplainer, PSI data-drift telemetry, `TM-GOV-3.3.0` threshold governance registry (`6` global regions), and standalone real-lab/external blind validation & calibration harnesses. |
| **Agronomy & GenAI** | `TM-AGRO-2.0.0` Rules Engine + FastMCP (6 Free Tools) + Google Gemini (`gemini-2.5-flash`) | Independent acidity/salinity/sodicity/boron/thermal classification, CEC/texture-buffered lime, staged Schoonover gypsum (`>5 t/ha`), FAO-29/WAPDA irrigation water quality (`ECw`/`SARw`/`RSC`, leaching fraction, 3-season ECe drift & watercourse gypsum), DAP 18% N-credited stoichiometric prescriptions, full cost-accounted farm ROI (`BCR`, break-even yield, scenarios), and grounded EN/اردو Q&A. |

---

## 2. End-to-End Platform Workflow

1. **Authenticate Securely:** Sign in via Email/Password, Google, Microsoft, or Meta OAuth 2.0, optionally protected by scannable **QR TOTP 2FA** + 8 one-time recovery codes. Every account is strictly tenant-isolated (`UserId` scoped).
2. **Parallel Global Geospatial & 10-Year Climate Sync:** Lock browser GPS or search any city/district worldwide to fuse in parallel:
   - **Open-Meteo (Free):** Live weather, root-zone soil moisture (`0–9 cm`), FAO ET₀, elevation (`m`), and 7-day Spray & Urea application windows.
   - **NASA POWER (Free):** Full 12-month agroclimatology → **Rabi (`Nov–Apr`)** & **Kharif (`May–Oct`)** Growing-Degree Days (`GDD`), cumulative seasonal rainfall, monthly rainfall `CV%`, drought risk, and summer peak heat risk.
   - **ISRIC SoilGrids 2.0 (Free):** Depth-weighted `0–15 cm` modelled baseline (`pH`, `SOC`, `CEC`, `Clay/Sand/Silt %`, `Bulk Density`) stored strictly in `geospatial_soil_estimate` (`overwrites_measured_lab: false`) — never overwrites measured laboratory slips.
3. **Enter Soil Lab Slip (Explicit Missingness):** Enter core chemistry (`N, P, K, pH, ECe, OC, Texture, Season, Irrigation`) and optional extended LIMS fields (`SAR, ESP, CEC, CaCO₃, Zn, Fe, B, Sand/Silt/Clay, Bulk Density, Depth, Water ECw/SARw/RSC, pH/P extraction methods`). Unmeasured parameters remain `null` — **never assumed zero**.
4. **Scientific Diagnosis + 45-Crop 3-Stage Suitability + SHAP:**
   - Axis 0 plausibility validators catch impossible inputs (all-zero chemistry, acidic `pH < 6.5` with free `CaCO₃`, texture sum ≠ 100%, extreme `P`, Histosols `OC >= 12%`, Mehlich-3 on calcareous soils).
   - 6-state diagnostic gate + USDA-NRCS nonlinear SQI (smoothly compressed `< 49` on `SEVERE`, `< 39` on `OUT_OF_DOMAIN`) ensure full mathematical consistency.
   - 3-stage 45-crop engine applies seasonal, dual monthly+annual tropical Hydro-Climatic AEZ, temperate apple-chill, frost/heat, boron, salinity, and rooting-depth exclusions, strictly guarantees **`#1 >= #2 >= #3`**, and surfaces absolute suitability (`0–100%`), tie bands, and `INSUFFICIENT_ELIGIBLE_CROPS` gating.
5. **Explore Analytics, Simulate & Log Outcomes:** Inspect SHAP drivers, What-If amendment simulator, full cost-accounted ROI, 3-season rotation planner, bilingual EN/اردو grounded advisory + voice readout + WhatsApp share, interactive Street/Satellite GPS map, and `pgvector` Soil Twins.
6. **Export Reproducible Certificates:** Download an A4 **QuestPDF** report stamped with a public SHA-256 verification QR (`/verify/{sampleCode}`) OR export a machine-readable **Reproducible Audit Bundle (`Audit JSON`)** sealed with a canonical SHA-256 checksum (`X-TerraMind-Audit-SHA256`).

---

## 3. Honest Scientific Validation & Real-Laboratory Evidence

TerraMind enforces strict **3-Tier Scientific Provenance** (zero synthetic rows inside Tier 1 or Tier 2; `GroupKFold` spatial cross-validation by Country/State; explicit separation of *Deterministic Rule Certainty* vs. *Statistical Model Confidence*):

| Tier | Source | Scope & Verified Evidence |
|---|---|---|
| **Tier 1 (Local Field / Farm Trials)** | University Soil Labs / Multi-Season Field Trials | **Not yet ingested** (explicitly disclosed). Ready-to-run zero-leakage evaluator ([evaluate_blind_external_dataset.py](TerraMind.AI/scripts/evaluate_blind_external_dataset.py)) + template ([TerraMind_Blind_External_Validation_Template.csv](docs/TerraMind_Blind_External_Validation_Template.csv)) with Weighted-F1, Confusion Matrix, NDCG@3, Kendall's Tau, Brier/ECE, and 3-track ground-truth separation. |
| **Tier 2 (Real Open Laboratory Datasets)** | **ISRIC WoSIS 2023** (156 countries, real lab assays) + **USDA NRCS SSURGO** (27 states) + **EU JRC LUCAS** (21,859 topsoil samples) | **V4 Real-Lab External Validation ([TerraMind_V4_RealLab_WoSIS_Validation_Report.json](docs/TerraMind_V4_RealLab_WoSIS_Validation_Report.json)):** **663 genuine ISRIC WoSIS lab profiles across 89 countries** (`313` South Asia including **79 Pakistan, 161 India, 14 Bangladesh** + `350` global) → **`1,982/1,982` independent Maas-Hoffman physics checks (`0` drifts)**, **`0` rank inversions**, **`0` blind gypsum prescriptions on unmeasured SAR/ESP**, **`100%` USDA pH (`n=663`) & EC (`n=216`) fidelity** (`Macro-F1 = 1.0`, `Weighted-F1 = 1.0`).<br>**Spatial-CV ML Benchmarks:** USDA SSURGO rare sodicity **AUROC = 0.9578** (`50,000` rows); SSURGO CEC capacity **80.29%** (`+10.5%` over deterministic baseline); unseen WoSIS South Asia holdout (`n=276`) **64.86%** (`ECE = 0.0962`), demonstrating cross-continent covariate shift and why deterministic USDA/FAO safety rules anchor prescriptions. |
| **Tier 3 (Development Benchmark)** | Public Kaggle Crop Dataset (`2,200` + `320` stress rows) | Pipeline & SHAP verification only (**explicitly labeled development benchmark, not field harvest accuracy**): Crop `XGBoost` **97.22%** (`Top-3 98.21%`, `ECE 0.0246`), Fertility `XGBoost` **92.66%** (`Macro-F1 93.07%`), OOD synthetic-shift **AUROC = 0.9835**. |

### Independent Deterministic Audits & Parity
- **Batch 2 Global & Edge-Case Audit V2 (`T25`–`T54`, 30 Scenarios):** Frozen baseline (`ea180a2`, [TerraMind_Batch2_30Case_Honest_Audit.csv](docs/TerraMind_Batch2_30Case_Honest_Audit.csv)) uncovered 8 real defects (`C1–C3`, `M1–M4`, `N1`) → Post-fix V3.2–V4.0 ([TerraMind_Batch2_30Case_PostFix_Audit.csv](docs/TerraMind_Batch2_30Case_PostFix_Audit.csv) & [scientific_consistency_audit_v2.json](TerraMind.AI/artifacts/scientific_consistency_audit_v2.json)): **18 PASS + 12 REVIEW** (expected severe/OOD human-review escalations), **`0 WARNING`, `0 FAIL`**.
- **Dimensions 1–3 & Mutation Testing:** Dim 1 **40/40**, Dim 2 **40/40 (`8/8` holdouts)**, Dim 3 **30/30 (`2/2` bonus, `6/6` holdouts)**, **500/500** Python↔C# differential parity (`0` mismatches), **12/12** mutation kill score (`100%`), **2,000-soil** property suite (`0` violations).

---

## 4. Security, Privacy & Production Observability

- **Encryption:** `AES-256-GCM` (96-bit CSPRNG nonce + 128-bit auth tag per value + key rotation) on plot IDs, field notes, phone numbers, TOTP secrets, recovery codes, and advisories; HTTPS + HSTS + strict CSP.
- **Auth & Isolation:** PBKDF2-HMAC-SHA512 (`310,000` iterations), HS512 JWT (`ClockSkew = 0`), rotating SHA-256 refresh cookies with reuse-attack family revocation, QR TOTP 2FA + 8 backup codes, Google/Microsoft/Meta OAuth 2.0, and strict `UserId` isolation across all controllers and `pgvector` queries.
- **Live Render Verification & Telemetry:**
  - `GET /healthz` & `GET /api/system/version` → live `git_commit`, `release_tag` (`v4.0.0-production-intelligence`), `rule_engine_version`, `crop_kb_version` (`TM-CROP-KB-3.2.0`, `45` crops), `p50/p95/p99` request latency, `errors_5xx_total`, `ai_fallback_rate_pct`, `unusual_lab_inputs_total`, and `db_p95_latency_ms`.
  - `GET /metrics` → Prometheus counters & quantiles.
  - `GET /api/v1/models/governance` → full `TM-GOV-3.3.0` threshold & 6-region calibration registry.

---

## 5. Free API Keys & Deployment (Render + Neon PostgreSQL)

TerraMind runs **100% free out of the box** (NASA POWER, Open-Meteo, ISRIC SoilGrids 2.0, OpenStreetMap/CARTO/Esri Leaflet maps, Neon Free PostgreSQL, QuestPDF, and the deterministic agronomy engine require **zero keys**). Optional free keys (`Gemini:ApiKey` from [Google AI Studio](https://aistudio.google.com/apikey) and Google/Microsoft/Meta OAuth credentials) go in `TerraMind.Server/appsettings.json` (git-ignored) or Render Environment Variables.

### Deploy & Verify on Render
```bash
git push origin master --tags
curl https://terramind-922g.onrender.com/api/system/version
```

### Local Development
```powershell
# Optional Python AI Microservice (live SHAP + FastMCP + Vision)
cd TerraMind.AI
.\.venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8001

# ASP.NET Core 10 Server + Built React PWA (from repo root)
dotnet run --project TerraMind.Server
```

---

## 6. Automated Verification Suite (**91 / 91 Passing**)

| Test Suite | Command | Verified Result |
|---|---|---|
| **Python AI, Scientific Rules, Property Suite, V3.2–V4.0 Audits & FastAPI** | `.\TerraMind.AI\.venv\Scripts\python.exe -m pytest TerraMind.AI\tests -v` | **43 / 43 Passed** |
| **.NET 10 Backend, Security, 500/500 Parity, Bounded Cache, Telemetry, Audit Bundle & Latency** | `dotnet test TerraMind.Tests/TerraMind.Tests.csproj` | **37 / 37 Passed** |
| **React 19 Frontend UI, Router, Modal, Charts & MFA QR** | `npm run lint && npx vitest run && npm run build` | **11 / 11 Passed (0 Lint Errors)** |

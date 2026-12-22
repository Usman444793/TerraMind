# TerraMind — Global Soil Intelligence, LIMS & Precision Crop Advisory Platform

> **Group No. 7 — Soil Fertility Classification & Crop Recommendation System**  
> **Team Members:** Amna Rehman (Leader), Hadia Imran, Maham Munir, Sibgha Mushtaq, M. Talal, Tayyaba, Samra Khalid, M. Haris, Momina Imran, M. Usman Amjad  
> **Documentation & Viva Guide:** [TerraMind_Professor_Progress_Report_and_Workflow_v3.docx](docs/TerraMind_Professor_Progress_Report_and_Workflow_v3.docx) | [Google Cloud + Neon Deployment Guide](docs/DEPLOY_GOOGLE_CLOUD_NEON.md)

**TerraMind** is a 100% free-stack, end-to-end **Laboratory Information Management System (LIMS) + Precision Agriculture Decision-Support Platform**. It fuses real laboratory soil chemistry, live **NASA POWER & Open-Meteo** satellite/weather telemetry, calibrated machine learning with **SHAP TreeExplainer**, a versioned **USDA/FAO/NFDC-PARC deterministic agronomy engine (`TM-AGRO-2.0.0`)**, **PostgreSQL `pgvector`** semantic soil-twin retrieval, tamper-evident **SHA-256 QR-verified QuestPDF** reports, and **English / Urdu (`اردو`)** grounded **Google Gemini (`gemini-2.5-flash`) + FastMCP** advisory.

---

## 1. System Architecture

| Layer | Technology Stack | Core Responsibilities |
|---|---|---|
| **Frontend PWA** | React 19, Vite 8, `Schibsted Grotesk` + `Commissioner` + `Source Code Pro` + `Noto Sans Arabic`, Leaflet | Emerald + Obsidian Bento UI (Dark & Light Mode), 2-Tier Sticky Navigation + Mobile Drawer, Centered Premium Soil Input Modal (with placeholders + Quick Presets), 7-Day Spray & Urea Planner, Interactive What-If Amendment Simulator, 3-Season Crop Rotation & LIMS Harvest Feedback Log, Leaflet GPS Plot Map, Offline Rural PWA Sync Queue, Bilingual EN/اردو + Voice Readout + WhatsApp Share, `/verify/:sampleCode` public certificate page. |
| **Enterprise API** | ASP.NET Core (`.NET 10`), C#, Entity Framework Core, QuestPDF | Protected REST Controllers, JWT (`HMAC-SHA512`) + Rotating Refresh Tokens with reuse-attack family revocation, **Google / Microsoft / Meta** OAuth 2.0, **RFC 6238 QR TOTP 2FA** + 8 one-time recovery backup codes, Password Reset, **AES-256-GCM** at-rest encryption, strict per-account tenant isolation, Brotli/Gzip + OutputCache, Emerald QuestPDF reports with embedded SHA-256 QR verification matrix. |
| **Database & Vectors** | PostgreSQL 18 (Local or **Neon Serverless**) + `pgvector` (`HNSW vector_cosine_ops`) | User accounts, encrypted soil lab records, LIMS batch ingestion logs, harvest outcomes, audit logs, and 128-dimensional unit-normalized agronomic vectors for semantic Soil Twin matching. |
| **Scientific AI & XAI** | Python 3.14, FastAPI, Scikit-Learn, XGBoost, LightGBM, SHAP, IsolationForest | **29-crop** biophysical knowledge base (`TM-CROP-KB-2.4.0`: Maas-Hoffman salinity, USDA Handbook 60 ESP, FAO-29 Table 16 Boron, FAO EcoCrop frost/thermal + 22-class ML neutral-prior fusion), 4-tier fertility scoring, live SHAP feature attribution, OOD/Histosol gate, PSI data-drift telemetry, and experimental leaf/soil spectral visual screening. |
| **Agronomy & GenAI** | `TM-AGRO-2.0.0` Rules Engine + FastMCP (6 Free Tools) + Google Gemini (`gemini-2.5-flash`) | Deterministic separation of acidity/salinity/sodicity, CEC/texture-buffered lime, staged gypsum (>5 t/ha), FAO-29/WAPDA irrigation water quality (`ECw`/`SARw`/`RSC` + watercourse gypsum), DAP 18% N-credited stoichiometric fertilizer prescriptions, full cost-accounted farm ROI (`BCR`, break-even yield, worst/best scenarios), and grounded EN/اردو follow-up Q&A. |

---

## 2. End-to-End Platform Workflow

1. **Authenticate Securely:** Sign in with Email/Password, Google, Microsoft, or Meta OAuth 2.0, optionally protected by scannable **QR TOTP 2FA** (Google/Microsoft Authenticator) + 8 one-time backup recovery codes. Every account is strictly isolated (`UserId` scoped across soil history, pgvector twins, audit logs, and PDF exports).
2. **Sync Live Global Location & Weather:** Grant browser GPS or search any city/district worldwide to fuse live **NASA POWER** (solar radiation, wind, temperature) and **Open-Meteo** (soil moisture 0–9 cm, soil temperature, FAO ET₀ evapotranspiration, VPD, and **7-Day Spray & Urea Application Window**).
3. **Enter Soil Lab Slip (or Upload Batch CSV):** Click **Enter Soil Test** to open the Slide-Over modal with core chemistry (`N, P, K, pH, EC, OC, Texture, Season`) and optional extended LIMS fields (`SAR, ESP, CEC, CaCO₃, Zn, Fe, B, Bulk Density, Soil Depth`). Unmeasured tests stay explicitly `null` — **never assumed zero**.
4. **Scientific Diagnosis + ML + XAI + OOD Guard:**
   - `TM-AGRO-2.0.0` classifies acidity, salinity, and sodicity independently (e.g., `pH 2.55, EC 1.0` is flagged as `Ultra-Acidic Soil Hazard`, never mislabeled saline-sodic).
   - ML models score Top-3 crop candidates and compute live **SHAP TreeExplainer** attributions.
   - If the sample is out-of-distribution or critically toxic, the **OOD Enforcement Gate** marks the report `PROVISIONAL_REQUIRES_EXPERT_VERIFICATION`.
5. **Explore Interactive Analytics & Simulate Changes:**
   - **Profit & Fertilizer:** Full cost-accounted ROI (PKR/USD), break-even yield, worst/expected/best profit scenarios, DAP/Urea/MOP dosage charts, and **Live Verified QR Certificate Card**.
   - **Visual Graphs & SHAP:** Toggle Soil Fertility vs Crop Suitability SHAP drivers + FAO Nutrient Adequacy gauges.
   - **What-If Simulator:** Adjust Compost, Gypsum/Lime, Urea, or Irrigation live and watch Soil Health Index & profit respond in real time.
   - **Rotation & Harvest Log:** Plan a 3-season soil-building crop rotation and record actual harvested yield to close the LIMS feedback loop.
   - **Urdu & English Guide:** Read grounded AI recovery steps + further soil improvement suggestions, click 1-tap interactive follow-up questions (or type your own), listen via voice narration, or share straight to WhatsApp in Urdu.
   - **Plot Map & Twins:** View interactive Leaflet GPS markers of your plots alongside `pgvector` Soil Twins.
6. **Export & Publicly Verify:** Download an A4 **QuestPDF** report stamped with a tamper-evident **SHA-256 verification QR code** that anyone can verify at `/verify/{sampleCode}` without exposing private farmer PII.

---

## 3. Datasets & Honest Scientific Validation (3-Tier Provenance)

TerraMind enforces strict **3-Tier Scientific Provenance** (zero synthetic rows inside Tier 1 or Tier 2; strict `GroupKFold` spatial cross-validation by Country/State to prevent neighbor leakage):

| Tier | Source | Records Curated | Role & Governance |
|---|---|---|---|
| **Tier 1 (Regional Ground-Truth)** | Professor Soil Lab / Soil Survey of Punjab | Schema Template Ready (`tier1_punjab_lab_template.csv`) | Local calibration & agronomic sign-off for calcareous Pakistani soils (including `SAR, ESP, Zn, Fe, B, CaCO₃`). |
| **Tier 2 (Global Reference Catalog)** | **ISRIC WoSIS 2023** (156 countries, lab profiles) + **USDA NRCS SSURGO** (27 states, representative horizon estimates) + **EU JRC LUCAS** | **269,656** reference soil profiles (`91,032` WoSIS + `313` South Asia holdout + `150,805` SSURGO + `27,819` LUCAS); **40,000–50,000** clean rows evaluated per spatial-CV model | Real-world spatial cross-validation, rare sodicity triage, and covariate-shift auditing. |
| **Tier 3 (Development Benchmark)** | Public Kaggle Crop Recommendation + Stress Profiles | **2,520** rows (`22` ML crop classes integrated into **29-crop** biophysical KB, `19` features) | End-to-end pipeline & SHAP benchmark testing (**explicitly labeled as development benchmarks, not field-validated harvest accuracy**). |

### Verified Validation Metrics (`TerraMind.AI/artifacts/benchmarks.json` & `MODEL_CARD.md`)
- **Tier 2 USDA SSURGO Rare Lab-Confirmed Sodicity (`SAR ≥ 13` or `ESP ≥ 15%`, 50,000 rows, 27 held-out states):** Spatial CV **AUROC = 0.9578**, Balanced Accuracy **94.12%**.
- **Tier 2 USDA SSURGO CEC Fertility Capacity (45,000 rows, 27 held-out states):** `HistGradientBoosting` Spatial CV Accuracy **80.29%** (Macro-F1 **0.7739**, ECE **0.0395**) — outperforming the deterministic soil-science baseline (**69.76%**, Macro-F1 **0.6249**) by **+10.5%**.
- **Tier 2 ISRIC WoSIS Unseen South Asia / Pakistan Holdout (`n = 276`):** High-CEC recall **93.51%**, overall accuracy **64.86%** vs deterministic baseline **73.19%** (calibrated Brier **0.4728**, ECE **0.0962**), quantitatively demonstrating cross-continent covariate shift and why Tier 1 regional laboratory calibration is essential.
- **Tier 3 Development Benchmarks (Stratified 5-Fold CV + 20% Holdout, synced to `benchmarks.json`):**
  - Crop Recommendation (`XGBoost` selected for native SHAP): Held-Out Accuracy **97.22%** (`Hybrid RFXG-LGBM Ensemble`: **97.42%**), **Top-3 Accuracy 98.21%**, Brier **0.0417**, ECE **0.0246**.
  - Fertility Classification (`XGBoost`): Held-Out Accuracy **92.66%**, Macro-F1 **93.07%**, Brier **0.1049**, ECE **0.0169**.
  - OOD Detector (`IsolationForest` + Physicochemical Bounds): Synthetic Shift **AUROC = 0.9835**.
- **Independent Deterministic Agronomy Audits (Dimensions 1–4):**
  - **Dim 1 (40-Case Soil Diagnosis):** **40/40** post-fix (`0` critical, `0` major).
  - **Dim 2 (40-Case Crop Ranking + 8 Holdouts):** **40/40** post-fix (`8/8` holdouts).
  - **Dim 3 (30 Fertilizer/Amendment Cases + 2 Bonus + 6 Holdouts):** Frozen baseline `29/30` (`1` critical: Case 18 lime ignored CEC/Clay buffering) → Post-fix **30/30** Core + **2/2** Bonus + **6/6** Holdout (`0` critical).
  - **Differential Parity & Mutation Testing:** **500/500** Python↔C# parity (`0` mismatches), **12/12** mutation kill score (`100%`), **2,000-soil** property tests (`0` violations).

---

## 4. Security, Privacy & Performance Engineering

- **At-Rest & In-Transit Encryption:** `AES-256-GCM` (fresh 96-bit CSPRNG nonce + 128-bit auth tag per value via EF Core `ValueConverter`) on plot IDs, field notes, phone numbers, TOTP secrets, recovery codes, and advisory reports; HTTPS + HSTS + strict CSP headers.
- **Authentication & Zero-Trust Account Isolation:** PBKDF2-HMAC-SHA512 (310,000 iterations), HS512 JWT (`ClockSkew = 0`), rotating SHA-256 hashed refresh cookies with reuse-attack family revocation, QR TOTP 2FA + 8 one-time recovery codes, Google/Microsoft/Meta OAuth 2.0, password reset flow, and strict `UserId` isolation on every API query.
- **Abuse & Injection Defense:** 100% parameterized EF Core/Npgsql SQL, React pure-element Markdown rendering (zero `dangerouslySetInnerHTML`), partitioned rate limiting (`auth-strict`, `ai-inference`, global IP), Kestrel connection/payload limits, and 10 MB CSV upload cap.
- **Verified Low-Latency Performance (`ScalabilityAndLatencyTests.cs`):**
  - Agronomy Engine (2,000 parallel evaluations): **>23,000–48,000 req/s** (`p50 < 0.2 ms`, `p95 ≤ 2.0 ms`)
  - AES-256-GCM (1,000 concurrent encrypt/decrypt round-trips): **>38,000 ops/s** (`p95 < 0.05 ms`)
  - QuestPDF Generation (10 concurrent A4 QR-stamped reports): **~7–9 ms average per PDF**
  - Brotli/Gzip response compression, ASP.NET `OutputCache`, `SocketsHttpHandler` connection pooling, and Vite code-split chunks (`immutable` asset caching).

---

## 5. Free API Keys & Local Configuration

TerraMind runs **100% free out of the box** (NASA POWER, Open-Meteo, OpenStreetMap/Leaflet, PostgreSQL, QuestPDF, and the deterministic agronomy advisor require **zero keys**). To enable optional live Gemini GenAI or external OAuth sign-in, edit `TerraMind.Server/appsettings.json`:

```json
"Gemini": {
  "ApiKey": "YOUR_FREE_GOOGLE_AI_STUDIO_KEY",
  "Model": "gemini-2.5-flash"
},
"Authentication": {
  "Google":    { "ClientId": "...", "ClientSecret": "..." },
  "Microsoft": { "ClientId": "...", "ClientSecret": "..." },
  "Facebook":  { "AppId": "...",    "AppSecret": "..." }
}
```
- Get a free Gemini key at [Google AI Studio](https://aistudio.google.com/apikey). ASP.NET Core calls `gemini-2.5-flash` directly when `Gemini:ApiKey` is set (or routes through `TerraMind.AI` + FastMCP when the Python service is running).
- If you run `TerraMind.AI` alongside ASP.NET Core, you can also set `GEMINI_API_KEY` in `TerraMind.AI/.env`.

---

## 6. Quick Start

### Option A — Visual Studio / Local Development
1. **PostgreSQL 18:** Ensure PostgreSQL is running on `localhost:5432` (default `postgres`/`postgres`; DB `terramind` is auto-created on startup with EF Core migrations).
2. **Optional Python AI Microservice** (for live SHAP TreeExplainer + FastMCP + spectral vision):
   ```powershell
   cd TerraMind.AI
   .\.venv\Scripts\python.exe -m uvicorn app.main:app --host 127.0.0.1 --port 8001
   ```
3. **ASP.NET Core Server + Synced React PWA:** Open `TerraMind.slnx` in Visual Studio and press **F5** (or run `dotnet run --project TerraMind.Server`).
   - App & API: `https://localhost:7273`
   - Seeded Demo Account: `agronomist@terramind.ai` / `TerraMind@2026!`
4. **Frontend Development & `wwwroot` Sync** (only needed when editing React files):
   ```powershell
   cd terramind.client
   npm run build
   Copy-Item dist\* ..\TerraMind.Server\wwwroot\ -Recurse -Force
   ```

### Option B — One-Command Docker Deployment
```bash
cp .env.example .env
docker compose up --build
```

---

## 7. Automated Verification Suite (**46 / 46 Passing**)

| Test Suite | Command | Result |
|---|---|---|
| **.NET 10 Backend, Security, Isolation, MFA, Verify & Scalability** | `dotnet test TerraMind.Tests/TerraMind.Tests.csproj -c Release` | **25 / 25 Passed** |
| **React 19 Frontend UI, Router, Modal, Charts & MFA QR** | `npm test` (Vitest + React Testing Library) | **11 / 11 Passed** |
| **Python AI, ML, SHAP, FastMCP, OOD & WoSIS Audit** | `.\TerraMind.AI\.venv\Scripts\pytest.exe TerraMind.AI\tests -v` | **10 / 10 Passed** |
| **Frontend Static Lint & Production Bundle** | `npm run lint && npm run build` | **0 Errors** |

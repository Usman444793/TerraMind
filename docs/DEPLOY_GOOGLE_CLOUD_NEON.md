# Deploying TerraMind for $0/Month on Google Cloud Run + Neon PostgreSQL (`pgvector`)

This architecture runs TerraMind on **Google Cloud Run (Always Free tier)** + **Neon Serverless PostgreSQL (`pgvector`, Always Free tier)** with automatic HTTPS, zero server maintenance, and zero surprise database bills.

---

## Step 1 — Create Free PostgreSQL + `pgvector` Database on Neon (2 minutes)
1. Sign up free at **https://neon.tech** (no credit card required).
2. Click **New Project** → Name: `terramind` → Region: **US East (`aws-us-east-1`)** or **Singapore (`aws-ap-southeast-1`)** (pick the closest to your Cloud Run region!).
3. Open the **SQL Editor** in Neon and run once:
   ```sql
   CREATE EXTENSION IF NOT EXISTS vector;
   ```
4. Copy the **Connection String** (e.g. `postgresql://neondb_owner:...@ep-xxx.aws.neon.tech/neondb?sslmode=require`).
   - TerraMind automatically accepts Neon's `postgresql://...` URI directly in `ConnectionStrings__DefaultConnection`!

---

## Step 2 — Prepare Google Cloud Project & Budget Guard (2 minutes)
1. Install Google Cloud CLI (`gcloud`) or open **Cloud Shell** in Google Cloud Console.
2. Select your project and enable required APIs:
   ```bash
   gcloud config set project YOUR_GCP_PROJECT_ID
   gcloud services enable run.googleapis.com cloudbuild.googleapis.com artifactregistry.googleapis.com
   ```
3. **Important Safety Tip:** In GCP Console → **Billing → Budgets & alerts**, create a **$1/month budget alert** so you always stay comfortably inside the Always Free tier (`us-central1`, `us-east1`, or `us-west1` are Tier-1 Always Free regions!).

---

## Step 3 — Deploy `terramind-ai` (Python FastAPI + XGBoost/SHAP) to Cloud Run
From the repository root (`TerraMind/`):
```bash
gcloud run deploy terramind-ai \
  --source ./TerraMind.AI \
  --region us-central1 \
  --memory 1Gi \
  --cpu 1 \
  --min-instances 0 \
  --max-instances 2 \
  --allow-unauthenticated \
  --set-env-vars "GEMINI_API_KEY=YOUR_GEMINI_KEY,GEMINI_MODEL=gemini-2.5-flash,TERRAMIND_AI_INTERNAL_KEY=YOUR_STRONG_INTERNAL_KEY"
```
Copy the returned Service URL (e.g. `https://terramind-ai-xxxxxx-uc.a.run.app`).

*(Note: `terramind-ai` protects its `/api/v1/*` endpoints with `TERRAMIND_AI_INTERNAL_KEY`.)*

---

## Step 4 — Deploy `terramind-server` (ASP.NET Core 10 + React UI + QuestPDF) to Cloud Run
Cloud Build uses [TerraMind.Server/Dockerfile](../TerraMind.Server/Dockerfile), which builds the React UI into `wwwroot/`, installs QuestPDF Linux fonts, and publishes `.NET 10`:

```bash
gcloud builds submit \
  --tag gcr.io/YOUR_GCP_PROJECT_ID/terramind-server:latest \
  -f TerraMind.Server/Dockerfile .

gcloud run deploy terramind-server \
  --image gcr.io/YOUR_GCP_PROJECT_ID/terramind-server:latest \
  --region us-central1 \
  --memory 1Gi \
  --cpu 1 \
  --min-instances 0 \
  --max-instances 3 \
  --allow-unauthenticated \
  --set-env-vars "ASPNETCORE_ENVIRONMENT=Production,\
ConnectionStrings__DefaultConnection=YOUR_NEON_POSTGRES_URI,\
AiService__BaseUrl=https://terramind-ai-xxxxxx-uc.a.run.app,\
AiService__InternalApiKey=YOUR_STRONG_INTERNAL_KEY,\
Jwt__Issuer=https://terramind.enterprise,\
Jwt__Audience=https://terramind.enterprise,\
Jwt__SigningKey=YOUR_64_CHAR_RANDOM_JWT_SECRET,\
Security__EncryptionKey=YOUR_32_BYTE_BASE64_AES_KEY,\
Gemini__ApiKey=YOUR_GEMINI_KEY,\
Gemini__Model=gemini-2.5-flash,\
Authentication__Google__ClientId=YOUR_GOOGLE_CLIENT_ID,\
Authentication__Google__ClientSecret=YOUR_GOOGLE_CLIENT_SECRET,\
Authentication__Microsoft__ClientId=YOUR_MS_CLIENT_ID,\
Authentication__Microsoft__ClientSecret=YOUR_MS_CLIENT_SECRET,\
Authentication__Facebook__AppId=YOUR_META_APP_ID,\
Authentication__Facebook__AppSecret=YOUR_META_APP_SECRET"
```

---

## Step 5 — Update OAuth Redirect URIs (1 minute)
Once `terramind-server` prints your live HTTPS URL (e.g. `https://terramind-server-xxxxxx-uc.a.run.app`), add these Authorized Redirect URIs in your OAuth dashboards:
- **Google Cloud Console (OAuth 2.0):** `https://terramind-server-xxxxxx-uc.a.run.app/signin-google`
- **Microsoft Entra / Azure App Registration:** `https://terramind-server-xxxxxx-uc.a.run.app/signin-microsoft`
- **Meta for Developers (Facebook Login):** `https://terramind-server-xxxxxx-uc.a.run.app/signin-facebook`

That's it! Open your `https://terramind-server-...run.app` URL — EF Core automatically runs PostgreSQL migrations, creates the `pgvector` HNSW index, and seeds the demo agronomist account on first startup.

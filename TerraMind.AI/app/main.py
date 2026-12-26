from __future__ import annotations
import hmac
import os
import time
import uuid
from contextlib import asynccontextmanager
from typing import Any
from fastapi import Depends, FastAPI, File, Form, Header, HTTPException, Request, UploadFile, status
from fastapi.exceptions import RequestValidationError
from fastapi.middleware.cors import CORSMiddleware
from fastapi.middleware.gzip import GZipMiddleware
from fastapi.responses import JSONResponse, PlainTextResponse
from app.schemas import (
    AdvisoryRequest,
    BatchPredictRequest,
    DriftEvaluateRequest,
    GeoClimateRequest,
    PredictionResponse,
    SoilSampleInput,
)
from app.services.drift_service import compute_psi_drift_report
from app.services.gemini_mcp_service import generate_advisory
from app.services.inference_service import TerraMindInferenceEngine
from app.services.vision_service import analyze_soil_or_leaf_image
from mcp_server.agronomy_mcp import MCP_TOOLS_REGISTRY
from mcp_server.geo_and_roi_mcp import fetch_nasa_open_meteo_climate
engine = TerraMindInferenceEngine()
METRICS = {
    "requests_total": 0,
    "predictions_total": 0,
    "advisories_total": 0,
    "vision_scans_total": 0,
    "geo_lookups_total": 0,
    "ood_warnings_total": 0,
    "latency_sum_ms": 0.0,
}
def verify_internal_api_key(
    x_terramind_api_key: str | None = Header(default=None),
) -> None:
    """Zero-trust microservice authentication between ASP.NET Core and FastAPI."""
    expected = os.getenv("TERRAMIND_AI_INTERNAL_KEY", "").strip()
    if not expected:
        return
    if not x_terramind_api_key or not hmac.compare_digest(x_terramind_api_key, expected):
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Invalid or missing internal service API key.",
        )
@asynccontextmanager
async def lifespan(_: FastAPI):
    engine.load()
    yield
app = FastAPI(
    title="TerraMind AI, Geo-NASA, Vision & Agronomy MCP Microservice",
    version="2.0.0",
    description="7-Model ML Ensemble + RFXG-LGBM, live SHAP TreeExplainer, OOD Guard, PSI Drift, Free NASA/Open-Meteo Geo, Multimodal Vision Fusion, Bilingual EN/UR Gemini + MCP.",
    lifespan=lifespan,
)

FIELD_LABELS: dict[str, tuple[str, str]] = {
    "nitrogen": ("Nitrogen (N)", "kg/ha (valid range: 0–400)"),
    "phosphorus": ("Phosphorus (P)", "kg/ha (valid range: 0–300; verify mg/kg vs kg/ha units)"),
    "potassium": ("Potassium (K)", "kg/ha (valid range: 0–400)"),
    "ph": ("Soil pH", "pH units (valid range: 2.5–11.5)"),
    "ec": ("Salinity ECe", "dS/m saturation extract (valid range: 0–25; convert µS/cm ÷ 1000)"),
    "organic_carbon": ("Organic Carbon (OC)", "% (valid range: 0–45%)"),
    "sar": ("SAR", "unitless (valid range: 0–150)"),
    "esp_pct": ("ESP", "% (valid range: 0–100%)"),
    "cec_cmol_kg": ("CEC", "cmol+/kg (valid range: 0–120)"),
}


@app.exception_handler(RequestValidationError)
async def readable_validation_exception_handler(_: Request, exc: RequestValidationError):
    """Return plain-English agronomic validation guidance instead of raw Pydantic ValidationError blobs."""
    readable_msgs: list[str] = []
    for err in exc.errors():
        loc = err.get("loc", ())
        field = str(loc[-1]) if loc else "input"
        val = err.get("input")
        err_type = str(err.get("type", ""))
        if err_type == "missing":
            if field in FIELD_LABELS:
                label, hint = FIELD_LABELS[field]
                readable_msgs.append(f"Missing required laboratory parameter: {label} ({hint}).")
            else:
                readable_msgs.append(f"Missing required field '{field}'.")
        elif field in FIELD_LABELS:
            label, hint = FIELD_LABELS[field]
            readable_msgs.append(f"{label} value {val!r} looks implausible ({hint}); please verify the laboratory unit and value.")
        else:
            readable_msgs.append(f"Invalid value for '{field}': {err.get('msg', 'out of allowed range')}.")
    safe_detail = [
        {"loc": list(e.get("loc", ())), "msg": str(e.get("msg", "")), "type": str(e.get("type", ""))}
        for e in exc.errors()
    ]
    return JSONResponse(
        status_code=422,
        content={
            "error": "AgronomicInputValidationError",
            "message": " ".join(readable_msgs),
            "detail": safe_detail,
        },
    )
allowed_origins = [
    origin.strip()
    for origin in os.getenv(
        "ALLOWED_ORIGINS",
        "https://localhost:7273,http://localhost:5159,https://localhost:57394,http://localhost:57394",
    ).split(",")
    if origin.strip()
]
app.add_middleware(GZipMiddleware, minimum_size=512)
app.add_middleware(
    CORSMiddleware,
    allow_origins=allowed_origins,
    allow_credentials=True,
    allow_methods=["GET", "POST"],
    allow_headers=["Content-Type", "Authorization", "X-TerraMind-Api-Key", "X-Correlation-ID"],
)
@app.middleware("http")
async def security_tracing_and_metrics(request: Request, call_next):
    content_length = request.headers.get("content-length")
    if content_length and int(content_length) > 8 * 1024 * 1024:
        return JSONResponse(status_code=413, content={"detail": "Request payload too large (max 8 MB)."})
    correlation_id = request.headers.get("X-Correlation-ID") or uuid.uuid4().hex
    t0 = time.perf_counter()
    response = await call_next(request)
    elapsed_ms = (time.perf_counter() - t0) * 1000.0
    METRICS["requests_total"] += 1
    METRICS["latency_sum_ms"] += elapsed_ms
    response.headers["X-Correlation-ID"] = correlation_id
    response.headers["X-Response-Time-Ms"] = f"{elapsed_ms:.2f}"
    response.headers["X-Content-Type-Options"] = "nosniff"
    response.headers["X-Frame-Options"] = "DENY"
    response.headers["Cache-Control"] = "no-store"
    return response
@app.get("/health")
def health_check() -> dict[str, Any]:
    from app.services.agronomy_rules_engine import RULE_ENGINE_VERSION
    from app.services.ecocrop_sqi_engine import CROP_KB_VERSION, ECOCROP_REGISTRY
    return {
        "status": "healthy" if engine.is_loaded else "initializing",
        "version": "3.3.0",
        "release_tag": os.getenv("TERRAMIND_RELEASE_TAG", "v3.3.0-validation-governance"),
        "git_commit": (os.getenv("RENDER_GIT_COMMIT") or os.getenv("GIT_COMMIT") or "local")[:12],
        "rule_engine_version": RULE_ENGINE_VERSION,
        "crop_kb_version": CROP_KB_VERSION,
        "crop_count": len(ECOCROP_REGISTRY),
        "models_loaded": engine.is_loaded,
        "ood_guard_active": engine.ood_detector is not None,
        "mcp_tools_count": len(MCP_TOOLS_REGISTRY),
        "mcp_tools": sorted(MCP_TOOLS_REGISTRY.keys()),
        "gemini_live_configured": bool(os.getenv("GEMINI_API_KEY", "").strip()),
    }


@app.get("/api/v1/governance/thresholds")
def get_threshold_governance() -> dict[str, Any]:
    import json
    from pathlib import Path
    gov_path = Path(__file__).resolve().parents[1] / "data" / "threshold_governance.json"
    if not gov_path.exists():
        raise HTTPException(status_code=404, detail="Threshold governance registry not found.")
    return json.loads(gov_path.read_text(encoding="utf-8"))
@app.get("/metrics", response_class=PlainTextResponse)
def prometheus_metrics() -> str:
    """100% free Prometheus-compatible observability endpoint."""
    avg_ms = METRICS["latency_sum_ms"] / max(1, METRICS["requests_total"])
    lines = [
        "# HELP terramind_ai_requests_total Total HTTP requests handled by TerraMind.AI",
        "# TYPE terramind_ai_requests_total counter",
        f"terramind_ai_requests_total {METRICS['requests_total']}",
        "# HELP terramind_ai_predictions_total Total ML+SHAP soil predictions served",
        "# TYPE terramind_ai_predictions_total counter",
        f"terramind_ai_predictions_total {METRICS['predictions_total']}",
        "# HELP terramind_ai_advisories_total Total Gemini+MCP advisories generated",
        "# TYPE terramind_ai_advisories_total counter",
        f"terramind_ai_advisories_total {METRICS['advisories_total']}",
        "# HELP terramind_ai_ood_warnings_total Total out-of-distribution soil warnings raised",
        "# TYPE terramind_ai_ood_warnings_total counter",
        f"terramind_ai_ood_warnings_total {METRICS['ood_warnings_total']}",
        "# HELP terramind_ai_avg_latency_ms Average request latency in milliseconds",
        "# TYPE terramind_ai_avg_latency_ms gauge",
        f"terramind_ai_avg_latency_ms {avg_ms:.2f}",
    ]
    return "\n".join(lines) + "\n"
@app.post(
    "/api/v1/predict",
    response_model=PredictionResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
def predict_single(sample: SoilSampleInput) -> dict[str, Any]:
    result = engine.predict(sample.model_dump())
    METRICS["predictions_total"] += 1
    if result.get("ood_assessment", {}).get("is_out_of_distribution"):
        METRICS["ood_warnings_total"] += 1
    return result
@app.post(
    "/api/v1/predict/batch",
    dependencies=[Depends(verify_internal_api_key)],
)
def predict_batch(req: BatchPredictRequest) -> dict[str, Any]:
    results = [engine.predict(s.model_dump()) for s in req.samples]
    METRICS["predictions_total"] += len(results)
    return {"count": len(results), "predictions": results}
@app.post(
    "/api/v1/advisory",
    dependencies=[Depends(verify_internal_api_key)],
)
def advisory_endpoint(req: AdvisoryRequest) -> dict[str, Any]:
    soil_dict = req.soil_sample.model_dump()
    prediction = engine.predict(soil_dict)
    advisory = generate_advisory(
        soil_dict,
        prediction,
        user_question=req.question,
        language=req.language,
        currency=req.currency,
        environmental_telemetry=req.environmental_telemetry,
        target_crop=req.target_crop,
    )
    METRICS["predictions_total"] += 1
    METRICS["advisories_total"] += 1
    return {
        "prediction": prediction,
        "advisory": advisory,
    }
@app.post(
    "/api/v1/geo/climate",
    dependencies=[Depends(verify_internal_api_key)],
)
def geo_climate_lookup(req: GeoClimateRequest) -> dict[str, Any]:
    METRICS["geo_lookups_total"] += 1
    return fetch_nasa_open_meteo_climate(req.latitude, req.longitude)
@app.post(
    "/api/v1/vision/analyze",
    dependencies=[Depends(verify_internal_api_key)],
)
async def vision_analyze_endpoint(
    file: UploadFile = File(...),
    sample_type: str = Form("soil"),
    nitrogen: float = Form(60.0),
    ph: float = Form(6.8),
    ec: float = Form(1.2),
    organic_carbon: float = Form(0.75),
    language: str = Form("en"),
) -> dict[str, Any]:
    content = await file.read()
    if not content or len(content) > 6 * 1024 * 1024:
        raise HTTPException(status_code=400, detail="Image must be non-empty and under 6 MB.")
    METRICS["vision_scans_total"] += 1
    try:
        return analyze_soil_or_leaf_image(
            content,
            sample_type=sample_type,
            lab_context={"nitrogen": nitrogen, "ph": ph, "ec": ec, "organic_carbon": organic_carbon},
            language=language,
        )
    except Exception as exc:
        raise HTTPException(status_code=400, detail=f"Could not decode image: {type(exc).__name__}")
@app.post(
    "/api/v1/drift/evaluate",
    dependencies=[Depends(verify_internal_api_key)],
)
def drift_evaluate_endpoint(req: DriftEvaluateRequest) -> dict[str, Any]:
    return compute_psi_drift_report(req.samples)
@app.get("/api/v1/benchmarks", dependencies=[Depends(verify_internal_api_key)])
def get_benchmarks() -> dict[str, Any]:
    if not engine.is_loaded:
        engine.load()
    return engine.benchmarks


@app.get("/api/v1/model-registry", dependencies=[Depends(verify_internal_api_key)])
def get_model_registry() -> dict[str, Any]:
    import json
    from pathlib import Path
    reg_path = Path(__file__).resolve().parent.parent / "artifacts" / "model_registry.json"
    if not reg_path.exists():
        return {"available": False}
    return json.loads(reg_path.read_text(encoding="utf-8"))


@app.get("/api/v1/data-provenance", dependencies=[Depends(verify_internal_api_key)])
def get_data_provenance() -> dict[str, Any]:
    import json
    from pathlib import Path
    man_path = Path(__file__).resolve().parent.parent / "data" / "dataset_provenance_manifest.json"
    if not man_path.exists():
        return {"available": False}
    return json.loads(man_path.read_text(encoding="utf-8"))
@app.get("/api/v1/mcp/tools", dependencies=[Depends(verify_internal_api_key)])
def list_mcp_tools() -> dict[str, Any]:
    return {
        "server_name": "TerraMind-Agronomy-MCP",
        "protocol": "Model Context Protocol (FastMCP)",
        "tools": [
            {"name": name, "description": (fn.__doc__ or "").strip()}
            for name, fn in MCP_TOOLS_REGISTRY.items()
        ],
    }
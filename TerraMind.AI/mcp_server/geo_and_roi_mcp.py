from __future__ import annotations
import math
from typing import Any
import httpx
CROP_ECONOMICS: dict[str, dict[str, float]] = {
    "rice": {"yield_t_ha": 4.8, "price_usd_t": 440, "base_cost_usd_ha": 420},
    "maize": {"yield_t_ha": 6.5, "price_usd_t": 265, "base_cost_usd_ha": 360},
    "chickpea": {"yield_t_ha": 1.6, "price_usd_t": 880, "base_cost_usd_ha": 290},
    "kidneybeans": {"yield_t_ha": 1.9, "price_usd_t": 1050, "base_cost_usd_ha": 330},
    "pigeonpeas": {"yield_t_ha": 1.5, "price_usd_t": 920, "base_cost_usd_ha": 280},
    "mothbeans": {"yield_t_ha": 1.1, "price_usd_t": 840, "base_cost_usd_ha": 210},
    "mungbean": {"yield_t_ha": 1.3, "price_usd_t": 980, "base_cost_usd_ha": 240},
    "blackgram": {"yield_t_ha": 1.2, "price_usd_t": 960, "base_cost_usd_ha": 245},
    "lentil": {"yield_t_ha": 1.4, "price_usd_t": 940, "base_cost_usd_ha": 250},
    "pomegranate": {"yield_t_ha": 11.0, "price_usd_t": 1150, "base_cost_usd_ha": 1650},
    "banana": {"yield_t_ha": 28.0, "price_usd_t": 340, "base_cost_usd_ha": 1800},
    "mango": {"yield_t_ha": 10.5, "price_usd_t": 780, "base_cost_usd_ha": 1350},
    "grapes": {"yield_t_ha": 14.0, "price_usd_t": 1220, "base_cost_usd_ha": 2400},
    "watermelon": {"yield_t_ha": 22.0, "price_usd_t": 210, "base_cost_usd_ha": 680},
    "muskmelon": {"yield_t_ha": 16.0, "price_usd_t": 290, "base_cost_usd_ha": 640},
    "apple": {"yield_t_ha": 14.5, "price_usd_t": 980, "base_cost_usd_ha": 2100},
    "orange": {"yield_t_ha": 16.0, "price_usd_t": 540, "base_cost_usd_ha": 1250},
    "papaya": {"yield_t_ha": 32.0, "price_usd_t": 320, "base_cost_usd_ha": 1550},
    "coconut": {"yield_t_ha": 9.5, "price_usd_t": 610, "base_cost_usd_ha": 980},
    "cotton": {"yield_t_ha": 2.6, "price_usd_t": 1350, "base_cost_usd_ha": 580},
    "jute": {"yield_t_ha": 2.9, "price_usd_t": 690, "base_cost_usd_ha": 390},
    "coffee": {"yield_t_ha": 1.8, "price_usd_t": 2950, "base_cost_usd_ha": 1450},
}
USD_TO_PKR = 278.5
INPUT_COSTS_USD = {
    "urea_per_kg": 0.36,
    "dap_per_kg": 0.72,
    "mop_per_kg": 0.56,
    "gypsum_per_ton": 42.0,
    "lime_per_ton": 55.0,
    "compost_per_ton": 28.0,
}
def _offline_climate_estimate(latitude: float, longitude: float) -> dict[str, Any]:
    """Scientifically grounded latitude/agro-zone climate estimate when running offline."""
    abs_lat = abs(latitude)
    temp = round(max(6.0, min(36.0, 31.5 - 0.36 * abs_lat)), 1)
    is_south_asia = 20.0 <= latitude <= 36.0 and 62.0 <= longitude <= 82.0
    if is_south_asia:
        humidity = round(58.0 + max(0.0, (32.0 - abs_lat) * 1.1), 1)
        rainfall = round(max(45.0, min(280.0, 95.0 + (latitude - 24.0) * 12.0)), 1)
        soil_moisture = 0.24
    elif abs_lat < 23.5:
        humidity = 78.0
        rainfall = 185.0
        soil_moisture = 0.31
    else:
        humidity = 62.0
        rainfall = 105.0
        soil_moisture = 0.26
    return {
        "temperature_c": temp,
        "humidity_pct": humidity,
        "seasonal_rainfall_mm": rainfall,
        "soil_temp_0_6cm_c": round(temp + 1.2, 1),
        "soil_moisture_0_9cm_m3": soil_moisture,
        "et0_mm_day": round(max(2.1, temp * 0.19), 2),
        "solar_mj_m2_day": round(max(11.0, 22.5 - abs_lat * 0.18), 2),
        "wind_speed_m_s": 2.4,
        "dew_point_c": round(temp - ((100.0 - humidity) / 5.0), 1),
        "vpd_kpa": round(max(0.3, 0.045 * temp * (1.0 - humidity / 100.0)), 2),
    }
def fetch_nasa_open_meteo_climate(latitude: float, longitude: float) -> dict[str, Any]:
    """
    Fetch live soil-climate telemetry from 100% FREE Open-Meteo (Copernicus/GFS) and
    NASA POWER Climatology APIs (zero API keys required) to auto-fill precision soil models.
    """
    lat = round(max(-85.0, min(85.0, float(latitude))), 4)
    lon = round(max(-180.0, min(180.0, float(longitude))), 4)
    sources_used: list[str] = []
    temp_c = None
    humidity_pct = None
    rainfall_mm = None
    soil_temp_c = None
    soil_moisture_m3 = None
    et0_mm = None
    solar_mj = None
    wind_ms = None
    dew_point_c = None
    vpd_kpa = None
    try:
        om_url = (
            f"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}"
            "&current=temperature_2m,relative_humidity_2m,wind_speed_10m,dew_point_2m"
            "&hourly=soil_temperature_0cm,soil_moisture_3_to_9cm,vapour_pressure_deficit"
            "&daily=precipitation_sum,et0_fao_evapotranspiration,temperature_2m_mean"
            "&forecast_days=14&timezone=auto"
        )
        with httpx.Client(timeout=4.5, headers={"User-Agent": "TerraMind-MCP/2.0"}) as client:
            r = client.get(om_url)
            if r.status_code == 200:
                d = r.json()
                curr = d.get("current", {})
                daily = d.get("daily", {})
                hourly = d.get("hourly", {})
                temp_c = curr.get("temperature_2m")
                humidity_pct = curr.get("relative_humidity_2m")
                if curr.get("wind_speed_10m") is not None:
                    wind_ms = round(float(curr["wind_speed_10m"]) / 3.6, 2)
                if curr.get("dew_point_2m") is not None:
                    dew_point_c = round(float(curr["dew_point_2m"]), 1)
                precip_list = [x for x in (daily.get("precipitation_sum") or []) if x is not None]
                et0_list = [x for x in (daily.get("et0_fao_evapotranspiration") or []) if x is not None]
                if precip_list:
                    rainfall_mm = round(max(35.0, min(350.0, sum(precip_list) * 4.5)), 1)
                if et0_list:
                    et0_mm = round(sum(et0_list) / len(et0_list), 2)
                st_list = [x for x in (hourly.get("soil_temperature_0cm") or [])[:24] if x is not None]
                sm_list = [x for x in (hourly.get("soil_moisture_3_to_9cm") or [])[:24] if x is not None]
                vpd_list = [x for x in (hourly.get("vapour_pressure_deficit") or [])[:24] if x is not None]
                if st_list:
                    soil_temp_c = round(sum(st_list) / len(st_list), 1)
                if sm_list:
                    soil_moisture_m3 = round(sum(sm_list) / len(sm_list), 3)
                if vpd_list:
                    vpd_kpa = round(sum(vpd_list) / len(vpd_list), 2)
                sources_used.append("Open-Meteo Live Weather & Copernicus Soil Moisture API (Free)")
    except Exception:
        pass
    try:
        nasa_url = (
            "https://power.larc.nasa.gov/api/temporal/climatology/point"
            f"?parameters=T2M,RH2M,PRECTOTCORR,ALLSKY_SFC_SW_DWN,WS2M,T2MDEW&community=AG&longitude={lon}&latitude={lat}&format=JSON"
        )
        with httpx.Client(timeout=5.0, headers={"User-Agent": "TerraMind-MCP/2.0"}) as client:
            r = client.get(nasa_url)
            if r.status_code == 200:
                params = r.json().get("properties", {}).get("parameter", {})
                ann_t = params.get("T2M", {}).get("ANN")
                ann_rh = params.get("RH2M", {}).get("ANN")
                ann_pr = params.get("PRECTOTCORR", {}).get("ANN")
                ann_sol = params.get("ALLSKY_SFC_SW_DWN", {}).get("ANN")
                ann_ws = params.get("WS2M", {}).get("ANN")
                ann_dew = params.get("T2MDEW", {}).get("ANN")
                if ann_t is not None and ann_t > -90:
                    temp_c = round(float(ann_t), 1) if temp_c is None else round((temp_c + float(ann_t)) / 2.0, 1)
                if ann_rh is not None and ann_rh > 0:
                    humidity_pct = round(float(ann_rh), 1) if humidity_pct is None else round((humidity_pct + float(ann_rh)) / 2.0, 1)
                if ann_pr is not None and ann_pr >= 0:
                    rainfall_mm = round(max(25.0, min(420.0, float(ann_pr) * 90.0)), 1)
                if ann_sol is not None and ann_sol > 0:
                    solar_mj = round(float(ann_sol), 2)
                if ann_ws is not None and ann_ws >= 0 and wind_ms is None:
                    wind_ms = round(float(ann_ws), 2)
                if ann_dew is not None and ann_dew > -90 and dew_point_c is None:
                    dew_point_c = round(float(ann_dew), 1)
                sources_used.append("NASA POWER Agroclimatology API (Free Public Earth Science)")
    except Exception:
        pass
    fallback = _offline_climate_estimate(lat, lon)
    if not sources_used:
        sources_used.append("Offline Agro-Climatology Latitude Model (Air-Gapped Fallback)")
    final_temp = round(float(temp_c if temp_c is not None else fallback["temperature_c"]), 1)
    final_hum = round(float(humidity_pct if humidity_pct is not None else fallback["humidity_pct"]), 1)
    final_rain = round(float(rainfall_mm if rainfall_mm is not None else fallback["seasonal_rainfall_mm"]), 1)
    final_soil_t = round(float(soil_temp_c if soil_temp_c is not None else fallback["soil_temp_0_6cm_c"]), 1)
    final_soil_m = round(float(soil_moisture_m3 if soil_moisture_m3 is not None else fallback["soil_moisture_0_9cm_m3"]), 3)
    final_et0 = round(float(et0_mm if et0_mm is not None else fallback["et0_mm_day"]), 2)
    final_solar = round(float(solar_mj if solar_mj is not None else fallback["solar_mj_m2_day"]), 2)
    final_wind = round(float(wind_ms if wind_ms is not None else fallback["wind_speed_m_s"]), 2)
    final_dew = round(float(dew_point_c if dew_point_c is not None else fallback["dew_point_c"]), 1)
    final_vpd = round(float(vpd_kpa if vpd_kpa is not None else fallback["vpd_kpa"]), 2)
    suggested_season = "Kharif" if final_temp >= 23.0 and final_rain >= 95 else ("Rabi" if final_temp < 21.0 else "Zaid")
    if final_soil_m < 0.16:
        moisture_status = "Severe Root-Zone Dryness — Immediate Pre-Sowing Irrigation Required"
        ndvi_proxy = 0.28
    elif final_soil_m < 0.25:
        moisture_status = "Moderate Soil Moisture — Supplemental Irrigation Recommended"
        ndvi_proxy = 0.52
    else:
        moisture_status = "Optimal Soil Moisture Reserve — Favorable Germination Window"
        ndvi_proxy = 0.74
    resolved_location = f"{lat:.2f}°N, {lon:.2f}°E"
    try:
        nom_url = f"https://nominatim.openstreetmap.org/reverse?format=jsonv2&lat={lat}&lon={lon}&zoom=10"
        with httpx.Client(timeout=3.5, headers={"User-Agent": "TerraMind-MCP/2.0"}) as client:
            r = client.get(nom_url)
            if r.status_code == 200:
                addr = r.json().get("address", {})
                city = addr.get("city") or addr.get("town") or addr.get("county") or addr.get("state")
                country = addr.get("country")
                if city:
                    resolved_location = f"{city}, {country}" if country else city
    except Exception:
        pass
    return {
        "latitude": lat,
        "longitude": lon,
        "resolved_location": resolved_location,
        "mode": "live_nasa_open_meteo" if len(sources_used) > 0 and "Offline" not in sources_used[0] else "offline_climatology",
        "sources": sources_used,
        "temperature": final_temp,
        "humidity": final_hum,
        "rainfall": final_rain,
        "soil_temperature_c": final_soil_t,
        "soil_moisture_m3_m3": final_soil_m,
        "evapotranspiration_et0_mm_day": final_et0,
        "solar_radiation_mj_m2_day": final_solar,
        "wind_speed_m_s": final_wind,
        "dew_point_c": final_dew,
        "vapor_pressure_deficit_kpa": final_vpd,
        "moisture_status": moisture_status,
        "estimated_vegetation_vigor_index": ndvi_proxy,
        "suggested_season": suggested_season,
    }
from app.services.agronomy_rules_engine import (
    USD_TO_PKR as ENGINE_FX,
    calculate_honest_farm_roi,
)


def calculate_crop_economic_roi(
    top_crops: list[dict[str, Any]],
    fertilizer_prescription: dict[str, Any],
    fertility_class: str = "Moderate",
    currency: str = "PKR",
    soil_sample: dict[str, Any] | None = None,
    is_ood: bool = False,
) -> dict[str, Any]:
    """
    Full farm-level economic ROI engine (NFDC/PARC reference benchmarks):
    Accounts for Seed + Fertilizer/Amendments + Irrigation/Energy + Labour/Machinery + Land Prep/Transport,
    computes Worst/Expected/Best scenarios + Break-Even Yield & Price, and flags incomplete/OOD estimates.
    """
    s = soil_sample or {}
    honest = calculate_honest_farm_roi(
        top_crops=top_crops,
        current_n=float(s.get("nitrogen", 60.0)),
        current_p=float(s.get("phosphorus", 35.0)),
        current_k=float(s.get("potassium", 35.0)),
        current_ph=float(s.get("ph", 6.8)),
        current_ec=float(s.get("ec", 1.2)),
        organic_carbon=float(s.get("organic_carbon", 0.75)),
        currency=currency,
        sar=s.get("sar"),
        esp_pct=s.get("esp_pct"),
        cec_cmol_kg=s.get("cec_cmol_kg"),
        zinc_mg_kg=s.get("zinc_mg_kg"),
        is_ood=is_ood,
    )

    # Emit full rich fields PLUS backward-compatible aliases so existing UI/tests continue seamlessly
    enriched_crops: list[dict[str, Any]] = []
    for idx, row in enumerate(honest["crops"]):
        gross = float(row.get("gross_revenue_per_ha", 0.0))
        tot_cost = float(row.get("total_cost_per_ha", 0.0))
        fert_cost = float(row.get("fertilizer_cost_per_ha", 0.0))
        net = float(row.get("estimated_net_profit_per_ha", 0.0))
        enriched_crops.append({
            **row,
            "economic_rank": idx + 1,
            "ml_suitability_pct": row.get("ml_confidence_pct", 0.0),
            "expected_yield_tons_ha": row.get("expected_yield_t_ha", 0.0),
            "gross_revenue": gross,
            "fertilizer_and_amendment_cost": fert_cost,
            "total_production_cost": tot_cost,
            "expected_net_profit": net,
            "benefit_cost_ratio": round(gross / max(1.0, tot_cost), 2) if tot_cost > 0 else 0.0,
            "currency": honest["currency"],
        })

    return {
        "currency": honest["currency"],
        "symbol": honest["symbol"],
        "exchange_rate_pkr_per_usd": ENGINE_FX,
        "price_table_version": honest["price_table_version"],
        "disclaimer": honest["disclaimer"],
        "is_provisional": honest["is_provisional"],
        "provisional_reason": honest["provisional_reason"],
        "most_profitable_crop": honest["best_roi_crop"],
        "crops": enriched_crops,
    }
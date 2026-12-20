from __future__ import annotations
import base64
import io
import os
from typing import Any
import numpy as np
from PIL import Image
GEMINI_MODEL = os.getenv("GEMINI_MODEL", "gemini-2.5-flash")
def analyze_soil_or_leaf_image(
    image_bytes: bytes,
    sample_type: str = "soil",
    lab_context: dict[str, Any] | None = None,
    language: str = "en",
) -> dict[str, Any]:
    """
    Experimental Image Quality + Spectral Color-Index Screening fused with lab chemistry.
    Explicitly separates:
      1. Image Quality Validation (resolution, exposure, contrast)
      2. Experimental RGB/HSV Color Index Screening (NOT a validated clinical deficiency diagnosis)
      3. Optional Google Gemini Multimodal Assist (when GEMINI_API_KEY is configured)
    """
    lab = lab_context or {}
    img = Image.open(io.BytesIO(image_bytes)).convert("RGB")
    orig_w, orig_h = img.size
    img.thumbnail((384, 384))
    arr = np.asarray(img, dtype=np.float32) / 255.0
    r = arr[:, :, 0]
    g = arr[:, :, 1]
    b = arr[:, :, 2]
    brightness = (r + g + b) / 3.0
    mean_brightness = float(np.mean(brightness))
    contrast_std = float(np.std(brightness))
    quality_issues: list[str] = []
    if min(orig_w, orig_h) < 128:
        quality_issues.append(f"Low resolution ({orig_w}x{orig_h} px); capture >= 512px in daylight.")
    if mean_brightness < 0.14:
        quality_issues.append("Underexposed / too dark; retake in diffused natural daylight.")
    elif mean_brightness > 0.90:
        quality_issues.append("Overexposed / washed out; avoid direct harsh flash or specular glare.")
    if contrast_std < 0.04:
        quality_issues.append("Very low tonal contrast (possible solid/blurry frame).")
    image_quality = {
        "width_px": orig_w,
        "height_px": orig_h,
        "mean_brightness": round(mean_brightness, 3),
        "contrast_std": round(contrast_std, 3),
        "passed": len(quality_issues) == 0,
        "issues": quality_issues,
    }
    max_c = np.maximum(np.maximum(r, g), b)
    min_c = np.minimum(np.minimum(r, g), b)
    saturation = np.where(max_c > 1e-5, (max_c - min_c) / max_c, 0.0)
    # Agronomic spectral indices
    exg = float(np.mean(2.0 * g - r - b))  # Excess Green Index
    chlorosis_ratio = float(np.mean((r > 0.52) & (g > 0.48) & (b < 0.35) & (r >= g * 0.90)))
    healthy_green_ratio = float(np.mean((g > r * 1.08) & (g > b * 1.12) & (g > 0.22)))
    dark_humus_ratio = float(np.mean((brightness < 0.32) & (saturation < 0.45)))
    salt_crust_ratio = float(np.mean((brightness > 0.78) & (saturation < 0.14)))
    iron_oxide_ratio = float(np.mean((r > g * 1.18) & (r > b * 1.35) & (brightness > 0.18) & (brightness < 0.65)))
    ph = float(lab.get("ph", 6.8))
    ec = float(lab.get("ec", 1.2))
    nitrogen = float(lab.get("nitrogen", 60.0))
    oc = float(lab.get("organic_carbon", 0.75))
    findings: list[str] = []
    findings_ur: list[str] = []
    severity = "Normal"
    is_leaf = sample_type.lower() == "leaf" or healthy_green_ratio > 0.28 or chlorosis_ratio > 0.22
    if is_leaf:
        detected_subject = "Crop Leaf / Canopy Sample"
        if chlorosis_ratio > 0.16 and ph >= 7.8:
            severity = "High"
            findings.append(
                f"Detected pronounced yellowing/chlorosis ({chlorosis_ratio * 100:.1f}% leaf area) paired with alkaline soil pH ({ph:.2f}) — strong indicator of lime-induced Iron (Fe) / Zinc (Zn) micronutrient lockup."
            )
            findings_ur.append(
                f"پتوں میں زردی/کلوروسس ({chlorosis_ratio * 100:.1f}%) اور بلند پی ایچ ({ph:.2f}) کی نشاندہی ہوئی ہے — یہ آئرن (Fe) اور زنک (Zn) کی کمی کی علامت ہے۔ چیلیٹڈ زنک/آئرن اسپرے تجویز کیا جاتا ہے۔"
            )
        elif chlorosis_ratio > 0.14 or (nitrogen < 35 and healthy_green_ratio < 0.35):
            severity = "Moderate"
            findings.append(
                f"Visual canopy yellowing ({chlorosis_ratio * 100:.1f}%) aligns with low nitrogen reserve (N={nitrogen:.0f} kg/ha) — apply split urea or foliar nitrogen boost."
            )
            findings_ur.append(
                f"پتوں کی ہلکی زردی ({chlorosis_ratio * 100:.1f}%) نائٹروجن کی کمی (N={nitrogen:.0f}) سے مطابقت رکھتی ہے — یوریا کی قسط وار خوراک دیں۔"
            )
        else:
            findings.append(
                f"Healthy chlorophyll reflectance (Excess Green Index={exg:+.3f}, green canopy={healthy_green_ratio * 100:.1f}%) with no severe visual necrosis detected."
            )
            findings_ur.append(
                f"پتوں میں سبز مادہ (کلوروفل) صحت مند سطح پر ہے ({healthy_green_ratio * 100:.1f}%) اور شدید کمی کی علامات نہیں ہیں۔"
            )
    else:
        detected_subject = "Agricultural Soil Core / Topsoil Sample"
        if salt_crust_ratio > 0.12 or (salt_crust_ratio > 0.05 and ec >= 3.5):
            severity = "Critical" if ec >= 3.8 else "High"
            findings.append(
                f"White surface reflectance ({salt_crust_ratio * 100:.1f}% area) combined with EC={ec:.2f} dS/m confirms active surface salt efflorescence — prioritize gypsum incorporation & pre-sowing leaching."
            )
            findings_ur.append(
                f"مٹی کی سطح پر سفید نمکیات ({salt_crust_ratio * 100:.1f}%) اور بلند EC ({ec:.2f} dS/m) کلر/شور زدہ زمین کی تصدیق کرتے ہیں — جپسم اور لیچنگ آبپاشی فوری کریں۔"
            )
        if dark_humus_ratio > 0.35:
            findings.append(
                f"Rich dark Munsell soil hue ({dark_humus_ratio * 100:.1f}% dark humus pixels) supports strong organic carbon & moisture-holding capacity (Lab OC={oc:.2f}%)."
            )
            findings_ur.append(
                f"گہرا بھورا/سیاہ رنگ ({dark_humus_ratio * 100:.1f}%) زمین میں نامیاتی مادے اور زرخیزی کی عمدہ علامت ہے۔"
            )
        elif dark_humus_ratio < 0.12:
            if severity == "Normal":
                severity = "Moderate"
            findings.append(
                f"Pale soil chroma ({dark_humus_ratio * 100:.1f}% dark humus) suggests low organic matter; add 6-10 tons/ha compost or green manure."
            )
            findings_ur.append(
                "مٹی کا ہلکا رنگ نامیاتی مادے کی کمی ظاہر کرتا ہے؛ گوبر کی گلی سڑی کھاد یا کمپوسٹ شامل کریں۔"
            )
        if iron_oxide_ratio > 0.25:
            findings.append(
                f"Warm reddish-brown ferric oxide tone ({iron_oxide_ratio * 100:.1f}%) indicates well-aerated drainage without chronic waterlogging."
            )
            findings_ur.append(
                "سرخی مائل بھورا رنگ زمین میں بہتر نکاسی آب اور آکسیجن کی دستیابی کو ظاہر کرتا ہے۔"
            )
    if not findings:
        findings.append("Visual soil matrix appears structurally uniform; follow laboratory NPK & pH prescription.")
        findings_ur.append("مٹی کی ظاہری ساخت متوازن ہے؛ لیبارٹری کے NPK اور pH نسخے پر عمل کریں۔")
    gemini_vision_summary = None
    engine_mode = "experimental_spectral_color_heuristic"
    api_key = os.getenv("GEMINI_API_KEY", "").strip()
    if api_key:
        try:
            from google import genai
            from google.genai import types
            client = genai.Client(api_key=api_key)
            lang_note = "Respond in clear Urdu (اردو) with technical terms in parentheses." if language == "ur" else "Respond concisely in English."
            prompt = (
                f"You are an expert soil scientist & plant pathologist. Inspect this {detected_subject} image "
                f"alongside lab values (N={nitrogen}, pH={ph}, EC={ec} dS/m, OC={oc}%). "
                f"Never present visual color alone as a confirmed lab diagnosis; note any uncertainty clearly. "
                f"Give 3 concise bullet points covering visual signs and recommended lab verification. {lang_note}"
            )
            res = client.models.generate_content(
                model=GEMINI_MODEL,
                contents=[
                    prompt,
                    types.Part.from_bytes(data=image_bytes, mime_type="image/jpeg"),
                ],
            )
            gemini_vision_summary = (res.text or "").strip()
            if gemini_vision_summary:
                engine_mode = "google_gemini_multimodal_assist_experimental"
        except Exception:
            pass
    return {
        "engine_mode": engine_mode,
        "is_experimental": True,
        "validation_status": "EXPERIMENTAL_UNVALIDATED_SCREENING",
        "scientific_disclaimer": (
            "Experimental RGB/HSV color-index screening — NOT a validated clinical diagnosis of Fe/Zn/N deficiency "
            "or soil salinity. Confirm all visual flags via laboratory DTPA/EC/pH testing."
        ),
        "image_quality": image_quality,
        "detected_subject": detected_subject,
        "visual_severity": severity,
        "spectral_metrics": {
            "excess_green_index": round(exg, 4),
            "chlorosis_yellow_pct": round(chlorosis_ratio * 100.0, 2),
            "healthy_canopy_pct": round(healthy_green_ratio * 100.0, 2),
            "dark_humus_pct": round(dark_humus_ratio * 100.0, 2),
            "white_salt_crust_pct": round(salt_crust_ratio * 100.0, 2),
            "iron_oxide_pct": round(iron_oxide_ratio * 100.0, 2),
        },
        "findings_en": findings,
        "findings_ur": findings_ur,
        "gemini_vision_summary": gemini_vision_summary,
    }
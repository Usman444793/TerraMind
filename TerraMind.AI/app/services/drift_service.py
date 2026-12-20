from __future__ import annotations
import json
import math
from pathlib import Path
from typing import Any
import numpy as np
ARTIFACTS_DIR = Path(__file__).resolve().parent.parent.parent / "artifacts"
def compute_psi_drift_report(production_samples: list[dict[str, Any]],artifacts_dir: Path = ARTIFACTS_DIR,) -> dict[str, Any]:
    ref_path = artifacts_dir / "reference_stats.json"
    if not ref_path.exists():
        return {"status": "unavailable", "message": "reference_stats.json not found."}
    ref_stats = json.loads(ref_path.read_text(encoding="utf-8"))
    if len(production_samples) < 3:
        return {
            "status": "insufficient_samples",
            "sample_count": len(production_samples),
            "overall_psi": 0.0,
            "drift_alert": False,
            "features": [],
            "message": "Collect at least 3 production soil samples to compute PSI drift.",
        }
    key_map = {
        "N": "nitrogen",
        "P": "phosphorus",
        "K": "potassium",
        "ph": "ph",
        "ec": "ec",
        "organic_carbon": "organic_carbon",
        "temperature": "temperature",
        "rainfall": "rainfall",
    }
    feature_reports = []
    psi_values = []
    for ref_col, payload_key in key_map.items():
        if ref_col not in ref_stats:
            continue
        meta = ref_stats[ref_col]
        vals = [
            float(s[payload_key])
            for s in production_samples
            if payload_key in s and s[payload_key] is not None
        ]
        if not vals:
            continue
        arr = np.asarray(vals, dtype=float)
        edges = np.asarray(meta["bin_edges"], dtype=float)
        expected_props = np.asarray(meta["bin_proportions"], dtype=float)
        padded_edges = edges.copy()
        padded_edges[0] = -np.inf
        padded_edges[-1] = np.inf
        hist, _ = np.histogram(arr, bins=padded_edges)
        actual_props = (hist + 1e-6) / (hist.sum() + 1e-6 * len(hist))
        psi = float(np.sum((actual_props - expected_props) * np.log(actual_props / expected_props)))
        psi = round(max(0.0, psi), 4)
        psi_values.append(psi)
        status = "Healthy" if psi < 0.10 else ("Moderate Shift" if psi < 0.20 else "Drift Alert")
        z_shift = round((float(np.mean(arr)) - meta["mean"]) / max(1e-6, meta["std"]), 2)
        feature_reports.append(
            {
                "feature": ref_col,
                "train_mean": meta["mean"],
                "live_mean": round(float(np.mean(arr)), 3),
                "z_score_shift": z_shift,
                "psi": psi,
                "status": status,
            }
        )
    feature_reports.sort(key=lambda x: x["psi"], reverse=True)
    overall_psi = round(float(np.mean(psi_values)), 4) if psi_values else 0.0
    max_psi = max(psi_values) if psi_values else 0.0
    drift_alert = max_psi >= 0.20 or overall_psi >= 0.18
    return {
        "status": "drift_alert" if drift_alert else ("moderate_shift" if max_psi >= 0.10 else "healthy"),
        "sample_count": len(production_samples),
        "overall_psi": overall_psi,
        "max_feature_psi": max_psi,
        "drift_alert": drift_alert,
        "recommendation": (
            "Significant soil distribution shift detected — schedule model retraining with new lab batch."
            if drift_alert
            else "Live soil chemistry remains well-aligned with the training distribution."
        ),
        "features": feature_reports,
    }
"""
TerraMind Tier 3 Geospatial Covariate Downloader — Global SoilGrids 2.0 (1 km Aggregated GeoTIFFs)
--------------------------------------------------------------------------------------------------
Downloads the official ISRIC SoilGrids 1 km global GeoTIFF collection (14 properties x 6 depths)
with retry/backoff, atomic `.part` writes, and download audit report.

IMPORTANT SCIENTIFIC PROVENANCE RULE:
SoilGrids rasters are model-derived spatial predictions trained on WoSIS observations.
NEVER mix SoilGrids raster predictions with WoSIS laboratory rows as independent ground-truth
training samples; keep them strictly separated in `data/Global_SoilGrids_1km` (Tier 3 covariates).
"""

from __future__ import annotations

import time
from pathlib import Path

import requests
from requests.adapters import HTTPAdapter
from tqdm import tqdm
from urllib3.util.retry import Retry

BASE_URL = "https://files.isric.org/soilgrids/latest/data_aggregated/1000m/"
OUTPUT = Path(__file__).resolve().parent.parent / "data" / "Global_SoilGrids_1km"

PROPERTIES = [
    "bdod", "cec", "cfvo", "clay",
    "nitrogen", "ocd", "ocs", "phh2o",
    "sand", "silt", "soc",
    "wv0010", "wv0033", "wv1500",
]

DEPTHS = [
    "0-5cm",
    "5-15cm",
    "15-30cm",
    "30-60cm",
    "60-100cm",
    "100-200cm",
]


def download_global_soilgrids() -> None:
    OUTPUT.mkdir(parents=True, exist_ok=True)
    session = requests.Session()
    retry = Retry(
        total=5,
        connect=5,
        read=5,
        backoff_factor=2,
        status_forcelist=[429, 500, 502, 503, 504],
        allowed_methods=["GET"],
    )
    session.mount("https://", HTTPAdapter(max_retries=retry))

    total = len(PROPERTIES) * len(DEPTHS)
    success = 0
    failed: list[tuple[str, str]] = []

    print("GLOBAL TERRAMIND SOILGRIDS 1KM DOWNLOAD")
    print("Total expected files:", total)

    for prop in PROPERTIES:
        folder = OUTPUT / prop
        folder.mkdir(exist_ok=True)
        for depth in DEPTHS:
            filename = f"{prop}_{depth}_mean_1000.tif"
            url = f"{BASE_URL}{prop}/{filename}"
            destination = folder / filename
            temporary = folder / (filename + ".part")

            if destination.exists() and destination.stat().st_size > 0:
                print("Already downloaded:", filename)
                success += 1
                continue

            print(f"\nDownloading: {filename}")
            try:
                with session.get(url, stream=True, timeout=(30, 180)) as response:
                    response.raise_for_status()
                    expected = int(response.headers.get("Content-Length", 0))
                    with open(temporary, "wb") as f, tqdm(
                        total=expected or None,
                        unit="B",
                        unit_scale=True,
                        desc=filename,
                    ) as progress:
                        for chunk in response.iter_content(chunk_size=1024 * 1024):
                            if chunk:
                                f.write(chunk)
                                progress.update(len(chunk))

                if not temporary.exists() or temporary.stat().st_size == 0:
                    raise RuntimeError("Empty download")
                if expected and temporary.stat().st_size != expected:
                    raise RuntimeError("Incomplete file")

                temporary.replace(destination)
                success += 1
                print("SUCCESS:", filename)
            except Exception as error:
                print("FAILED:", filename, error)
                failed.append((filename, str(error)))
                if temporary.exists():
                    temporary.unlink()
                time.sleep(3)

    report = OUTPUT / "download_report.txt"
    with open(report, "w", encoding="utf-8") as f:
        f.write(f"Successful: {success}/{total}\n")
        f.write(f"Failed: {len(failed)}\n\n")
        for filename, error in failed:
            f.write(f"{filename}: {error}\n")

    print("\nDOWNLOAD FINISHED")
    print("Successful:", success, "Failed:", len(failed))
    print("Report:", report)


if __name__ == "__main__":
    download_global_soilgrids()

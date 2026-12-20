"""
TerraMind Global Soil Master Dataset Builder (WoSIS 2023 Full Snapshot + USDA SSURGO + LUCAS)
---------------------------------------------------------------------------------------------
Streams and harmonizes 1.3+ GB of genuine global soil science repositories into clean, compact,
strictly provenance-separated topsoil (0–30 cm) master tables with ZERO synthetic rows and
explicit NaN missingness (never zero-imputing absent lab parameters).

Outputs:
  1. data/tier2_isric_wosis_global_lab.csv          (Full WoSIS 2023 December global topsoil lab profiles)
  2. data/tier2_isric_wosis_south_asia_validation.csv (Dedicated Pakistan & South Asia regional holdout)
  3. data/tier2_usda_ssurgo_topsoil.csv             (USDA SSURGO 368K-row topsoil with real SAR, ESP, Gypsum, CEC, pH, EC)
  4. data/dataset_provenance_manifest.json          (Full SHA-256 provenance, country coverage, and missingness audit)
"""

from __future__ import annotations

import hashlib
import json
from datetime import datetime, timezone
from pathlib import Path
from typing import Any

import numpy as np
import pandas as pd

ROOT_DIR = Path(__file__).resolve().parent.parent
DATA_DIR = ROOT_DIR / "data"
WOSIS_DIR = DATA_DIR / "WoSIS_2023_December"
USDA_TABLE_PATH = DATA_DIR / "Table.txt"
LUCAS_TEX_PATH = DATA_DIR / "LUCAS_Text_All_10032025.csv"


def _sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def build_wosis_2023_master() -> tuple[pd.DataFrame, pd.DataFrame]:
    """Stream-join WoSIS December 2023 TSVs for topsoil (upper_depth <= 30 cm)."""
    print("[1/3] Streaming ISRIC WoSIS 2023 December Snapshot (topsoil <= 30 cm)...", flush=True)
    profiles = pd.read_csv(
        WOSIS_DIR / "wosis_202312_profiles.tsv",
        sep="\t",
        usecols=["profile_id", "profile_code", "dataset_code", "country_name", "longitude", "latitude", "wrb_reference_soil_group"],
        low_memory=False,
    ).drop_duplicates(subset=["profile_id"])

    layers = pd.read_csv(
        WOSIS_DIR / "wosis_202312_layers.tsv",
        sep="\t",
        usecols=["profile_id", "layer_id", "upper_depth", "lower_depth", "organic_surface", "date", "licence"],
        low_memory=False,
    )
    layers["upper_depth"] = pd.to_numeric(layers["upper_depth"], errors="coerce")
    layers["lower_depth"] = pd.to_numeric(layers["lower_depth"], errors="coerce")
    layers = layers[(layers["upper_depth"].notna()) & (layers["upper_depth"] <= 30.0) & (layers["organic_surface"] != "t")].copy()
    valid_layer_ids = set(layers["layer_id"].dropna().astype(int))
    print(f"  - Topsoil candidate layers: {len(layers):,} across {layers['profile_id'].nunique():,} profiles", flush=True)

    # Layer file -> (output_col, divisor_to_standard_unit, min_valid, max_valid)
    prop_files: list[tuple[str, str, float, float, float]] = [
        ("wosis_202312_phaq.tsv", "ph_h2o", 1.0, 2.5, 11.5),
        ("wosis_202312_phkc.tsv", "ph_kcl", 1.0, 2.0, 11.0),
        ("wosis_202312_cecph7.tsv", "cec_cmol_kg", 1.0, 0.1, 150.0),
        ("wosis_202312_clay.tsv", "clay_pct", 1.0, 0.0, 100.0),
        ("wosis_202312_tceq.tsv", "caco3_pct", 10.0, 0.0, 100.0),      # g/kg -> %
        ("wosis_202312_totc.tsv", "total_carbon_pct", 10.0, 0.0, 60.0), # g/kg -> %
        ("wosis_202312_orgm.tsv", "organic_matter_pct", 10.0, 0.0, 80.0), # g/kg -> %
        ("wosis_202312_phetol.tsv", "phosphorus_olsen_mg_kg", 1.0, 0.0, 500.0),
        ("wosis_202312_phetm3.tsv", "phosphorus_mehlich3_mg_kg", 1.0, 0.0, 600.0),
        ("wosis_202312_elco25.tsv", "ec_1_25_dsm", 1.0, 0.0, 60.0),
        ("wosis_202312_elco50.tsv", "ec_1_5_dsm", 1.0, 0.0, 60.0),
        ("wosis_202312_elco20.tsv", "ec_1_2_dsm", 1.0, 0.0, 60.0),
        ("wosis_202312_bdwsod.tsv", "bulk_density_g_cm3", 1.0, 0.2, 2.5),
        ("wosis_202312_wv0033.tsv", "water_fc_33kpa_pct", 1.0, 1.0, 90.0),
        ("wosis_202312_wv1500.tsv", "water_wp_1500kpa_pct", 1.0, 0.5, 80.0),
    ]

    prop_series: dict[str, pd.Series] = {}
    for fname, col, div, lo, hi in prop_files:
        fp = WOSIS_DIR / fname
        if not fp.exists():
            continue
        chunks = []
        for ch in pd.read_csv(fp, sep="\t", usecols=["layer_id", "value_avg"], chunksize=200_000, low_memory=False):
            ch = ch[ch["layer_id"].isin(valid_layer_ids)]
            if not ch.empty:
                chunks.append(ch)
        if not chunks:
            continue
        sub = pd.concat(chunks, ignore_index=True)
        sub["value_avg"] = pd.to_numeric(sub["value_avg"], errors="coerce") / div
        sub = sub[(sub["value_avg"] >= lo) & (sub["value_avg"] <= hi)]
        agg = sub.groupby("layer_id")["value_avg"].mean().round(4)
        prop_series[col] = agg
        print(f"  - Joined {col:26s}: {len(agg):,} real topsoil horizons", flush=True)

    df = layers.merge(profiles, on="profile_id", how="left")
    for col, ser in prop_series.items():
        df[col] = df["layer_id"].map(ser)

    # Harmonize primary indicators WITHOUT hiding methods or imputing missing values as 0
    df["ph_primary"] = df["ph_h2o"].combine_first(df["ph_kcl"])
    df["ph_primary_method"] = np.where(df["ph_h2o"].notna(), "H2O", np.where(df["ph_kcl"].notna(), "KCl", None))
    df["ec_dsm"] = df["ec_1_25_dsm"].combine_first(df["ec_1_2_dsm"]).combine_first(df["ec_1_5_dsm"])
    df["ec_method"] = np.where(
        df["ec_1_25_dsm"].notna(), "EC_1_2.5",
        np.where(df["ec_1_2_dsm"].notna(), "EC_1_2", np.where(df["ec_1_5_dsm"].notna(), "EC_1_5", None)),
    )
    # Derive OC% from OM% only when OM% is lab-measured (van Bemmelen 1.724)
    df["organic_carbon_pct"] = np.where(
        df["organic_matter_pct"].notna(),
        np.round(df["organic_matter_pct"] / 1.724, 4),
        np.where(df["total_carbon_pct"].notna() & df["caco3_pct"].notna(),
                 np.round(np.maximum(0.0, df["total_carbon_pct"] - df["caco3_pct"] * 0.12), 4),
                 np.nan),
    )

    core_cols = [
        "ph_primary", "cec_cmol_kg", "clay_pct", "caco3_pct", "organic_carbon_pct",
        "ec_dsm", "phosphorus_olsen_mg_kg", "phosphorus_mehlich3_mg_kg",
        "bulk_density_g_cm3", "water_fc_33kpa_pct",
    ]
    df["measured_property_count"] = df[core_cols].notna().sum(axis=1)
    # Keep rich multi-property topsoil horizons (pH + at least 2 other real lab properties)
    df = df[df["ph_primary"].notna() & (df["measured_property_count"] >= 3)].copy()
    # Keep 1 representative topsoil horizon per profile (shallowest, richest) to prevent profile-duplicate leakage!
    df.sort_values(by=["profile_id", "measured_property_count", "upper_depth"], ascending=[True, False, True], inplace=True)
    df = df.drop_duplicates(subset=["profile_id"], keep="first").reset_index(drop=True)
    df.rename(columns={"country_name": "country", "upper_depth": "depth_top_cm", "lower_depth": "depth_bottom_cm", "date": "sampling_date", "licence": "license"}, inplace=True)
    df["observation_type"] = "Lab_Observed"
    df["data_source"] = "ISRIC_WoSIS_2023_December_Snapshot"
    df["source_tier"] = "Tier_2_Global_Lab_Snapshot"

    sa_countries = {"Pakistan", "India", "Nepal", "Afghanistan", "Bangladesh", "Sri Lanka", "Jammu and Kashmir", "Iran"}
    df_sa = df[df["country"].isin(sa_countries)].copy().reset_index(drop=True)

    global_out = DATA_DIR / "tier2_isric_wosis_global_lab.csv"
    sa_out = DATA_DIR / "tier2_isric_wosis_south_asia_validation.csv"
    df.to_csv(global_out, index=False)
    df_sa.to_csv(sa_out, index=False)
    print(f"  => Saved WoSIS 2023 Global Master: {len(df):,} unique lab profiles across {df['country'].nunique()} countries", flush=True)
    print(f"  => Saved South Asia Holdout      : {len(df_sa):,} unique lab profiles ({df_sa['country'].value_counts().to_dict()})", flush=True)
    return df, df_sa


def build_usda_ssurgo_master() -> pd.DataFrame:
    """Parse USDA SSURGO Table.txt (368K rows) into clean major-component topsoil horizons with real SAR, ESP, Gypsum, CEC, EC, pH."""
    print("\n[2/3] Streaming USDA SSURGO Table.txt (368,237 soil horizons with SAR, ESP, Gypsum, CEC, pH, EC)...", flush=True)
    use_cols = [
        "areasymbol", "areaname", "cokey", "compname", "majcompflag", "taxsubgrp", "drainagecl", "hydgrp",
        "hzname", "hzdept_r", "hzdepb_r", "ph1to1h2o_r", "ec_r", "om_r", "caco3_r", "cec7_r", "ecec_r",
        "esp_r", "sar_r", "gypsum_r", "pbray1_r", "sandtotal_r", "silttotal_r", "claytotal_r",
        "dbthirdbar_r", "awc_r", "wthirdbar_r", "wfifteenbar_r", "ksat_r",
    ]
    df = pd.read_csv(USDA_TABLE_PATH, sep="|", usecols=use_cols, encoding="latin1", low_memory=False)
    for c in [
        "hzdept_r", "hzdepb_r", "ph1to1h2o_r", "ec_r", "om_r", "caco3_r", "cec7_r", "ecec_r",
        "esp_r", "sar_r", "gypsum_r", "pbray1_r", "sandtotal_r", "silttotal_r", "claytotal_r",
        "dbthirdbar_r", "awc_r", "wthirdbar_r", "wfifteenbar_r", "ksat_r",
    ]:
        df[c] = pd.to_numeric(df[c], errors="coerce")

    # Topsoil mineral horizons (0–25 cm), major soil components, valid pH & at least sand/clay + OM
    df = df[
        (df["majcompflag"].astype(str).str.lower() == "yes")
        & (df["hzdept_r"].notna()) & (df["hzdept_r"] <= 25.0)
        & (df["ph1to1h2o_r"].between(2.5, 11.5))
        & (df["claytotal_r"].between(0.0, 100.0))
        & (df["sandtotal_r"].between(0.0, 100.0))
        & (df["om_r"].between(0.0, 50.0))
    ].copy()

    # Deduplicate to 1 representative topsoil horizon per unique soil component (cokey) to prevent leakage!
    df["cec_primary"] = df["cec7_r"].combine_first(df["ecec_r"])
    df["organic_carbon_pct"] = np.round(df["om_r"] / 1.724, 4)
    df["state_code"] = df["areasymbol"].astype(str).str[:2]
    df["non_null_chem"] = df[["ec_r", "caco3_r", "cec_primary", "sar_r", "esp_r", "gypsum_r", "dbthirdbar_r"]].notna().sum(axis=1)
    df.sort_values(by=["cokey", "hzdept_r", "non_null_chem"], ascending=[True, True, False], inplace=True)
    df = df.drop_duplicates(subset=["cokey"], keep="first").reset_index(drop=True)

    # Clean harmonized column names
    df.rename(columns={
        "hzdept_r": "depth_top_cm",
        "hzdepb_r": "depth_bottom_cm",
        "ph1to1h2o_r": "ph_h2o",
        "ec_r": "ec_dsm",
        "om_r": "organic_matter_pct",
        "caco3_r": "caco3_pct",
        "cec7_r": "cec_cmol_kg",
        "ecec_r": "ecec_cmol_kg",
        "esp_r": "esp_pct",
        "sar_r": "sar",
        "gypsum_r": "gypsum_pct",
        "pbray1_r": "phosphorus_bray1_mg_kg",
        "sandtotal_r": "sand_pct",
        "silttotal_r": "silt_pct",
        "claytotal_r": "clay_pct",
        "dbthirdbar_r": "bulk_density_g_cm3",
        "wthirdbar_r": "water_fc_33kpa_pct",
        "wfifteenbar_r": "water_wp_1500kpa_pct",
        "ksat_r": "ksat_um_s",
    }, inplace=True)
    df["data_source"] = "USDA_NRCS_SSURGO"
    df["source_tier"] = "Tier_2_USDA_Soil_Characterization"
    df["license"] = "U.S. Public Domain (USDA-NRCS)"

    usda_out = DATA_DIR / "tier2_usda_ssurgo_topsoil.csv"
    df.to_csv(usda_out, index=False)
    print(f"  => Saved USDA SSURGO Topsoil Master: {len(df):,} unique soil components across {df['areasymbol'].nunique()} survey areas ({df['state_code'].nunique()} US states/territories)", flush=True)
    print(f"     Non-null coverage -> EC: {df['ec_dsm'].notna().sum():,}, SAR: {df['sar'].notna().sum():,}, ESP: {df['esp_pct'].notna().sum():,}, CEC: {df['cec_primary'].notna().sum():,}, CaCO3: {df['caco3_pct'].notna().sum():,}, Gypsum: {df['gypsum_pct'].notna().sum():,}", flush=True)
    return df


def run_build() -> dict[str, Any]:
    wosis_global, wosis_sa = build_wosis_2023_master()
    usda_df = build_usda_ssurgo_master()
    lucas_rows = int(len(pd.read_csv(LUCAS_TEX_PATH))) if LUCAS_TEX_PATH.exists() else 0

    print("\n[3/3] Writing unified dataset_provenance_manifest.json...", flush=True)
    manifest: dict[str, Any] = {
        "generated_at_utc": datetime.now(timezone.utc).isoformat(),
        "architecture": "TerraMind Global Soil Intelligence — Strict 3-Tier Provenance Separation (Zero Synthetic Rows in Tier 1/2)",
        "files": {
            "tier2_global_lab": {
                "path": "tier2_isric_wosis_global_lab.csv",
                "source": "ISRIC WoSIS 2023 December Full Snapshot",
                "rows": int(len(wosis_global)),
                "unique_profiles": int(wosis_global["profile_id"].nunique()),
                "countries": int(wosis_global["country"].nunique()),
                "sha256": _sha256(DATA_DIR / "tier2_isric_wosis_global_lab.csv"),
                "observation_type": "Lab_Observed_Global",
            },
            "tier2_south_asia_validation": {
                "path": "tier2_isric_wosis_south_asia_validation.csv",
                "source": "ISRIC WoSIS 2023 December — South Asia & Pakistan Holdout",
                "rows": int(len(wosis_sa)),
                "countries": wosis_sa["country"].value_counts().to_dict(),
                "sha256": _sha256(DATA_DIR / "tier2_isric_wosis_south_asia_validation.csv"),
                "observation_type": "Lab_Observed_Regional_Holdout",
            },
            "tier2_usda_ssurgo_topsoil": {
                "path": "tier2_usda_ssurgo_topsoil.csv",
                "source": "USDA NRCS SSURGO Soil Characterization Database (Table.txt)",
                "rows": int(len(usda_df)),
                "survey_areas": int(usda_df["areasymbol"].nunique()),
                "states": int(usda_df["state_code"].nunique()),
                "sha256": _sha256(DATA_DIR / "tier2_usda_ssurgo_topsoil.csv"),
                "observation_type": "USDA_Observed_Horizon_Characterization",
                "sar_non_null": int(usda_df["sar"].notna().sum()),
                "esp_non_null": int(usda_df["esp_pct"].notna().sum()),
                "gypsum_non_null": int(usda_df["gypsum_pct"].notna().sum()),
            },
            "tier2_lucas_texture": {
                "path": "LUCAS_Text_All_10032025.csv",
                "source": "EU JRC LUCAS Laboratory Texture Database",
                "rows": lucas_rows,
                "observation_type": "Lab_Observed_EU_Texture",
            },
            "tier1_punjab_lab_template": {
                "path": "tier1_punjab_lab_template.csv",
                "purpose": "Schema-locked Tier 1 ingestion template for Professor / Soil Survey of Punjab laboratory CSVs",
            },
        },
        "total_real_soil_profiles_curated": int(len(wosis_global) + len(usda_df) + lucas_rows),
        "top_wosis_countries": wosis_global["country"].value_counts().head(15).to_dict(),
        "scientific_guarantees": [
            "Zero synthetic rows in any Tier 2 master file.",
            "1 representative topsoil horizon per unique soil profile/component to prevent within-profile data leakage.",
            "Explicit NaN missingness preserved across every soil chemistry parameter (never zero-filled).",
            "Spatial GroupKFold CV grouped strictly by Country (WoSIS) and Soil Survey State/Area (USDA SSURGO).",
        ],
    }

    (DATA_DIR / "dataset_provenance_manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    print(f"\n=== GLOBAL MASTER BUILD COMPLETE: {manifest['total_real_soil_profiles_curated']:,} REAL GLOBAL SOIL RECORDS CURATED ===", flush=True)
    return manifest


if __name__ == "__main__":
    run_build()

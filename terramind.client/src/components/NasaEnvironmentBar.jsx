import { useEffect, useState } from 'react';
import { api } from '../services/api';
import { IconSearch } from './Icons';

/**
 * Full-Width Dynamic Global Location Search + Live NASA POWER & Open-Meteo Environmental Command Bar.
 * Supports ANY location worldwide via 100% free Open-Meteo Global Geocoding, browser GPS, or custom lat/lon.
 */
export function NasaEnvironmentBar({
  geoTelemetry,
  geoLoading,
  onUseGps,
  onSelectCoordinates
}) {
  const [query, setQuery] = useState('');
  const [results, setResults] = useState([]);
  const [searching, setSearching] = useState(false);
  const [dropdownOpen, setDropdownOpen] = useState(false);

  useEffect(() => {
    const trimmed = query.trim();
    if (trimmed.length < 2) {
      return;
    }
    let active = true;
    const timer = setTimeout(async () => {
      setSearching(true);
      try {
        const res = await api.searchLocations(trimmed);
        if (active) {
          setResults(res.results || []);
          setDropdownOpen(true);
        }
      } catch {
        if (active) setResults([]);
      } finally {
        if (active) setSearching(false);
      }
    }, 320);

    return () => {
      active = false;
      clearTimeout(timer);
    };
  }, [query]);

  const handleSelectPlace = (place) => {
    const fullLabel = [place.name, place.admin1, place.country].filter(Boolean).join(', ');
    setQuery(fullLabel);
    setDropdownOpen(false);
    onSelectCoordinates(place.latitude, place.longitude, fullLabel);
  };

  const handleManualSubmit = (e) => {
    e.preventDefault();
    // Allow direct "lat, lon" paste (e.g. "31.52, 74.35")
    const coordMatch = query.trim().match(/^(-?\d+(?:\.\d+)?)\s*,\s*(-?\d+(?:\.\d+)?)$/);
    if (coordMatch) {
      const lat = parseFloat(coordMatch[1]);
      const lon = parseFloat(coordMatch[2]);
      if (lat >= -85 && lat <= 85 && lon >= -180 && lon <= 180) {
        setDropdownOpen(false);
        onSelectCoordinates(lat, lon, null);
        return;
      }
    }
    if (results.length > 0) {
      handleSelectPlace(results[0]);
    }
  };

  const metrics = geoTelemetry
    ? [
        {
          label: 'Soil Moisture (0-9cm)',
          val: `${geoTelemetry.soil_moisture_m3_m3 ?? '—'} m³/m³`,
          accent: (geoTelemetry.soil_moisture_m3_m3 ?? 0.25) >= 0.25 ? 'var(--accent-emerald-text)' : 'var(--accent-amber-text)'
        },
        {
          label: 'NASA Solar Radiation',
          val: `${geoTelemetry.solar_radiation_mj_m2_day ?? '—'} MJ/m²`,
          accent: 'var(--text-strong)'
        },
        {
          label: 'FAO ET₀ Evap',
          val: `${geoTelemetry.evapotranspiration_et0_mm_day ?? '—'} mm/d`,
          accent: 'var(--accent-crimson-text)'
        },
        {
          label: 'Soil Temp (0-6cm)',
          val: `${geoTelemetry.soil_temperature_c ?? '—'} °C`,
          accent: 'var(--text-strong)'
        },
        {
          label: 'Wind (2m) / Dew Pt',
          val: `${geoTelemetry.wind_speed_m_s ?? '—'} m/s • ${geoTelemetry.dew_point_c ?? '—'}°C`,
          accent: 'var(--chrome)'
        },
        {
          label: 'VPD / NDVI Proxy',
          val: `${geoTelemetry.vapor_pressure_deficit_kpa ?? '—'} kPa • ${geoTelemetry.estimated_vegetation_vigor_index ?? '—'}`,
          accent: 'var(--accent-emerald-text)'
        }
      ]
    : [];

  return (
    <div
      className="glass-panel"
      style={{
        padding: '16px 18px',
        marginBottom: 18,
        background: 'var(--nasa-bg)',
        borderColor: 'var(--border)'
      }}
    >
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12, marginBottom: geoTelemetry ? 14 : 0 }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap', flex: '1 1 420px', position: 'relative' }}>
          <form onSubmit={handleManualSubmit} style={{ display: 'flex', gap: 8, flex: 1, minWidth: 260, position: 'relative' }}>
            <div style={{ position: 'relative', flex: 1 }}>
              <span style={{ position: 'absolute', left: 12, top: '50%', transform: 'translateY(-50%)', color: 'var(--muted)', pointerEvents: 'none' }}>
                <IconSearch size={15} />
              </span>
              <input
                className="input-dark"
                style={{ paddingLeft: 36, paddingRight: 12, height: 40, fontSize: '0.84rem' }}
                placeholder="Search ANY city, village, district worldwide or paste lat, lon (e.g. Bahawalpur, Iowa, 31.52, 74.35)..."
                value={query}
                onFocus={() => results.length > 0 && setDropdownOpen(true)}
                onBlur={() => setTimeout(() => setDropdownOpen(false), 180)}
                onChange={(e) => {
                  const val = e.target.value;
                  setQuery(val);
                  if (val.trim().length < 2) {
                    setResults([]);
                    setDropdownOpen(false);
                  }
                }}
              />

              {dropdownOpen && results.length > 0 && (
                <div
                  style={{
                    position: 'absolute',
                    top: 44,
                    left: 0,
                    right: 0,
                    zIndex: 80,
                    background: 'var(--surface-container)',
                    border: '1px solid var(--border-strong)',
                    borderRadius: 12,
                    boxShadow: '0 20px 50px rgba(0,0,0,0.35)',
                    overflow: 'hidden'
                  }}
                >
                  {results.map((place, idx) => (
                    <button
                      key={`${place.name}-${place.latitude}-${idx}`}
                      type="button"
                      onMouseDown={() => handleSelectPlace(place)}
                      style={{
                        width: '100%',
                        padding: '10px 14px',
                        textAlign: 'left',
                        display: 'flex',
                        justifyContent: 'space-between',
                        alignItems: 'center',
                        borderBottom: '1px solid var(--border)',
                        fontSize: '0.82rem',
                        color: 'var(--text-strong)'
                      }}
                    >
                      <span>
                        <strong>{place.name}</strong>
                        <span style={{ color: 'var(--muted)' }}>
                          {place.admin1 ? `, ${place.admin1}` : ''}{place.country ? `, ${place.country}` : ''}
                        </span>
                      </span>
                      <span className="font-mono" style={{ fontSize: '0.7rem', color: '#ff6b6a' }}>
                        {place.latitude.toFixed(2)}°, {place.longitude.toFixed(2)}°
                      </span>
                    </button>
                  ))}
                </div>
              )}
            </div>

            <button type="submit" disabled={searching || geoLoading} className="btn btn-chrome" style={{ height: 40, borderRadius: 10, padding: '0 16px', fontSize: '0.78rem' }}>
              {searching ? 'Searching...' : 'Sync Location'}
            </button>
          </form>

          <button
            type="button"
            onClick={onUseGps}
            disabled={geoLoading}
            className="btn btn-crimson"
            style={{ height: 40, borderRadius: 10, padding: '0 18px', fontSize: '0.78rem' }}
          >
            {geoLoading ? 'Syncing NASA Satellite...' : 'Use Live GPS'}
          </button>
        </div>

        <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
          {geoTelemetry ? (
            <span className={`pill ${String(geoTelemetry.mode || '').startsWith('live_') ? 'pill-emerald' : 'pill-amber'}`} style={{ fontSize: '0.66rem' }}>
              {String(geoTelemetry.mode || '').startsWith('live_') ? '● LIVE NASA + OPEN-METEO + SOILGRIDS' : '● OFFLINE CLIMATOLOGY'}
            </span>
          ) : (
            <span className="pill pill-chrome" style={{ fontSize: '0.66rem' }}>
              GLOBAL SATELLITE READY • 100% FREE
            </span>
          )}
        </div>
      </div>

      {geoTelemetry && (
        <div>
          <div className="nasa-metrics-grid">
            {metrics.map((m) => (
              <div
                key={m.label}
                style={{
                  background: 'var(--card-inner)',
                  border: '1px solid var(--border)',
                  borderRadius: 10,
                  padding: '10px 12px'
                }}
              >
                <div className="font-mono" style={{ fontSize: '0.64rem', color: 'var(--muted)', textTransform: 'uppercase', letterSpacing: '0.06em' }}>
                  {m.label}
                </div>
                <div className="font-mono" style={{ fontSize: '0.88rem', fontWeight: 700, color: m.accent, marginTop: 4 }}>
                  {m.val}
                </div>
              </div>
            ))}
          </div>
          <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8, marginTop: 10, fontSize: '0.74rem', color: 'var(--chrome)' }}>
            <span>
              Locked Location: <strong style={{ color: 'var(--text-strong)' }}>{geoTelemetry.resolved_location}</strong>{' '}
              <span className="font-mono" dir="ltr" style={{ color: 'var(--muted)', display: 'inline-block' }}>
                ({geoTelemetry.latitude}°, {geoTelemetry.longitude}°{geoTelemetry.elevation_m != null ? ` • ${geoTelemetry.elevation_m}m elev` : ''})
              </span>
            </span>
            <span style={{ color: 'var(--accent-emerald-text)' }}>
              {geoTelemetry.moisture_status} • Auto-integrated into ML, Advisory &amp; QuestPDF Report
            </span>
          </div>

          {/* V4 Phase 4 & 5: Separated 10-Yr NASA Seasonal Climatology (GDD) + ISRIC SoilGrids 2.0 Modelled Baseline */}
          {(geoTelemetry.seasonal_climatology || geoTelemetry.geospatial_soil_estimate?.status === 'available') && (
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 10, marginTop: 10 }}>
              {geoTelemetry.seasonal_climatology && (
                <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: '9px 12px' }}>
                  <div className="font-mono" style={{ fontSize: '0.6rem', color: 'var(--info)', letterSpacing: '0.06em', marginBottom: 4 }}>
                    NASA POWER 10-YR SEASONAL CLIMATOLOGY &amp; GDD
                  </div>
                  <div className="font-mono" style={{ fontSize: '0.72rem', color: 'var(--text-strong)', lineHeight: 1.55 }}>
                    Rabi GDD₅: <strong>{geoTelemetry.seasonal_climatology.rabi_nov_apr?.gdd_base5_c_days}</strong> • Rain {geoTelemetry.seasonal_climatology.rabi_nov_apr?.cumulative_rainfall_mm} mm
                    <br />
                    Kharif GDD₁₀: <strong>{geoTelemetry.seasonal_climatology.kharif_may_oct?.gdd_base10_c_days}</strong> • Rain {geoTelemetry.seasonal_climatology.kharif_may_oct?.cumulative_rainfall_mm} mm • Peak {geoTelemetry.seasonal_climatology.peak_monthly_tmax_c}°C
                  </div>
                </div>
              )}
              {geoTelemetry.geospatial_soil_estimate?.status === 'available' && (
                <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: '9px 12px' }}>
                  <div className="font-mono" style={{ fontSize: '0.6rem', color: 'var(--accent-amber-text)', letterSpacing: '0.06em', marginBottom: 4 }}>
                    ISRIC SOILGRIDS 2.0 (MODELLED 0–15cm — NEVER OVERWRITES LAB)
                  </div>
                  <div className="font-mono" style={{ fontSize: '0.72rem', color: 'var(--text-strong)', lineHeight: 1.55 }}>
                    Est. pH <strong>{geoTelemetry.geospatial_soil_estimate.estimated_ph_h2o ?? '—'}</strong> • SOC <strong>{geoTelemetry.geospatial_soil_estimate.estimated_organic_carbon_pct ?? '—'}%</strong> • CEC <strong>{geoTelemetry.geospatial_soil_estimate.estimated_cec_cmol_kg ?? '—'}</strong> cmol+/kg
                    <br />
                    Clay {geoTelemetry.geospatial_soil_estimate.estimated_clay_pct ?? '—'}% • Sand {geoTelemetry.geospatial_soil_estimate.estimated_sand_pct ?? '—'}% • BD {geoTelemetry.geospatial_soil_estimate.estimated_bulk_density_g_cm3 ?? '—'} g/cm³
                  </div>
                </div>
              )}
            </div>
          )}
        </div>
      )}
    </div>
  );
}

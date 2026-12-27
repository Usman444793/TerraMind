import { useEffect, useRef, useState } from 'react';
import L from 'leaflet';
import { useTheme } from '../context/ThemeContext';
import { IconMap } from './Icons';

const TILE_PROVIDERS = {
  street: {
    url: 'https://tile.openstreetmap.org/{z}/{x}/{y}.png',
    options: { maxZoom: 19, attribution: '&copy; OpenStreetMap contributors' }
  },
  satellite: {
    url: 'https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}',
    options: { maxZoom: 18, attribution: 'Tiles &copy; Esri — World Imagery' }
  },
  topoFallback: {
    url: 'https://{s}.tile.opentopomap.org/{z}/{x}/{y}.png',
    options: { subdomains: 'abc', maxZoom: 17, attribution: '&copy; OpenStreetMap contributors, &copy; OpenTopoMap' }
  }
};

/**
 * Interactive 100% Free Geospatial Farm Plot Map (OpenStreetMap + Esri World Imagery Satellite).
 * Zero API keys required; theme-aware (Light/Dark CSS tile tone) with automatic OpenTopoMap fallback.
 */
export function FarmPlotMap({ geoTelemetry, activeSample, samples = [], onInspectSample }) {
  const { theme } = useTheme();
  const [mapStyle, setMapStyle] = useState('street');
  const mapRef = useRef(null);
  const instanceRef = useRef(null);
  const tileLayerRef = useRef(null);
  const layerRef = useRef(null);

  const hasLiveGeo =
    Number.isFinite(Number(geoTelemetry?.latitude)) &&
    Number.isFinite(Number(geoTelemetry?.longitude));
  const sampleLat = Number(activeSample?.environmentalTelemetry?.latitude);
  const sampleLon = Number(activeSample?.environmentalTelemetry?.longitude);
  const hasSampleGeo = Number.isFinite(sampleLat) && Number.isFinite(sampleLon);

  // Always prioritize newly synced Live NASA / GPS coordinates when present so map stays synchronized
  const activeLat = hasLiveGeo ? Number(geoTelemetry.latitude) : hasSampleGeo ? sampleLat : 30.1575;
  const activeLon = hasLiveGeo ? Number(geoTelemetry.longitude) : hasSampleGeo ? sampleLon : 71.5249;
  const boundsRef = useRef([]);

  // 1. Create Leaflet map instance once + ResizeObserver to prevent blank-tile sizing glitches
  useEffect(() => {
    if (!mapRef.current || instanceRef.current) return;
    let resizeObserver = null;
    let initTimer = null;

    try {
      const map = L.map(mapRef.current, {
        center: [activeLat, activeLon],
        zoom: 9,
        scrollWheelZoom: false,
        zoomAnimation: false,
        fadeAnimation: false,
        markerZoomAnimation: false
      });

      layerRef.current = L.layerGroup().addTo(map);
      instanceRef.current = map;

      initTimer = setTimeout(() => {
        try {
          map.invalidateSize(false);
        } catch {
          // ignore unmounted
        }
      }, 120);

      if (typeof ResizeObserver !== 'undefined') {
        resizeObserver = new ResizeObserver(() => {
          try {
            map.invalidateSize(false);
          } catch {
            // ignore
          }
        });
        resizeObserver.observe(mapRef.current);
      }
    } catch {
      // Headless DOM test fallback
    }

    return () => {
      if (initTimer) clearTimeout(initTimer);
      if (resizeObserver) resizeObserver.disconnect();
      if (instanceRef.current) {
        instanceRef.current.remove();
        instanceRef.current = null;
        tileLayerRef.current = null;
        layerRef.current = null;
      }
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // 2. Swap tile layer cleanly on Street/Satellite toggle, with automatic OpenTopoMap fallback
  useEffect(() => {
    const map = instanceRef.current;
    if (!map) return;

    if (tileLayerRef.current) {
      map.removeLayer(tileLayerRef.current);
      tileLayerRef.current = null;
    }

    const providerKey = mapStyle === 'satellite' ? 'satellite' : 'street';
    const provider = TILE_PROVIDERS[providerKey];

    let fellBack = false;
    const tileLayer = L.tileLayer(provider.url, provider.options);
    tileLayer.on('tileerror', () => {
      if (fellBack || !instanceRef.current) return;
      fellBack = true;
      try {
        map.removeLayer(tileLayer);
        const fb = L.tileLayer(TILE_PROVIDERS.topoFallback.url, TILE_PROVIDERS.topoFallback.options).addTo(map);
        tileLayerRef.current = fb;
      } catch {
        // ignore
      }
    });
    tileLayer.addTo(map);
    tileLayerRef.current = tileLayer;
  }, [mapStyle]);

  // 3. Render GPS plot pins & smoothly recenter without destroying map tiles
  useEffect(() => {
    const map = instanceRef.current;
    const layer = layerRef.current;
    if (!map || !layer) return;

    layer.clearLayers();
    const bounds = [];

    const makeCircle = (lat, lon, score, label, subtitle, sampleId = null, strokeColor = '#FFFFFF') => {
      const color = score >= 75 ? '#22C55E' : score >= 50 ? '#F59E0B' : '#DC2626';
      const marker = L.circleMarker([lat, lon], {
        radius: 10,
        fillColor: color,
        color: strokeColor,
        weight: 2.5,
        opacity: 1,
        fillOpacity: 0.92
      }).addTo(layer);

      marker.bindPopup(
        `<div style="font-family:Poppins,sans-serif;min-width:170px;">
          <div style="font-weight:700;font-size:13px;margin-bottom:4px;">${label}</div>
          <div style="font-size:11px;color:#334155;line-height:1.5;">${subtitle}</div>
        </div>`
      );
      if (sampleId && typeof onInspectSample === 'function') {
        marker.on('dblclick', () => onInspectSample(sampleId));
      }
      bounds.push([lat, lon]);
    };

    // Plot primary focus marker: live synced NASA/GPS location if active, otherwise active sample
    if (hasLiveGeo) {
      makeCircle(
        activeLat,
        activeLon,
        Number(activeSample?.soilHealthScore ?? 85),
        geoTelemetry?.resolved_location ? `Live NASA Sync: ${geoTelemetry.resolved_location}` : 'Live GPS / NASA Location',
        `GPS: ${activeLat.toFixed(4)}°, ${activeLon.toFixed(4)}°<br/>Soil Moisture: <strong>${geoTelemetry?.soil_moisture_m3_m3 ?? '—'} m³/m³</strong> • Temp: <strong>${geoTelemetry?.temperature ?? '—'}°C</strong>`,
        null,
        '#38BDF8'
      );
    }

    if (hasSampleGeo && (!hasLiveGeo || Math.abs(sampleLat - activeLat) > 0.005 || Math.abs(sampleLon - activeLon) > 0.005)) {
      makeCircle(
        sampleLat,
        sampleLon,
        Number(activeSample?.soilHealthScore ?? 80),
        activeSample?.sampleCode ? `Active: ${activeSample.sampleCode}` : 'Active Soil Sample',
        `Health: <strong>${Math.round(activeSample.soilHealthScore)}/100</strong> • Crop: <strong>${String(activeSample.topRecommendedCrop || '').replace(/_/g, ' ')}</strong><br/>pH ${activeSample.ph} • EC ${activeSample.ec} dS/m`
      );
    } else if (!hasLiveGeo && !hasSampleGeo) {
      makeCircle(
        activeLat,
        activeLon,
        Number(activeSample?.soilHealthScore ?? 80),
        activeSample?.sampleCode ? `Active: ${activeSample.sampleCode}` : 'Default Agricultural Focus',
        `GPS: ${activeLat.toFixed(4)}°, ${activeLon.toFixed(4)}°`
      );
    }

    samples.forEach((s) => {
      const lat = Number(s?.environmentalTelemetry?.latitude);
      const lon = Number(s?.environmentalTelemetry?.longitude);
      if (Number.isFinite(lat) && Number.isFinite(lon) && s.id !== activeSample?.id) {
        makeCircle(
          lat,
          lon,
          Number(s.soilHealthScore ?? 65),
          `${s.sampleCode} (${s.region || 'Field Plot'})`,
          `Health: <strong>${Math.round(s.soilHealthScore)}/100</strong> • Top Crop: <strong>${String(s.topRecommendedCrop || '').replace(/_/g, ' ')}</strong><br/>pH ${s.ph} • EC ${s.ec} dS/m`,
          s.id
        );
      }
    });

    boundsRef.current = bounds;
    // Always center directly on the active / newly synced NASA location so live GPS sync never gets hijacked by older plots
    map.setView([activeLat, activeLon], hasLiveGeo ? 11 : 10, { animate: false });
    try {
      map.invalidateSize(false);
    } catch {
      // ignore
    }
  }, [activeLat, activeLon, hasLiveGeo, hasSampleGeo, sampleLat, sampleLon, activeSample, geoTelemetry, samples, onInspectSample]);

  return (
    <div className="glass-panel" style={{ padding: 20 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 14 }}>
        <div>
          <span className="micro-eyebrow" style={{ marginBottom: 4 }}>GEOSPATIAL FARM INTELLIGENCE • 100% FREE MAP &amp; SATELLITE</span>
          <h3 style={{ fontSize: '1.05rem', fontWeight: 800, color: 'var(--text-strong)', display: 'flex', alignItems: 'center', gap: 8 }}>
            <IconMap size={17} /> Interactive GPS Field &amp; Soil Health Map
          </h3>
        </div>
        <div style={{ display: 'flex', alignItems: 'center', gap: 12, flexWrap: 'wrap' }}>
          <div style={{ display: 'inline-flex', borderRadius: 999, border: '1px solid var(--border)', overflow: 'hidden', background: 'var(--card-inner)' }}>
            <button
              type="button"
              onClick={() => setMapStyle('street')}
              className="font-mono"
              style={{
                padding: '4px 10px',
                fontSize: '0.66rem',
                fontWeight: 700,
                border: 'none',
                cursor: 'pointer',
                background: mapStyle === 'street' ? 'var(--primary)' : 'transparent',
                color: mapStyle === 'street' ? '#FFFFFF' : 'var(--chrome)'
              }}
            >
              Street Map
            </button>
            <button
              type="button"
              onClick={() => setMapStyle('satellite')}
              className="font-mono"
              style={{
                padding: '4px 10px',
                fontSize: '0.66rem',
                fontWeight: 700,
                border: 'none',
                cursor: 'pointer',
                background: mapStyle === 'satellite' ? 'var(--primary)' : 'transparent',
                color: mapStyle === 'satellite' ? '#FFFFFF' : 'var(--chrome)'
              }}
            >
              Satellite
            </button>
          </div>
          {samples.length > 0 && (
            <button
              type="button"
              onClick={() => {
                const map = instanceRef.current;
                if (map && boundsRef.current.length > 1) {
                  map.fitBounds(boundsRef.current, { padding: [36, 36], maxZoom: 11, animate: false });
                } else if (map) {
                  map.setView([activeLat, activeLon], 11, { animate: false });
                }
              }}
              className="font-mono"
              style={{
                padding: '4px 10px',
                fontSize: '0.66rem',
                fontWeight: 700,
                borderRadius: 999,
                border: '1px solid var(--border)',
                cursor: 'pointer',
                background: 'var(--card-inner)',
                color: 'var(--chrome)'
              }}
            >
              Fit All Plots
            </button>
          )}
          <div className="font-mono" style={{ display: 'flex', gap: 10, fontSize: '0.68rem', color: 'var(--chrome)' }}>
            <span><span style={{ color: '#22C55E' }}>●</span> Optimal (75+)</span>
            <span><span style={{ color: '#F59E0B' }}>●</span> Moderate (50–74)</span>
            <span><span style={{ color: '#DC2626' }}>●</span> Stress (&lt;50)</span>
          </div>
        </div>
      </div>

      {/* Wrapper carries dark-tile CSS class so React never overwrites Leaflet's own .leaflet-container class on mapRef */}
      <div
        className={mapStyle === 'street' && theme === 'dark' ? 'tm-map-dark-tiles' : ''}
        style={{
          position: 'relative',
          width: '100%',
          height: 310,
          borderRadius: 12,
          overflow: 'hidden',
          border: '1px solid var(--border)',
          isolation: 'isolate',
          zIndex: 1
        }}
      >
        <div
          ref={mapRef}
          aria-label="Interactive farm plot locations map"
          style={{ width: '100%', height: '100%' }}
        />
      </div>

      <div className="font-mono" style={{ marginTop: 10, fontSize: '0.7rem', color: 'var(--muted)', display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
        <span dir="ltr">
          Active Focus: {activeLat.toFixed(4)}°N, {activeLon.toFixed(4)}°E
          {hasLiveGeo && geoTelemetry?.resolved_location ? ` (${geoTelemetry.resolved_location})` : ''}
        </span>
        <span>Click markers for soil telemetry • Private to your individual account</span>
      </div>
    </div>
  );
}

import { useEffect, useRef } from 'react';
import L from 'leaflet';
import { IconMap } from './Icons';

/**
 * Interactive 100% Free OpenStreetMap + Leaflet Geospatial Farm Plot Map.
 * Pins your live NASA GPS plot and your private account's historical soil samples color-coded by Soil Health Score.
 */
export function FarmPlotMap({ geoTelemetry, activeSample, samples = [], onInspectSample }) {
  const mapRef = useRef(null);
  const instanceRef = useRef(null);
  const layerRef = useRef(null);

  const activeLat = Number(activeSample?.environmentalTelemetry?.latitude ?? geoTelemetry?.latitude ?? 30.1575);
  const activeLon = Number(activeSample?.environmentalTelemetry?.longitude ?? geoTelemetry?.longitude ?? 71.5249);

  useEffect(() => {
    if (!mapRef.current || instanceRef.current) return;
    try {
      const map = L.map(mapRef.current, {
        center: [activeLat, activeLon],
        zoom: 7,
        scrollWheelZoom: false,
        zoomAnimation: false,
        fadeAnimation: false,
        markerZoomAnimation: false
      });

      L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        attribution: '&copy; OpenStreetMap contributors',
        maxZoom: 18
      }).addTo(map);

      layerRef.current = L.layerGroup().addTo(map);
      instanceRef.current = map;
    } catch {
      // Headless DOM test fallback
    }

    return () => {
      if (instanceRef.current) {
        instanceRef.current.remove();
        instanceRef.current = null;
        layerRef.current = null;
      }
    };
  }, [activeLat, activeLon]);

  useEffect(() => {
    const map = instanceRef.current;
    const layer = layerRef.current;
    if (!map || !layer) return;

    layer.clearLayers();
    const bounds = [];

    const makeCircle = (lat, lon, score, label, subtitle, sampleId = null) => {
      const color = score >= 75 ? '#22C55E' : score >= 50 ? '#F59E0B' : '#DC2626';
      const marker = L.circleMarker([lat, lon], {
        radius: 10,
        fillColor: color,
        color: '#FFFFFF',
        weight: 2,
        opacity: 1,
        fillOpacity: 0.9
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

    // Pin active sample or locked NASA location
    makeCircle(
      activeLat,
      activeLon,
      Number(activeSample?.soilHealthScore ?? 80),
      activeSample?.sampleCode ? `Active: ${activeSample.sampleCode}` : (geoTelemetry?.resolved_location || 'Selected Farm Location'),
      activeSample
        ? `Health: <strong>${Math.round(activeSample.soilHealthScore)}/100</strong> • Crop: <strong>${activeSample.topRecommendedCrop}</strong><br/>pH ${activeSample.ph} • EC ${activeSample.ec} dS/m`
        : `GPS: ${activeLat.toFixed(4)}°, ${activeLon.toFixed(4)}°<br/>Soil Moisture: ${geoTelemetry?.soil_moisture_m3_m3 ?? '—'} m³/m³`
    );

    // Pin historical samples with stored GPS telemetry
    samples.forEach((s) => {
      const lat = Number(s?.environmentalTelemetry?.latitude);
      const lon = Number(s?.environmentalTelemetry?.longitude);
      if (Number.isFinite(lat) && Number.isFinite(lon) && s.id !== activeSample?.id) {
        makeCircle(
          lat,
          lon,
          Number(s.soilHealthScore ?? 65),
          `${s.sampleCode} (${s.region || 'Field Plot'})`,
          `Health: <strong>${Math.round(s.soilHealthScore)}/100</strong> • Top Crop: <strong>${s.topRecommendedCrop}</strong><br/>pH ${s.ph} • EC ${s.ec} dS/m`,
          s.id
        );
      }
    });

    if (bounds.length > 1) {
      map.fitBounds(bounds, { padding: [36, 36], maxZoom: 11, animate: false });
    } else if (bounds.length === 1) {
      map.setView(bounds[0], 9, { animate: false });
    }
  }, [activeLat, activeLon, activeSample, geoTelemetry, samples, onInspectSample]);

  return (
    <div className="glass-panel" style={{ padding: 20 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 14 }}>
        <div>
          <span className="micro-eyebrow" style={{ marginBottom: 4 }}>GEOSPATIAL FARM INTELLIGENCE • 100% FREE OPENSTREETMAP</span>
          <h3 style={{ fontSize: '1.05rem', fontWeight: 800, color: 'var(--text-strong)', display: 'flex', alignItems: 'center', gap: 8 }}>
            <IconMap size={17} /> Interactive GPS Field &amp; Soil Health Map
          </h3>
        </div>
        <div className="font-mono" style={{ display: 'flex', gap: 12, fontSize: '0.68rem', color: 'var(--chrome)' }}>
          <span><span style={{ color: '#22C55E' }}>●</span> Optimal (75+)</span>
          <span><span style={{ color: '#F59E0B' }}>●</span> Moderate (50–74)</span>
          <span><span style={{ color: '#DC2626' }}>●</span> Stress (&lt;50)</span>
        </div>
      </div>

      <div
        ref={mapRef}
        aria-label="Interactive OpenStreetMap farm plot locations"
        style={{
          width: '100%',
          height: 310,
          borderRadius: 12,
          overflow: 'hidden',
          border: '1px solid var(--border)',
          zIndex: 1
        }}
      />

      <div className="font-mono" style={{ marginTop: 10, fontSize: '0.7rem', color: 'var(--muted)', display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
        <span>Active Focus: {activeLat.toFixed(4)}°N, {activeLon.toFixed(4)}°E</span>
        <span>Click markers for soil telemetry • Private to your individual account</span>
      </div>
    </div>
  );
}

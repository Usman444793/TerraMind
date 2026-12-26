import { useState } from 'react';
import { getFertilityPillClass } from '../utils/fertilityStyle';

const DIAGNOSTIC_STATE_STYLES = {
  NORMAL: { label: 'NORMAL', bg: 'rgba(16,185,129,0.14)', border: 'rgba(16,185,129,0.45)', color: 'var(--accent-emerald-text)' },
  WATCH: { label: 'WATCH', bg: 'rgba(59,130,246,0.14)', border: 'rgba(59,130,246,0.45)', color: 'var(--info)' },
  CONSTRAINED: { label: 'CONSTRAINED', bg: 'rgba(245,158,11,0.14)', border: 'rgba(245,158,11,0.45)', color: 'var(--accent-amber-text)' },
  SEVERE: { label: 'SEVERE', bg: 'rgba(212,21,20,0.14)', border: 'rgba(212,21,20,0.50)', color: 'var(--accent-crimson-text)' },
  EXPERT_REVIEW: { label: 'EXPERT REVIEW', bg: 'rgba(212,21,20,0.18)', border: 'rgba(212,21,20,0.60)', color: 'var(--accent-crimson-text)' },
  OUT_OF_DOMAIN: { label: 'OUT OF DOMAIN', bg: 'rgba(147,51,234,0.16)', border: 'rgba(147,51,234,0.55)', color: '#c084fc' }
};

export function SoilHealthGauge({ sample }) {
  const [showAllExcluded, setShowAllExcluded] = useState(false);
  const score = Math.max(0, Math.min(100, Number(sample?.soilHealthScore ?? 0)));
  const radius = 62;
  const circumference = 2 * Math.PI * radius;
  const offset = circumference - (score / 100) * circumference;

  const strokeColor =
    score >= 75 ? '#10B981' : score >= 50 ? '#F59E0B' : '#D41514';

  const topCrops = Array.isArray(sample?.topCrops) ? sample.topCrops : [];
  const sc = sample?.soilConstraints || null;
  const diagState = sc?.diagnostic_state || null;
  const diagBadge = diagState ? (DIAGNOSTIC_STATE_STYLES[diagState] || DIAGNOSTIC_STATE_STYLES.WATCH) : null;
  const cropSummary = sc?.crop_evaluation_summary || null;
  const excludedCrops = Array.isArray(cropSummary?.excluded_crops) ? cropSummary.excluded_crops : [];
  const uncertainty = sc?.uncertainty_profile || null;
  const isProvisional =
    sample?.recommendationStatus === 'PROVISIONAL_REQUIRES_EXPERT_VERIFICATION' ||
    Boolean(sample?.agronomistReviewRequired);

  return (
    <div className="glass-panel" style={{ padding: 24 }}>
      {isProvisional && (
        <div
          style={{
            marginBottom: 16,
            padding: '10px 14px',
            borderRadius: 10,
            background: 'rgba(212,21,20,0.14)',
            border: '1px solid rgba(212,21,20,0.55)',
            color: 'var(--accent-crimson-text)',
            fontSize: '0.79rem',
            lineHeight: 1.5
          }}
        >
          <strong>PROVISIONAL — AGRONOMIST VERIFICATION REQUIRED:</strong> This sample falls outside the validated domain or exhibits a critical soil constraint ({sample.fertilityClass}). Crop probabilities are provisional benchmark scores, not guaranteed harvest rates.
        </div>
      )}

      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: 12, marginBottom: 18, flexWrap: 'wrap' }}>
        <div>
          <span className="micro-eyebrow" style={{ marginBottom: 4 }}>
            ML + AGRONOMY RULES ({sample.ruleEngineVersion || 'TM-AGRO-2.0.0'})
          </span>
          <h3 style={{ fontSize: '1.25rem', fontWeight: 800, color: 'var(--text-strong)' }}>
            Sample {sample.sampleCode}
          </h3>
          <div style={{ fontSize: '0.78rem', color: 'var(--muted)', marginTop: 2 }}>
            {sample.region || 'Field Sample'} • {sample.soilTexture} • {sample.season}
            {sample.qcStatus ? ` • QC: ${sample.qcStatus}` : ''}
          </div>
        </div>
        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8, alignItems: 'center' }}>
          {diagBadge && (
            <span
              className="font-mono"
              title="TerraMind V2 6-State Scientific Diagnostic Gate"
              style={{
                padding: '5px 10px',
                borderRadius: 999,
                fontSize: '0.67rem',
                fontWeight: 700,
                letterSpacing: '0.06em',
                background: diagBadge.bg,
                border: `1px solid ${diagBadge.border}`,
                color: diagBadge.color
              }}
            >
              STATE: {diagBadge.label}
            </span>
          )}
          <span className={getFertilityPillClass(sample.fertilityClass)}>
            {sample.fertilityClass} ({((sample.fertilityConfidence || 0) * 100).toFixed(1)}%)
          </span>
        </div>
      </div>

      {/* Multi-Axis Scientific Soil Constraint Strip (Acidity vs Salinity vs Sodicity) */}
      {sc && (
        <div
          style={{
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(150px, 1fr))',
            gap: 8,
            marginBottom: 18,
            padding: 12,
            borderRadius: 10,
            background: 'var(--card-inner)',
            border: '1px solid var(--border)'
          }}
        >
          <div>
            <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>SOIL REACTION (pH)</div>
            <div style={{ fontSize: '0.78rem', fontWeight: 700, color: 'var(--text-strong)', marginTop: 2 }}>
              {sc.soil_reaction?.class || '—'}
            </div>
          </div>
          <div>
            <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>SALINITY (USDA ECe)</div>
            <div style={{ fontSize: '0.78rem', fontWeight: 700, color: 'var(--text-strong)', marginTop: 2 }}>
              {sc.salinity?.class || '—'}
            </div>
          </div>
          <div>
            <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>SODICITY (SAR / ESP)</div>
            <div
              style={{
                fontSize: '0.78rem',
                fontWeight: 700,
                color: sc.sodicity?.measured ? 'var(--accent-emerald-text)' : 'var(--accent-amber-text)',
                marginTop: 2
              }}
            >
              {sc.sodicity?.class || 'Unverified (SAR/ESP Not Measured)'}
            </div>
          </div>
        </div>
      )}

      <div style={{ display: 'grid', gridTemplateColumns: '160px 1fr', gap: 26, alignItems: 'center' }}>
        {/* Radial SVG Gauge */}
        <div style={{ position: 'relative', width: 152, height: 152, margin: '0 auto' }}>
          <svg width="152" height="152" viewBox="0 0 152 152" style={{ transform: 'rotate(-90deg)' }}>
            <circle cx="76" cy="76" r={radius} fill="none" stroke="var(--track-bg)" strokeWidth="10" />
            <circle
              cx="76"
              cy="76"
              r={radius}
              fill="none"
              stroke={strokeColor}
              strokeWidth="10"
              strokeDasharray={circumference}
              strokeDashoffset={offset}
              strokeLinecap="round"
              style={{ transition: 'stroke-dashoffset 0.7s ease' }}
            />
          </svg>
          <div
            style={{
              position: 'absolute',
              inset: 0,
              display: 'flex',
              flexDirection: 'column',
              alignItems: 'center',
              justifyContent: 'center'
            }}
          >
            <span className="font-display" style={{ fontSize: '2.1rem', fontWeight: 800, color: 'var(--text-strong)', lineHeight: 1 }}>
              {score.toFixed(0)}
            </span>
            <span className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--muted)', letterSpacing: '0.1em', marginTop: 4 }}>
              HEALTH INDEX
            </span>
          </div>
        </div>

        {/* Top-3 Recommended Crops */}
        <div>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, flexWrap: 'wrap', marginBottom: cropSummary?.planting_calendar_context ? 4 : 12 }}>
            <div style={{ fontSize: '0.72rem', textTransform: 'uppercase', letterSpacing: '0.1em', color: 'var(--chrome)', fontWeight: 600 }}>
              Top-3 Crop Suitability {isProvisional ? '(Provisional Only)' : '(Absolute Biophysical Score)'}
            </div>
            {cropSummary?.eligibility_status === 'INSUFFICIENT_ELIGIBLE_CROPS' && (
              <span
                className="font-mono"
                title="Fewer than 3 crops cleared Stage 1 biophysical eligibility — soil/climate remediation advised"
                style={{
                  fontSize: '0.58rem',
                  fontWeight: 700,
                  padding: '2px 8px',
                  borderRadius: 999,
                  background: 'var(--amber-soft)',
                  color: 'var(--on-warning-container)',
                  border: '1px solid rgba(245,158,11,0.45)'
                }}
              >
                INSUFFICIENT ELIGIBLE CROPS ({cropSummary?.viable_candidates_count ?? 0}/3)
              </span>
            )}
          </div>
          {cropSummary?.planting_calendar_context && (
            <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)', marginBottom: 10 }}>
              Calendar: {cropSummary.planting_calendar_context}
            </div>
          )}
          <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            {topCrops.map((c, idx) => {
              const absSuit = c.absolute_suitability_pct != null ? Number(c.absolute_suitability_pct) : Number(c.confidence || 0) * 100;
              const pct = Math.min(100, Math.max(2, absSuit));
              const isPrimary = idx === 0;
              const tier = c.suitability_tier || (absSuit >= 70 ? 'Suitable' : absSuit >= 40 ? 'Marginal' : 'Unsuitable — Reclamation Required');
              const tierTone = absSuit >= 70
                ? { bg: 'var(--emerald-soft)', fg: 'var(--on-success-container)', bar: 'linear-gradient(90deg, #047857, #34D399)' }
                : absSuit >= 40
                  ? { bg: 'var(--amber-soft)', fg: 'var(--on-warning-container)', bar: 'linear-gradient(90deg, #B45309, #F59E0B)' }
                  : { bg: 'var(--danger-soft)', fg: 'var(--danger-text)', bar: 'linear-gradient(90deg, #991B1B, #EF4444)' };
              return (
                <div key={c.crop}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 5, fontSize: '0.88rem', flexWrap: 'wrap' }}>
                    <span style={{ fontWeight: isPrimary ? 700 : 500, color: isPrimary ? 'var(--text-strong)' : 'var(--chrome)', textTransform: 'capitalize', display: 'inline-flex', alignItems: 'center', gap: 6, flexWrap: 'wrap' }}>
                      <span>#{c.rank || idx + 1} {String(c.crop || '').replace(/_/g, ' ')} {c.is_provisional ? '• Provisional' : ''}</span>
                      <span
                        className="font-mono"
                        style={{
                          fontSize: '0.58rem',
                          padding: '2px 7px',
                          borderRadius: 999,
                          background: tierTone.bg,
                          color: tierTone.fg,
                          textTransform: 'none',
                          fontWeight: 700
                        }}
                      >
                        {tier}
                      </span>
                      {c.tie_band && (
                        <span
                          className="font-mono"
                          style={{
                            fontSize: '0.58rem',
                            padding: '2px 7px',
                            borderRadius: 999,
                            background: c.tie_band.includes('Tie') ? 'var(--amber-soft)' : 'var(--primary-container)',
                            color: c.tie_band.includes('Tie') ? 'var(--on-warning-container)' : 'var(--on-primary-container)',
                            textTransform: 'none'
                          }}
                        >
                          {c.tie_band}
                        </span>
                      )}
                    </span>
                    <span className="font-mono" style={{ color: absSuit >= 70 ? 'var(--accent-emerald-text)' : absSuit >= 40 ? 'var(--accent-amber-text)' : 'var(--danger-text)', fontWeight: 600 }}>
                      {pct.toFixed(1)}% suit.
                    </span>
                  </div>
                  <div style={{ height: 8, background: 'var(--track-bg)', borderRadius: 99, overflow: 'hidden', border: '1px solid var(--border)' }}>
                    <div
                      style={{
                        width: `${pct}%`,
                        height: '100%',
                        borderRadius: 99,
                        background: tierTone.bar,
                        transition: 'width 0.6s ease'
                      }}
                    />
                  </div>
                  {c.suitability_factors && (
                    <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)', marginTop: 4 }}>
                      Salinity {(Number(c.suitability_factors.maas_hoffman_salinity_yield || 0) * 100).toFixed(0)}% • pH {(Number(c.suitability_factors.ph_niche_match || 0) * 100).toFixed(0)}% • Temp {(Number(c.suitability_factors.temperature_niche_match || 0) * 100).toFixed(0)}% • Rain/Moist {(Number(c.suitability_factors.rainfall_niche_match || 0) * 100).toFixed(0)}% • Sodicity {(Number(c.suitability_factors.sodicity_tolerance ?? c.suitability_factors.sodicity_esp_fit ?? 1) * 100).toFixed(0)}% • NPK {(Number(c.suitability_factors.nutrient_supply_fit || 0) * 100).toFixed(0)}%
                    </div>
                  )}
                  {c.primary_limiting_factor && (
                    <div className="font-mono" style={{ fontSize: '0.61rem', color: 'var(--accent-amber-text)', marginTop: 2 }}>
                      Limiting: {c.primary_limiting_factor}
                    </div>
                  )}
                </div>
              );
            })}
          </div>
        </div>
      </div>

      {/* Workstream C: Explicit Excluded Crops & Biophysical Reasons */}
      {excludedCrops.length > 0 && (
        <div
          style={{
            marginTop: 16,
            padding: '10px 12px',
            borderRadius: 10,
            background: 'var(--card-inner)',
            border: '1px solid var(--border)'
          }}
        >
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8, marginBottom: 6 }}>
            <span className="font-mono" style={{ fontSize: '0.63rem', color: 'var(--accent-amber-text)', fontWeight: 700 }}>
              EXCLUDED CROPS &amp; WHY ({excludedCrops.length}) • {cropSummary?.crop_kb_version || 'TM-CROP-KB-2.2.0'}
            </span>
            {excludedCrops.length > 3 && (
              <button
                type="button"
                onClick={() => setShowAllExcluded((v) => !v)}
                className="font-mono"
                style={{
                  background: 'transparent',
                  border: 'none',
                  color: 'var(--info)',
                  fontSize: '0.63rem',
                  cursor: 'pointer',
                  padding: 0
                }}
              >
                {showAllExcluded ? 'Show fewer' : `Show all ${excludedCrops.length}`}
              </button>
            )}
          </div>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 4 }}>
            {(showAllExcluded ? excludedCrops : excludedCrops.slice(0, 3)).map((ex, idx) => (
              <div key={`${ex.crop}-${idx}`} style={{ fontSize: '0.72rem', color: 'var(--muted)', lineHeight: 1.4 }}>
                <strong style={{ color: 'var(--text-strong)', textTransform: 'capitalize' }}>{String(ex.crop || '').replace(/_/g, ' ')}</strong>{' '}
                <span className="font-mono" style={{ fontSize: '0.64rem', color: 'var(--accent-crimson-text)' }}>[{ex.limiting_axis}]</span>: {ex.reason}
              </div>
            ))}
          </div>
        </div>
      )}

      {sc?.sqi_breakdown?.components && (
        <div style={{ marginTop: 16, paddingTop: 12, borderTop: '1px solid var(--border)' }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 6, marginBottom: 8 }}>
            <span className="font-mono" style={{ fontSize: '0.64rem', color: 'var(--muted)' }}>
              DYNAMIC USDA-NRCS SOIL QUALITY INDEX (SQI) BREAKDOWN
            </span>
            <span
              className="font-mono"
              style={{
                fontSize: '0.66rem',
                color: Number(sc.sqi_breakdown.limiting_factor_score) >= 85
                  ? 'var(--accent-emerald-text)'
                  : Number(sc.sqi_breakdown.limiting_factor_score) >= 65
                    ? 'var(--accent-amber-text)'
                    : 'var(--accent-crimson-text)',
                fontWeight: 700
              }}
            >
              {Number(sc.sqi_breakdown.limiting_factor_score) >= 85
                ? `No Material Limitation (Lowest Axis: ${sc.sqi_breakdown.limiting_factor} ${sc.sqi_breakdown.limiting_factor_score}/100)`
                : `Limiting Factor: ${sc.sqi_breakdown.limiting_factor} (${sc.sqi_breakdown.limiting_factor_score}/100)`}
            </span>
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(96px, 1fr))', gap: 6 }}>
            {[
              ['pH Score', sc.sqi_breakdown.components.ph_score],
              ['Salinity (EC)', sc.sqi_breakdown.components.salinity_score],
              ['Sodicity', sc.sqi_breakdown.components.sodicity_score],
              ['Organic C', sc.sqi_breakdown.components.organic_carbon_score],
              ['NPK Fit', sc.sqi_breakdown.components.nutrient_score],
              ...(sc.sqi_breakdown.components.micronutrient_score != null
                ? [['Micronutrients', sc.sqi_breakdown.components.micronutrient_score]]
                : [])
            ].map(([label, val]) => (
              <div key={label} style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 8, padding: '6px 8px' }}>
                <div className="font-mono" style={{ fontSize: '0.6rem', color: 'var(--muted)' }}>{label}</div>
                <div className="font-mono" style={{ fontSize: '0.78rem', fontWeight: 700, color: Number(val) >= 70 ? 'var(--accent-emerald-text)' : Number(val) >= 45 ? 'var(--accent-amber-text)' : 'var(--accent-crimson-text)' }}>
                  {val}/100
                </div>
              </div>
            ))}
          </div>
          <div className="font-mono" style={{ fontSize: '0.59rem', color: 'var(--muted)', marginTop: 6 }}>
            Formula: SQI = 0.55 × GeoMean(pH^0.24, EC^0.26, Sod^0.16, OC^0.14, NPK^0.20) + 0.45 × LiebigMin(All Measured Axes incl. Zn/Fe/B)
          </div>
          {sc.sqi_breakdown.severity_cap_applied && (
            <div className="font-mono" style={{ fontSize: '0.6rem', color: 'var(--accent-crimson-text)', marginTop: 4 }}>
              Consistency Cap Active: Raw SQI {sc.sqi_breakdown.raw_sqi}/100 → {sc.sqi_breakdown.overall_sqi}/100 ({sc.sqi_breakdown.severity_cap_reason})
            </div>
          )}
        </div>
      )}

      {/* Phase 2: FAO-29 Irrigation Water Quality, Leaching Requirement & 3-Season Salt Accumulation */}
      {sc?.irrigation_water_quality && (
        sc.irrigation_water_quality.water_ec_ds_m != null ||
        sc.irrigation_water_quality.water_sar != null ||
        sc.irrigation_water_quality.water_rsc_meq_l != null
      ) && (() => {
        const wq = sc.irrigation_water_quality;
        const risk = wq.three_season_accumulation_risk || 'Low';
        const riskColor = risk === 'Critical' ? 'var(--accent-crimson-text)' : risk === 'High' ? 'var(--accent-amber-text)' : risk === 'Moderate' ? 'var(--info)' : 'var(--accent-emerald-text)';
        return (
          <div style={{ marginTop: 14, paddingTop: 12, borderTop: '1px solid var(--border)' }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 6, marginBottom: 8 }}>
              <span className="font-mono" style={{ fontSize: '0.63rem', color: 'var(--muted)' }}>
                FAO-29 IRRIGATION INTELLIGENCE &amp; 3-SEASON SALINITY DRIFT ({String(wq.irrigation_source || 'measured').toUpperCase()})
              </span>
              <span className="font-mono" style={{ fontSize: '0.64rem', fontWeight: 700, color: riskColor }}>
                3-Season Salt Risk: {risk} • {wq.status}
              </span>
            </div>
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(118px, 1fr))', gap: 6 }}>
              {wq.leaching_requirement_moderate_crop_pct != null && (
                <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 8, padding: '6px 8px' }}>
                  <div className="font-mono" style={{ fontSize: '0.57rem', color: 'var(--muted)' }}>LEACHING REQ (MOD / TOL)</div>
                  <div className="font-mono" style={{ fontSize: '0.76rem', fontWeight: 700, color: 'var(--text-strong)' }}>
                    {wq.leaching_requirement_moderate_crop_pct}% / {wq.leaching_requirement_tolerant_crop_pct}%
                  </div>
                </div>
              )}
              {wq.extra_leaching_water_pct != null && (
                <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 8, padding: '6px 8px' }}>
                  <div className="font-mono" style={{ fontSize: '0.57rem', color: 'var(--muted)' }}>EXTRA LEACHING WATER</div>
                  <div className="font-mono" style={{ fontSize: '0.76rem', fontWeight: 700, color: wq.extra_leaching_water_pct >= 25 ? 'var(--accent-amber-text)' : 'var(--accent-emerald-text)' }}>
                    +{wq.extra_leaching_water_pct}% depth
                  </div>
                </div>
              )}
              {wq.projected_ece_season_1_ds_m != null && (
                <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 8, padding: '6px 8px' }}>
                  <div className="font-mono" style={{ fontSize: '0.57rem', color: 'var(--muted)' }}>ROOT-ZONE ECe (S1 → S3)</div>
                  <div className="font-mono" style={{ fontSize: '0.76rem', fontWeight: 700, color: riskColor }}>
                    {wq.projected_ece_season_1_ds_m} → {wq.projected_ece_season_3_ds_m} dS/m
                  </div>
                </div>
              )}
              {wq.water_gypsum_kg_per_1000m3 != null && (
                <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 8, padding: '6px 8px' }}>
                  <div className="font-mono" style={{ fontSize: '0.57rem', color: 'var(--muted)' }}>WATER GYPSUM (RSC)</div>
                  <div className="font-mono" style={{ fontSize: '0.76rem', fontWeight: 700, color: 'var(--accent-amber-text)' }}>
                    {wq.water_gypsum_kg_per_1000m3} kg/1000m³
                  </div>
                </div>
              )}
            </div>
            {wq.formula_reference && (
              <div className="font-mono" style={{ fontSize: '0.57rem', color: 'var(--muted)', marginTop: 5 }}>
                {wq.formula_reference} (Texture LF={wq.assumed_leaching_fraction}, X={wq.concentration_factor_x})
              </div>
            )}
          </div>
        );
      })()}

      {/* Workstream G: Decomposed Uncertainty & Regional Calibration Disclosure */}
      {uncertainty && (
        <div style={{ marginTop: 14, paddingTop: 10, borderTop: '1px solid var(--border)' }}>
          <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)', marginBottom: 6 }}>
            DECOMPOSED SCIENTIFIC CONFIDENCE &amp; REGIONAL CALIBRATION
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, minmax(0, 1fr))', gap: 6, marginBottom: 6 }}>
            {[
              ['Diagnosis', uncertainty.diagnosis_confidence_pct],
              ['Crop Fit', uncertainty.crop_suitability_confidence_pct],
              ['Fertilizer', uncertainty.fertilizer_confidence_pct]
            ].map(([lbl, pct]) => (
              <div key={lbl} style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 8, padding: '5px 8px' }}>
                <div className="font-mono" style={{ fontSize: '0.58rem', color: 'var(--muted)' }}>{lbl}</div>
                <div className="font-mono" style={{ fontSize: '0.76rem', fontWeight: 700, color: Number(pct) >= 75 ? 'var(--accent-emerald-text)' : Number(pct) >= 55 ? 'var(--accent-amber-text)' : 'var(--accent-crimson-text)' }}>
                  {pct}%
                </div>
              </div>
            ))}
          </div>
          {uncertainty.geographic_domain_note && (
            <div style={{ fontSize: '0.7rem', color: 'var(--muted)', lineHeight: 1.4 }}>
              {uncertainty.geographic_domain_note}
            </div>
          )}
        </div>
      )}

      {sc?.sodicity?.ml_triage_screening && (
        <div className="font-mono" style={{ marginTop: 10, fontSize: '0.66rem', color: 'var(--info)' }}>
          USDA 50k Zero-Leakage Sodicity Triage: {sc.sodicity.ml_triage_screening.triage_tier} ({(Number(sc.sodicity.ml_triage_screening.triage_probability || 0) * 100).toFixed(1)}% signal — lab SAR/ESP still required)
        </div>
      )}

      {Array.isArray(sc?.missing_parameters) && sc.missing_parameters.length > 0 && (
        <div className="font-mono" style={{ marginTop: 14, paddingTop: 10, borderTop: '1px solid var(--border)', fontSize: '0.67rem', color: 'var(--accent-amber-text)' }}>
          Unmeasured Lab Tests (NEVER assumed zero): {sc.missing_parameters.join(' • ')}
        </div>
      )}
    </div>
  );
}

import { useState } from 'react';
import { IconRefresh, IconSliders } from './Icons';

const USD_TO_PKR = 278.5;

/**
 * Interactive "What-If" Soil Amendment & Yield Simulator.
 * Lets farmers & agronomists test Lime, Gypsum, Urea, DAP, and Compost before buying inputs.
 */
export function WhatIfSimulator({ form, baselineScore = 72, currency = 'PKR', topCrop = 'maize' }) {
  const [limeTHa, setLimeTHa] = useState(0);
  const [gypsumTHa, setGypsumTHa] = useState(0);
  const [ureaKgHa, setUreaKgHa] = useState(80);
  const [dapKgHa, setDapKgHa] = useState(50);
  const [compostTHa, setCompostTHa] = useState(2);

  const basePh = Number(form.ph || 6.8);
  const baseEc = Number(form.ec || 1.2);
  const baseN = Number(form.nitrogen || 60);
  const baseP = Number(form.phosphorus || 35);
  const baseOc = Number(form.organicCarbon || 0.7);

  // Agronomic response approximations (bounded, transparent simulation)
  const simPh = Math.min(9.5, Math.max(3.5, basePh + limeTHa * 0.38 - gypsumTHa * 0.09));
  const simEc = Math.max(0.3, baseEc - gypsumTHa * 0.28 - compostTHa * 0.03 + (ureaKgHa + dapKgHa) * 0.0008);
  const simN = Math.min(300, baseN + ureaKgHa * 0.46 + dapKgHa * 0.18 + compostTHa * 4.5);
  const simP = Math.min(200, baseP + dapKgHa * 0.46 + compostTHa * 1.8);
  const simOc = Math.min(4.0, baseOc + compostTHa * 0.065);

  // Compute simulated Soil Health Score delta
  const phPenalty = (v) => (v >= 6.0 && v <= 7.5 ? 0 : Math.min(35, Math.abs(v - 6.75) * 14));
  const ecPenalty = (v) => (v <= 2.0 ? 0 : Math.min(30, (v - 2.0) * 6.5));
  const nScore = (v) => Math.min(100, (v / 95) * 100);
  const pScore = (v) => Math.min(100, (v / 45) * 100);
  const ocScore = (v) => Math.min(100, (v / 1.0) * 100);

  const deltaScore =
    (phPenalty(basePh) - phPenalty(simPh)) * 0.75 +
    (ecPenalty(baseEc) - ecPenalty(simEc)) * 0.75 +
    (nScore(simN) - nScore(baseN)) * 0.14 +
    (pScore(simP) - pScore(baseP)) * 0.1 +
    (ocScore(simOc) - ocScore(baseOc)) * 0.14;

  const projectedScore = Math.round(Math.max(5, Math.min(99, Number(baselineScore || 70) + deltaScore)));
  const scoreDiff = projectedScore - Math.round(Number(baselineScore || 70));

  // Reference amendment costs (USD/unit converted to PKR if needed)
  const costUsd = limeTHa * 72 + gypsumTHa * 54 + (ureaKgHa / 50) * 16.5 + (dapKgHa / 50) * 41.5 + compostTHa * 28;
  const yieldGainPct = Math.max(-12, Math.min(48, Math.round(scoreDiff * 1.15)));
  const estGrossGainUsd = (yieldGainPct / 100) * 1150;
  const netImpactUsd = estGrossGainUsd - costUsd;

  const mult = currency === 'PKR' ? USD_TO_PKR : 1;
  const fmtMoney = (usd) => `${currency} ${Math.round(usd * mult).toLocaleString()}`;

  const resetSliders = () => {
    setLimeTHa(0);
    setGypsumTHa(0);
    setUreaKgHa(80);
    setDapKgHa(50);
    setCompostTHa(2);
  };

  return (
    <div className="glass-panel" style={{ padding: 22 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 16 }}>
        <div>
          <span className="micro-eyebrow" style={{ marginBottom: 4 }}>INTERACTIVE WHAT-IF SCENARIO LAB</span>
          <h3 style={{ fontSize: '1.06rem', fontWeight: 800, color: 'var(--text-strong)', display: 'flex', alignItems: 'center', gap: 8 }}>
            <IconSliders size={17} /> Soil Amendment &amp; Yield Response Simulator ({topCrop})
          </h3>
        </div>
        <button type="button" onClick={resetSliders} className="btn btn-chrome" style={{ padding: '6px 12px', fontSize: '0.74rem' }}>
          <IconRefresh size={14} /> Reset Sliders
        </button>
      </div>

      <div className="analytics-two-col">
        {/* Left: Interactive Sliders */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
          {[
            { label: 'Agricultural Lime (CaCO₃)', val: limeTHa, set: setLimeTHa, min: 0, max: 8, step: 0.5, unit: 't/ha', hint: 'Raises acidic soil pH' },
            { label: 'Agricultural Gypsum (CaSO₄)', val: gypsumTHa, set: setGypsumTHa, min: 0, max: 10, step: 0.5, unit: 't/ha', hint: 'Reclaims saline/sodic soils' },
            { label: 'Urea (46-0-0 Nitrogen)', val: ureaKgHa, set: setUreaKgHa, min: 0, max: 250, step: 10, unit: 'kg/ha', hint: 'Boosts vegetative N' },
            { label: 'DAP (18-46-0 Phosphate)', val: dapKgHa, set: setDapKgHa, min: 0, max: 150, step: 10, unit: 'kg/ha', hint: 'Root & flowering P + 18% N' },
            { label: 'Organic Compost / FYM', val: compostTHa, set: setCompostTHa, min: 0, max: 15, step: 1, unit: 't/ha', hint: 'Builds organic carbon & moisture' }
          ].map((s) => (
            <div key={s.label}>
              <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '0.8rem', marginBottom: 4 }}>
                <span style={{ fontWeight: 600, color: 'var(--text-strong)' }}>
                  {s.label} <span style={{ fontSize: '0.7rem', color: 'var(--muted)', fontWeight: 400 }}>• {s.hint}</span>
                </span>
                <span className="font-mono" style={{ fontWeight: 700, color: 'var(--crimson-bright)' }}>
                  {s.val} {s.unit}
                </span>
              </div>
              <input
                type="range"
                aria-label={s.label}
                min={s.min}
                max={s.max}
                step={s.step}
                value={s.val}
                onChange={(e) => s.set(Number(e.target.value))}
                style={{ width: '100%', accentColor: 'var(--crimson)' }}
              />
            </div>
          ))}
        </div>

        {/* Right: Projected Before vs. After Impact Cards */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(2, 1fr)', gap: 10 }}>
            <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: 14 }}>
              <div className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--muted)' }}>PROJECTED HEALTH SCORE</div>
              <div className="font-display" style={{ fontSize: '1.6rem', fontWeight: 800, color: scoreDiff >= 0 ? '#22C55E' : '#EF4444', marginTop: 4 }}>
                {projectedScore}/100{' '}
                <span className="font-mono" style={{ fontSize: '0.78rem' }}>
                  ({scoreDiff >= 0 ? `+${scoreDiff}` : scoreDiff})
                </span>
              </div>
            </div>

            <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: 14 }}>
              <div className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--muted)' }}>PROJECTED YIELD DELTA</div>
              <div className="font-display" style={{ fontSize: '1.6rem', fontWeight: 800, color: yieldGainPct >= 0 ? '#22C55E' : '#EF4444', marginTop: 4 }}>
                {yieldGainPct >= 0 ? `+${yieldGainPct}%` : `${yieldGainPct}%`}
              </div>
            </div>

            <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: 14 }}>
              <div className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--muted)' }}>SIMULATED INPUT COST</div>
              <div className="font-mono" style={{ fontSize: '1.05rem', fontWeight: 700, color: '#F59E0B', marginTop: 6 }}>
                {fmtMoney(costUsd)}/ha
              </div>
            </div>

            <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: 14 }}>
              <div className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--muted)' }}>EST. NET PROFIT IMPACT</div>
              <div className="font-mono" style={{ fontSize: '1.05rem', fontWeight: 700, color: netImpactUsd >= 0 ? '#22C55E' : '#EF4444', marginTop: 6 }}>
                {netImpactUsd >= 0 ? `+${fmtMoney(netImpactUsd)}` : fmtMoney(netImpactUsd)}
              </div>
            </div>
          </div>

          {/* Before vs After Chemistry Comparison Bars */}
          <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: 14 }}>
            <div className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)', marginBottom: 10 }}>
              SIMULATED SOIL CHEMISTRY SHIFT (BEFORE → AFTER)
            </div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
              {[
                { name: 'Soil pH', before: basePh.toFixed(2), after: simPh.toFixed(2) },
                { name: 'Salinity EC (dS/m)', before: baseEc.toFixed(2), after: simEc.toFixed(2) },
                { name: 'Available N (kg/ha)', before: baseN.toFixed(0), after: simN.toFixed(0) },
                { name: 'Available P (kg/ha)', before: baseP.toFixed(0), after: simP.toFixed(0) },
                { name: 'Organic Carbon (%)', before: baseOc.toFixed(2), after: simOc.toFixed(2) }
              ].map((row) => (
                <div key={row.name} style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', fontSize: '0.78rem' }}>
                  <span style={{ color: 'var(--chrome)' }}>{row.name}</span>
                  <span className="font-mono" style={{ fontWeight: 600, color: 'var(--text-strong)' }}>
                    {row.before} → <strong style={{ color: '#22C55E' }}>{row.after}</strong>
                  </span>
                </div>
              ))}
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}

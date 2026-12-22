/**
 * Rich, zero-dependency interactive SVG Analytics Charts for TerraMind:
 * 1. NutrientAdequacyChart — Live NPK/pH/EC/OC vs FAO Optimal Range Zones
 * 2. CropProfitComparisonChart — Grouped Gross Revenue / Total Cost / Net Profit + Worst–Best Risk Whiskers
 * 3. FertilizerDosageChart — Visual kg/ha & 50-kg bags breakdown (Urea / DAP / MOP)
 * 4. SoilHistoryTrendChart — Personal Soil Health Score trajectory & Fertility Class breakdown
 */

export function NutrientAdequacyChart({ form }) {
  const rows = [
    { label: 'Nitrogen (N)', raw: form.nitrogen, value: Number(form.nitrogen || 0), unit: 'kg/ha', min: 0, max: 180, optLow: 60, optHigh: 130 },
    { label: 'Phosphorus (P)', raw: form.phosphorus, value: Number(form.phosphorus || 0), unit: 'kg/ha', min: 0, max: 120, optLow: 30, optHigh: 75 },
    { label: 'Potassium (K)', raw: form.potassium, value: Number(form.potassium || 0), unit: 'kg/ha', min: 0, max: 200, optLow: 40, optHigh: 140 },
    { label: 'Soil pH', raw: form.ph, value: Number(form.ph || 7), unit: 'pH', min: 3.0, max: 10.5, optLow: 6.0, optHigh: 7.5 },
    { label: 'Salinity (EC)', raw: form.ec, value: Number(form.ec || 0), unit: 'dS/m', min: 0, max: 8.0, optLow: 0, optHigh: 2.0 },
    { label: 'Organic Carbon', raw: form.organicCarbon, value: Number(form.organicCarbon || 0), unit: '%', min: 0, max: 2.5, optLow: 0.75, optHigh: 2.0 }
  ];

  return (
    <div className="glass-panel" style={{ padding: 20 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 8, marginBottom: 14 }}>
        <div>
          <span className="micro-eyebrow" style={{ marginBottom: 4 }}>FAO THRESHOLD DIAGNOSTICS</span>
          <h3 style={{ fontSize: '1.02rem', fontWeight: 800, color: 'var(--text-strong)' }}>
            Live Nutrient Adequacy vs. Optimal Agronomic Zones
          </h3>
        </div>
        <div className="font-mono" style={{ display: 'flex', gap: 10, fontSize: '0.68rem', color: 'var(--muted)' }}>
          <span style={{ color: '#22C55E' }}>■ Optimal Band</span>
          <span style={{ color: '#F59E0B' }}>● Marginal</span>
          <span style={{ color: '#EF4444' }}>● Stress</span>
        </div>
      </div>

      <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
        {rows.map((r) => {
          const isBlank = r.raw === '' || r.raw === null || r.raw === undefined;
          const span = Math.max(0.001, r.max - r.min);
          const pct = isBlank ? 0 : Math.max(0, Math.min(100, ((r.value - r.min) / span) * 100));
          const optStart = ((r.optLow - r.min) / span) * 100;
          const optWidth = ((r.optHigh - r.optLow) / span) * 100;

          const inOpt = !isBlank && r.value >= r.optLow && r.value <= r.optHigh;
          const severe =
            !isBlank &&
            ((r.label === 'Salinity (EC)' && r.value >= 4.0) ||
              (r.label === 'Soil pH' && (r.value < 5.0 || r.value > 8.5)) ||
              (r.label !== 'Salinity (EC)' && r.label !== 'Soil pH' && r.value < r.optLow * 0.45));
          const tone = isBlank ? '#94A3B8' : inOpt ? '#22C55E' : severe ? '#EF4444' : '#F59E0B';
          const status = isBlank ? 'Awaiting Input' : inOpt ? 'Optimal' : severe ? 'Critical' : r.value < r.optLow ? 'Deficient' : 'Elevated';

          return (
            <div key={r.label}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', fontSize: '0.78rem', marginBottom: 5 }}>
                <span style={{ color: 'var(--text-strong)', fontWeight: 600 }}>{r.label}</span>
                <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                  <span className="font-mono" style={{ color: 'var(--text-strong)', fontWeight: 600 }}>
                    {isBlank ? '—' : `${r.value} ${r.unit}`}
                  </span>
                  <span
                    className="font-mono"
                    style={{
                      fontSize: '0.66rem',
                      padding: '2px 7px',
                      borderRadius: 999,
                      background: `${tone}22`,
                      color: tone,
                      border: `1px solid ${tone}55`
                    }}
                  >
                    {status}
                  </span>
                </div>
              </div>

              <div style={{ position: 'relative', height: 10, borderRadius: 999, background: 'var(--track-bg)', overflow: 'hidden' }}>
                {/* Green optimal target band */}
                <div
                  style={{
                    position: 'absolute',
                    left: `${optStart}%`,
                    width: `${optWidth}%`,
                    top: 0,
                    bottom: 0,
                    background: 'rgba(34, 197, 94, 0.24)',
                    borderLeft: '1px dashed rgba(34, 197, 94, 0.7)',
                    borderRight: '1px dashed rgba(34, 197, 94, 0.7)'
                  }}
                />
                {/* Current value fill */}
                <div
                  style={{
                    position: 'absolute',
                    left: 0,
                    width: `${pct}%`,
                    top: 2,
                    bottom: 2,
                    borderRadius: 999,
                    background: `linear-gradient(90deg, ${tone}88, ${tone})`,
                    transition: 'width 260ms ease'
                  }}
                />
              </div>
              <div className="font-mono" style={{ display: 'flex', justifyContent: 'space-between', fontSize: '0.62rem', color: 'var(--muted)', marginTop: 2 }}>
                <span>{r.min}</span>
                <span>Target: {r.optLow}–{r.optHigh} {r.unit}</span>
                <span>{r.max}</span>
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}

export function CropProfitComparisonChart({ roi }) {
  if (!roi || !Array.isArray(roi.crops) || roi.crops.length === 0) return null;
  const cur = roi.currency || 'PKR';
  const validCrops = roi.crops.filter((c) => !String(c.estimate_status || '').startsWith('INCOMPLETE'));
  if (validCrops.length === 0) return null;

  const maxVal = Math.max(
    1,
    ...validCrops.flatMap((c) => [
      Number(c.expected_gross_revenue || c.gross_revenue || (Number(c.total_production_cost || 0) + Number(c.expected_net_profit || 0))),
      Number(c.total_production_cost || c.total_cost || 0),
      Math.abs(Number(c.expected_net_profit || c.net_profit || 0)),
      Number(c.scenarios?.best_case_net_profit || 0)
    ])
  );

  const fmtShort = (v) => {
    const n = Number(v || 0);
    if (Math.abs(n) >= 1_000_000) return `${(n / 1_000_000).toFixed(1)}M`;
    if (Math.abs(n) >= 1_000) return `${(n / 1_000).toFixed(0)}k`;
    return `${Math.round(n)}`;
  };

  return (
    <div className="glass-panel" style={{ padding: 22 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 16 }}>
        <div>
          <span className="micro-eyebrow" style={{ marginBottom: 4 }}>VISUAL FARM FINANCIAL BENCHMARK</span>
          <h3 style={{ fontSize: '1.05rem', fontWeight: 800, color: 'var(--text-strong)' }}>
            Gross Revenue vs. Total Cost vs. Net Profit ({cur}/ha)
          </h3>
        </div>
        <div className="font-mono" style={{ display: 'flex', gap: 14, fontSize: '0.7rem', color: 'var(--chrome)' }}>
          <span><span style={{ color: '#38BDF8' }}>■</span> Gross Revenue</span>
          <span><span style={{ color: '#F59E0B' }}>■</span> Total Cost</span>
          <span><span style={{ color: '#22C55E' }}>■</span> Net Profit</span>
        </div>
      </div>

      <svg
        viewBox="0 0 680 220"
        style={{ width: '100%', height: 'auto', display: 'block' }}
        role="img"
        aria-label="Grouped bar chart comparing gross revenue, total cost, and net profit across top recommended crops"
      >
        {/* Horizontal gridlines */}
        {[0, 0.25, 0.5, 0.75, 1].map((t) => {
          const y = 180 - t * 148;
          return (
            <g key={t}>
              <line x1="56" y1={y} x2="660" y2={y} stroke="var(--chart-grid)" strokeDasharray={t === 0 ? '' : '3 4'} />
              <text x="48" y={y + 4} textAnchor="end" fill="var(--chart-label)" fontSize="10" fontFamily="var(--font-mono)">
                {fmtShort(maxVal * t)}
              </text>
            </g>
          );
        })}

        {validCrops.map((c, idx) => {
          const cost = Number(c.total_production_cost || c.total_cost || 0);
          const profit = Number(c.expected_net_profit || c.net_profit || 0);
          const rev = Number(c.expected_gross_revenue || c.gross_revenue || cost + profit);
          const groupWidth = 600 / validCrops.length;
          const cx = 56 + idx * groupWidth + groupWidth / 2;
          const barW = Math.min(38, groupWidth / 4.6);

          const bars = [
            { val: Math.max(0, rev), color: '#38BDF8', dx: -barW * 1.25 },
            { val: Math.max(0, cost), color: '#F59E0B', dx: 0 },
            { val: Math.max(0, profit), color: profit < 0 ? '#EF4444' : '#22C55E', dx: barW * 1.25 }
          ];

          return (
            <g key={c.crop}>
              {bars.map((b, bi) => {
                const h = Math.max(4, (b.val / maxVal) * 148);
                const x = cx + b.dx - barW / 2;
                const y = 180 - h;
                return (
                  <g key={bi}>
                    <rect x={x} y={y} width={barW} height={h} rx="4" fill={b.color} opacity="0.9" />
                    <text
                      x={x + barW / 2}
                      y={y - 5}
                      textAnchor="middle"
                      fill="var(--text-strong)"
                      fontSize="9.5"
                      fontFamily="var(--font-mono)"
                    >
                      {fmtShort(b.val)}
                    </text>
                  </g>
                );
              })}
              <text
                x={cx}
                y="202"
                textAnchor="middle"
                fill="var(--text-strong)"
                fontSize="12"
                fontWeight="700"
                fontFamily="var(--font-display)"
                style={{ textTransform: 'capitalize' }}
              >
                #{idx + 1} {c.crop}
              </text>
            </g>
          );
        })}
      </svg>
    </div>
  );
}

export function FertilizerDosageChart({ rx }) {
  if (!rx) return null;
  const urea = Number(rx.urea_46_0_0_kg_ha ?? rx.urea_46_0_0 ?? 0);
  const dap = Number(rx.dap_18_46_0_kg_ha ?? rx.dap_18_46_0 ?? 0);
  const mop = Number(rx.mop_0_0_60_kg_ha ?? rx.mop_0_0_60 ?? 0);
  const maxKg = Math.max(50, urea, dap, mop);

  const items = [
    { name: 'Urea (46-0-0)', kg: urea, color: '#22C55E', note: 'Nitrogen Split Feed' },
    { name: 'DAP (18-46-0)', kg: dap, color: '#38BDF8', note: 'Basal P + 18% N Credit' },
    { name: 'MOP (0-0-60)', kg: mop, color: '#EF4444', note: 'Basal Potassium' }
  ];

  return (
    <div className="glass-panel" style={{ padding: 22 }}>
      <span className="micro-eyebrow" style={{ marginBottom: 4 }}>VISUAL NUTRIENT DOSAGE</span>
      <h3 style={{ fontSize: '1.02rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 14 }}>
        Fertilizer Application Volume (kg/ha &amp; 50 kg Bags)
      </h3>

      <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
        {items.map((item) => {
          const pct = Math.min(100, (item.kg / maxKg) * 100);
          return (
            <div key={item.name}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'baseline', marginBottom: 5 }}>
                <div>
                  <span style={{ fontWeight: 700, color: 'var(--text-strong)', fontSize: '0.84rem' }}>{item.name}</span>
                  <span style={{ fontSize: '0.72rem', color: 'var(--muted)', marginLeft: 8 }}>{item.note}</span>
                </div>
                <span className="font-mono" style={{ fontSize: '0.82rem', fontWeight: 700, color: item.color }}>
                  {item.kg.toFixed(1)} kg/ha ({(item.kg / 50).toFixed(1)} bags)
                </span>
              </div>
              <div style={{ height: 12, borderRadius: 999, background: 'var(--track-bg)', overflow: 'hidden' }}>
                <div
                  style={{
                    height: '100%',
                    width: `${Math.max(item.kg > 0 ? 4 : 0, pct)}%`,
                    borderRadius: 999,
                    background: `linear-gradient(90deg, ${item.color}99, ${item.color})`
                  }}
                />
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}

export function SoilHistoryTrendChart({ items }) {
  if (!Array.isArray(items) || items.length === 0) return null;

  // Chronological oldest -> newest for trend chart
  const ordered = [...items].reverse().slice(-12);
  const w = 520;
  const h = 150;
  const padX = 36;
  const padY = 18;
  const plotW = w - padX * 2;
  const plotH = h - padY * 2;

  const points = ordered.map((s, idx) => {
    const x = ordered.length === 1 ? padX + plotW / 2 : padX + (idx / (ordered.length - 1)) * plotW;
    const score = Math.max(0, Math.min(100, Number(s.soilHealthScore || 0)));
    const y = padY + plotH - (score / 100) * plotH;
    return { x, y, score, code: s.sampleCode, crop: s.topRecommendedCrop };
  });

  const linePath = points.map((p, i) => `${i === 0 ? 'M' : 'L'}${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' ');
  const areaPath =
    points.length > 1
      ? `${linePath} L${points[points.length - 1].x.toFixed(1)},${padY + plotH} L${points[0].x.toFixed(1)},${padY + plotH} Z`
      : '';

  const counts = {};
  items.forEach((s) => {
    const key = s.fertilityClass || 'Unknown';
    counts[key] = (counts[key] || 0) + 1;
  });
  const classEntries = Object.entries(counts).sort((a, b) => b[1] - a[1]);

  return (
    <div className="analytics-two-col" style={{ marginBottom: 20 }}>
      <div className="glass-panel" style={{ padding: 20 }}>
        <span className="micro-eyebrow" style={{ marginBottom: 4 }}>PERSONAL SOIL HEALTH TRAJECTORY</span>
        <h3 style={{ fontSize: '1rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 10 }}>
          Soil Health Score Trend (Your Account Only)
        </h3>
        <svg viewBox={`0 0 ${w} ${h + 18}`} style={{ width: '100%', height: 'auto', display: 'block' }} role="img" aria-label="Soil health score trend across your personal samples">
          <defs>
            <linearGradient id="tmHealthGrad" x1="0" y1="0" x2="0" y2="1">
              <stop offset="0%" stopColor="#047857" stopOpacity="0.45" />
              <stop offset="100%" stopColor="#34D399" stopOpacity="0.03" />
            </linearGradient>
          </defs>
          {[0, 50, 100].map((v) => {
            const y = padY + plotH - (v / 100) * plotH;
            return (
              <g key={v}>
                <line x1={padX} y1={y} x2={w - padX} y2={y} stroke="var(--chart-grid)" strokeDasharray="3 4" />
                <text x={padX - 6} y={y + 3} textAnchor="end" fill="var(--chart-label)" fontSize="9.5" fontFamily="var(--font-mono)">
                  {v}
                </text>
              </g>
            );
          })}
          {areaPath && <path d={areaPath} fill="url(#tmHealthGrad)" />}
          {points.length > 1 && <path d={linePath} fill="none" stroke="#34D399" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" />}
          {points.map((p, idx) => (
            <g key={idx}>
              <circle cx={p.x} cy={p.y} r="4.2" fill="#22C55E" stroke="var(--surface-container)" strokeWidth="1.5" />
              <text x={p.x} y={p.y - 8} textAnchor="middle" fill="var(--text-strong)" fontSize="9.5" fontWeight="600" fontFamily="var(--font-mono)">
                {Math.round(p.score)}
              </text>
            </g>
          ))}
        </svg>
      </div>

      <div className="glass-panel" style={{ padding: 20 }}>
        <span className="micro-eyebrow" style={{ marginBottom: 4 }}>ACCOUNT DISTRIBUTION</span>
        <h3 style={{ fontSize: '1rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 14 }}>
          Fertility Classification Breakdown ({items.length} Samples)
        </h3>
        <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
          {classEntries.map(([cls, count]) => {
            const pct = Math.round((count / items.length) * 100);
            const color = cls.includes('Optimal') || cls.includes('High')
              ? '#22C55E'
              : cls.includes('Saline') || cls.includes('Acidic') || cls.includes('Deficient')
                ? '#EF4444'
                : '#F59E0B';
            return (
              <div key={cls}>
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '0.8rem', marginBottom: 4 }}>
                  <span style={{ color: 'var(--text-strong)', fontWeight: 600 }}>{cls}</span>
                  <span className="font-mono" style={{ color, fontWeight: 700 }}>{count} ({pct}%)</span>
                </div>
                <div style={{ height: 9, borderRadius: 999, background: 'var(--track-bg)', overflow: 'hidden' }}>
                  <div style={{ height: '100%', width: `${pct}%`, background: color, borderRadius: 999 }} />
                </div>
              </div>
            );
          })}
        </div>
      </div>
    </div>
  );
}

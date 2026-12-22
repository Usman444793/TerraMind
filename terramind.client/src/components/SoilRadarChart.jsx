/**
 * Live 6-Axis Agronomic Soil Chemistry Radar Chart (Obsidian / Chrome / Laser Crimson).
 * Compares live entered N, P, K, pH Optimality, Salinity Safety, and Organic Carbon
 * against the FAO Optimal Target Envelope in real time.
 */
export function SoilRadarChart({ form }) {
  const hasInputs = [form.nitrogen, form.phosphorus, form.potassium, form.ph, form.ec, form.organicCarbon]
    .some((v) => v !== '' && v !== null && v !== undefined);
  const n = hasInputs ? Number(form.nitrogen || 0) : 80;
  const p = hasInputs ? Number(form.phosphorus || 0) : 45;
  const k = hasInputs ? Number(form.potassium || 0) : 55;
  const ph = hasInputs && form.ph !== '' ? Number(form.ph) : 6.8;
  const ec = hasInputs && form.ec !== '' ? Number(form.ec) : 0.9;
  const oc = hasInputs && form.organicCarbon !== '' ? Number(form.organicCarbon) : 0.9;

  const axes = [
    { label: 'Nitrogen', score: Math.min(1, n / 110), raw: form.nitrogen !== '' ? `${n} kg/ha` : '—', status: !hasInputs ? 'mid' : n >= 65 ? 'ok' : n >= 35 ? 'mid' : 'low' },
    { label: 'Phosphorus', score: Math.min(1, p / 65), raw: form.phosphorus !== '' ? `${p} kg/ha` : '—', status: !hasInputs ? 'mid' : p >= 35 ? 'ok' : p >= 20 ? 'mid' : 'low' },
    { label: 'Potassium', score: Math.min(1, k / 65), raw: form.potassium !== '' ? `${k} kg/ha` : '—', status: !hasInputs ? 'mid' : k >= 35 ? 'ok' : k >= 20 ? 'mid' : 'low' },
    { label: 'pH Balance', score: Math.max(0.08, 1 - Math.abs(ph - 6.75) / 2.8), raw: form.ph !== '' ? `pH ${ph}` : '—', status: !hasInputs ? 'mid' : ph >= 5.8 && ph <= 7.6 ? 'ok' : ph >= 5.0 && ph <= 8.3 ? 'mid' : 'low' },
    { label: 'EC Safety', score: Math.max(0.06, 1 - Math.max(0, ec - 0.6) / 5.2), raw: form.ec !== '' ? `${ec} dS/m` : '—', status: !hasInputs ? 'mid' : ec < 2.0 ? 'ok' : ec < 3.6 ? 'mid' : 'low' },
    { label: 'Organic C', score: Math.min(1, oc / 1.15), raw: form.organicCarbon !== '' ? `${oc}%` : '—', status: !hasInputs ? 'mid' : oc >= 0.75 ? 'ok' : oc >= 0.45 ? 'mid' : 'low' }
  ];

  const cx = 135;
  const cy = 118;
  const maxR = 82;

  const pointAt = (index, ratio) => {
    const angle = (Math.PI * 2 * index) / axes.length - Math.PI / 2;
    return [cx + Math.cos(angle) * maxR * ratio, cy + Math.sin(angle) * maxR * ratio];
  };

  const ringPoints = (ratio) =>
    axes.map((_, i) => pointAt(i, ratio).map((v) => v.toFixed(1)).join(',')).join(' ');

  const userPolygon = axes
    .map((a, i) => pointAt(i, Math.max(0.08, a.score)).map((v) => v.toFixed(1)).join(','))
    .join(' ');

  const statusColor = (s) => (s === 'ok' ? 'var(--accent-emerald-text)' : s === 'mid' ? 'var(--accent-amber-text)' : 'var(--accent-crimson-text)');

  return (
    <div className="glass-panel" style={{ padding: 20 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10 }}>
        <div>
          <span className="micro-eyebrow" style={{ marginBottom: 2 }}>LIVE CHEMISTRY TELEMETRY</span>
          <h4 style={{ fontSize: '0.98rem', fontWeight: 700, color: 'var(--text-strong)' }}>Soil Equilibrium Radar vs. FAO Ideal</h4>
        </div>
        <div style={{ display: 'flex', gap: 10, fontSize: '0.68rem', color: 'var(--muted)' }}>
          <span style={{ color: 'var(--accent-emerald-text)' }}>● Current</span>
          <span style={{ color: '#38BDF8' }}>┄ FAO Target</span>
        </div>
      </div>

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 12, alignItems: 'center' }}>
        <svg viewBox="0 0 270 236" style={{ width: '100%', maxWidth: 260, height: 'auto', display: 'block', margin: '0 auto' }}>
          {[0.33, 0.66, 1.0].map((r) => (
            <polygon
              key={r}
              points={ringPoints(r)}
              fill="none"
              stroke="var(--chart-grid)"
              strokeWidth="1"
            />
          ))}
          {/* FAO Optimal Target Reference Band */}
          <polygon
            points={ringPoints(0.8)}
            fill="rgba(56,189,248,0.08)"
            stroke="rgba(56,189,248,0.65)"
            strokeWidth="1.2"
            strokeDasharray="4 3"
          />

          {axes.map((axis, i) => {
            const [x2, y2] = pointAt(i, 1.0);
            const [lx, ly] = pointAt(i, 1.2);
            return (
              <g key={axis.label}>
                <line x1={cx} y1={cy} x2={x2} y2={y2} stroke="var(--chart-grid)" strokeWidth="1" />
                <text
                  x={lx}
                  y={ly}
                  textAnchor="middle"
                  dominantBaseline="middle"
                  fill="var(--chart-label)"
                  fontSize="9.5"
                  fontFamily="Poppins, sans-serif"
                  fontWeight="600"
                >
                  {axis.label}
                </text>
              </g>
            );
          })}

          {/* Live User Soil Polygon */}
          <polygon
            points={userPolygon}
            fill="rgba(52,211,153,0.22)"
            stroke="#34D399"
            strokeWidth="2"
          />
          {axes.map((a, i) => {
            const [px, py] = pointAt(i, Math.max(0.08, a.score));
            return (
              <circle
                key={`${a.label}-dot`}
                cx={px}
                cy={py}
                r="3.8"
                fill={a.status === 'ok' ? '#22C55E' : a.status === 'mid' ? '#F59E0B' : '#DC2626'}
                stroke="var(--surface-container)"
                strokeWidth="1.5"
              />
            );
          })}
        </svg>

        <div style={{ display: 'flex', flexDirection: 'column', gap: 7 }}>
          {axes.map((a) => (
            <div
              key={a.label}
              style={{
                display: 'flex',
                justifyContent: 'space-between',
                alignItems: 'center',
                padding: '6px 10px',
                borderRadius: 8,
                background: 'var(--card-inner)',
                border: '1px solid var(--border)',
                fontSize: '0.74rem'
              }}
            >
              <span style={{ color: 'var(--chrome)', fontWeight: 500 }}>{a.label}</span>
              <span className="font-mono" style={{ color: statusColor(a.status), fontWeight: 700 }}>
                {a.raw}
              </span>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}

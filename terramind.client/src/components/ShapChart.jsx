export function ShapChart({ attributions = [], title = 'SHAP TreeExplainer Attribution' }) {
  if (!attributions || attributions.length === 0) {
    return (
      <div className="glass-panel" style={{ padding: 24, color: 'var(--muted)' }}>
        No SHAP attributions available for this sample.
      </div>
    );
  }

  const items = attributions.slice(0, 8);
  const maxAbs = Math.max(...items.map((x) => Math.abs(x.shap_value ?? x.shapValue ?? 0)), 0.05);

  return (
    <div className="glass-panel" style={{ padding: 24 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 18, flexWrap: 'wrap', gap: 10 }}>
        <div>
          <span className="micro-eyebrow" style={{ marginBottom: 4 }}>Explainable AI</span>
          <h3 style={{ fontSize: '1.08rem', fontWeight: 700, color: 'var(--text-strong)' }}>{title}</h3>
        </div>
        <div style={{ display: 'flex', gap: 14, fontSize: '0.75rem', color: 'var(--chrome)' }}>
          <span style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
            <span style={{ width: 10, height: 10, borderRadius: 2, background: '#10B981' }} />
            Positive Driver
          </span>
          <span style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
            <span style={{ width: 10, height: 10, borderRadius: 2, background: '#D41514' }} />
            Limiting / Risk Factor
          </span>
        </div>
      </div>

      <div style={{ display: 'flex', flexDirection: 'column', gap: 11 }}>
        {items.map((item, idx) => {
          const val = Number(item.shap_value ?? item.shapValue ?? 0);
          const raw = item.raw_value ?? item.rawValue;
          const label = item.display_name ?? item.displayName ?? item.feature;
          const isPositive = val >= 0;
          const pct = Math.min(100, (Math.abs(val) / maxAbs) * 100);

          return (
            <div
              key={`${item.feature}-${idx}`}
              style={{
                display: 'grid',
                gridTemplateColumns: 'minmax(150px, 195px) 1fr 84px',
                gap: 12,
                alignItems: 'center'
              }}
            >
              <div style={{ overflow: 'hidden' }}>
                <div style={{ fontSize: '0.82rem', fontWeight: 500, color: 'var(--platinum)', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                  {label}
                </div>
                <div className="font-mono" style={{ fontSize: '0.7rem', color: 'var(--muted)' }}>
                  val: {typeof raw === 'number' ? raw.toFixed(2) : raw}
                </div>
              </div>

              <div
                style={{
                  position: 'relative',
                  height: 22,
                  background: 'var(--track-bg)',
                  borderRadius: 6,
                  border: '1px solid var(--border)',
                  display: 'grid',
                  gridTemplateColumns: '1fr 1px 1fr',
                  alignItems: 'center',
                  overflow: 'hidden'
                }}
              >
                {/* Negative half (right-aligned) */}
                <div style={{ display: 'flex', justifyContent: 'flex-end', height: '100%', padding: '3px 0' }}>
                  {!isPositive && (
                    <div
                      style={{
                        width: `${pct}%`,
                        height: '100%',
                        background: 'linear-gradient(90deg, #D41514, #ff4745)',
                        borderRadius: '4px 0 0 4px',
                        transition: 'width 0.45s cubic-bezier(0.2, 0.8, 0.2, 1)'
                      }}
                    />
                  )}
                </div>

                {/* Zero axis */}
                <div style={{ height: '100%', background: 'rgba(205,203,202,0.35)' }} />

                {/* Positive half (left-aligned) */}
                <div style={{ display: 'flex', justifyContent: 'flex-start', height: '100%', padding: '3px 0' }}>
                  {isPositive && (
                    <div
                      style={{
                        width: `${pct}%`,
                        height: '100%',
                        background: 'linear-gradient(90deg, #059669, #34d399)',
                        borderRadius: '0 4px 4px 0',
                        transition: 'width 0.45s cubic-bezier(0.2, 0.8, 0.2, 1)'
                      }}
                    />
                  )}
                </div>
              </div>

              <div
                className="font-mono"
                style={{
                  textAlign: 'right',
                  fontSize: '0.78rem',
                  fontWeight: 600,
                  color: isPositive ? 'var(--accent-emerald-text)' : 'var(--accent-crimson-text)'
                }}
              >
                {val >= 0 ? `+${val.toFixed(4)}` : val.toFixed(4)}
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}

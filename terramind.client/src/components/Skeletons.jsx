export function AnalysisResultSkeleton() {
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }} aria-busy="true" aria-label="Analyzing soil sample">
      {/* Live Emerald Pipeline Status Pill */}
      <div
        className="glass-panel"
        style={{
          padding: '12px 18px',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          gap: 12,
          borderColor: 'rgba(52, 211, 153, 0.32)'
        }}
      >
        <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
          <span className="status-dot" style={{ background: 'var(--secondary)' }} />
          <span className="font-mono" style={{ fontSize: 12, color: 'var(--accent-emerald-text)', fontWeight: 600 }}>
            RUNNING FAO ECOCROP + USDA HANDBOOK 60 + SHAP + GEMINI MCP...
          </span>
        </div>
        <div className="skeleton" style={{ height: 22, width: 110, borderRadius: 9999 }} />
      </div>

      {/* Bento Top Row: Score Ring + Crop Suitability Bars */}
      <div className="glass-panel" style={{ padding: 24 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12, marginBottom: 20 }}>
          <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
            <div className="skeleton" style={{ height: 11, width: 150, borderRadius: 6 }} />
            <div className="skeleton" style={{ height: 24, width: 250, borderRadius: 8 }} />
          </div>
          <div style={{ display: 'flex', gap: 8 }}>
            <div className="skeleton" style={{ height: 28, width: 98, borderRadius: 9999 }} />
            <div className="skeleton" style={{ height: 28, width: 112, borderRadius: 9999 }} />
          </div>
        </div>

        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: 24, alignItems: 'center' }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 18 }}>
            <div className="skeleton skeleton-circle" style={{ width: 132, height: 132, flexShrink: 0 }} />
            <div style={{ flex: 1 }}>
              <div className="skeleton" style={{ height: 12, width: '65%', marginBottom: 10 }} />
              <div className="skeleton" style={{ height: 20, width: '88%', marginBottom: 10 }} />
              <div className="skeleton" style={{ height: 12, width: '72%' }} />
            </div>
          </div>

          <div style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            {[92, 78, 64].map((w, idx) => (
              <div key={idx}>
                <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 6 }}>
                  <div className="skeleton" style={{ height: 13, width: 110 }} />
                  <div className="skeleton" style={{ height: 13, width: 72, borderRadius: 9999 }} />
                </div>
                <div className="skeleton" style={{ height: 10, width: `${w}%`, borderRadius: 9999 }} />
              </div>
            ))}
          </div>
        </div>
      </div>

      {/* Bento Sub-Tab Bar Shimmer */}
      <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
        {[120, 110, 130, 125, 115].map((w, i) => (
          <div key={i} className="skeleton" style={{ height: 34, width: w, borderRadius: 9999 }} />
        ))}
      </div>

      {/* Bento 2-Column Analytics & ROI Shimmer */}
      <div className="analytics-two-col">
        <div className="glass-panel" style={{ padding: 22 }}>
          <div className="skeleton" style={{ height: 11, width: 140, marginBottom: 8 }} />
          <div className="skeleton" style={{ height: 20, width: 220, marginBottom: 18 }} />
          {[84, 70, 58, 46, 36].map((w, i) => (
            <div key={i} style={{ display: 'flex', alignItems: 'center', gap: 12, marginBottom: 12 }}>
              <div className="skeleton" style={{ height: 12, width: 105, flexShrink: 0 }} />
              <div className="skeleton" style={{ height: 14, width: `${w}%`, borderRadius: 9999 }} />
            </div>
          ))}
        </div>

        <div className="glass-panel" style={{ padding: 22 }}>
          <div className="skeleton" style={{ height: 11, width: 160, marginBottom: 8 }} />
          <div className="skeleton" style={{ height: 20, width: 210, marginBottom: 16 }} />
          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10, marginBottom: 14 }}>
            <div className="skeleton" style={{ height: 68, borderRadius: 12 }} />
            <div className="skeleton" style={{ height: 68, borderRadius: 12 }} />
          </div>
          <div className="skeleton skeleton-line" style={{ width: '94%' }} />
          <div className="skeleton skeleton-line" style={{ width: '82%' }} />
          <div className="skeleton skeleton-line" style={{ width: '68%' }} />
        </div>
      </div>
    </div>
  );
}

export function TableSkeleton({ rows = 6 }) {
  return (
    <div className="glass-panel" style={{ padding: 22 }} aria-busy="true">
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 18 }}>
        <div className="skeleton" style={{ height: 20, width: 220 }} />
        <div className="skeleton" style={{ height: 28, width: 110, borderRadius: 9999 }} />
      </div>
      {Array.from({ length: rows }).map((_, i) => (
        <div
          key={i}
          style={{
            display: 'grid',
            gridTemplateColumns: '1.2fr 1fr 1fr 0.8fr 0.8fr',
            gap: 14,
            padding: '13px 0',
            borderBottom: '1px solid var(--border)'
          }}
        >
          <div className="skeleton" style={{ height: 14 }} />
          <div className="skeleton" style={{ height: 14 }} />
          <div className="skeleton" style={{ height: 14 }} />
          <div className="skeleton" style={{ height: 20, borderRadius: 9999 }} />
          <div className="skeleton" style={{ height: 14 }} />
        </div>
      ))}
    </div>
  );
}

export function BenchmarksSkeleton() {
  return (
    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(240px, 1fr))', gap: 16 }} aria-busy="true">
      {[1, 2, 3, 4].map((n) => (
        <div key={n} className="glass-panel" style={{ padding: 20 }}>
          <div className="skeleton" style={{ height: 11, width: 115, marginBottom: 12 }} />
          <div className="skeleton" style={{ height: 32, width: 145, marginBottom: 12, borderRadius: 8 }} />
          <div className="skeleton" style={{ height: 10, width: '84%', borderRadius: 6 }} />
        </div>
      ))}
    </div>
  );
}

export function AnalysisResultSkeleton() {
  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
      <div className="glass-panel" style={{ padding: 24 }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 18 }}>
          <div className="skeleton" style={{ height: 22, width: 220 }} />
          <div className="skeleton" style={{ height: 26, width: 110, borderRadius: 999 }} />
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: '160px 1fr', gap: 24, alignItems: 'center' }}>
          <div className="skeleton skeleton-circle" style={{ width: 148, height: 148 }} />
          <div>
            <div className="skeleton skeleton-line" style={{ width: '75%', height: 18 }} />
            <div className="skeleton skeleton-line" style={{ width: '92%' }} />
            <div className="skeleton skeleton-line" style={{ width: '84%' }} />
            <div className="skeleton skeleton-line" style={{ width: '65%' }} />
          </div>
        </div>
      </div>

      <div className="glass-panel" style={{ padding: 24 }}>
        <div className="skeleton" style={{ height: 20, width: 260, marginBottom: 18 }} />
        {[82, 68, 56, 44, 38, 28].map((w, i) => (
          <div key={i} style={{ display: 'flex', alignItems: 'center', gap: 12, marginBottom: 12 }}>
            <div className="skeleton" style={{ height: 14, width: 130 }} />
            <div className="skeleton" style={{ height: 18, width: `${w}%`, borderRadius: 6 }} />
          </div>
        ))}
      </div>

      <div className="glass-panel" style={{ padding: 24 }}>
        <div className="skeleton" style={{ height: 22, width: 290, marginBottom: 14 }} />
        <div className="skeleton skeleton-line" />
        <div className="skeleton skeleton-line" style={{ width: '94%' }} />
        <div className="skeleton skeleton-line" style={{ width: '88%' }} />
        <div className="skeleton skeleton-line" style={{ width: '70%' }} />
      </div>
    </div>
  );
}

export function TableSkeleton({ rows = 6 }) {
  return (
    <div className="glass-panel" style={{ padding: 20 }}>
      <div className="skeleton" style={{ height: 22, width: 220, marginBottom: 18 }} />
      {Array.from({ length: rows }).map((_, i) => (
        <div
          key={i}
          style={{
            display: 'grid',
            gridTemplateColumns: '1.2fr 1fr 1fr 0.8fr 0.8fr',
            gap: 14,
            padding: '12px 0',
            borderBottom: '1px solid rgba(205,203,202,0.06)'
          }}
        >
          <div className="skeleton" style={{ height: 15 }} />
          <div className="skeleton" style={{ height: 15 }} />
          <div className="skeleton" style={{ height: 15 }} />
          <div className="skeleton" style={{ height: 15 }} />
          <div className="skeleton" style={{ height: 15 }} />
        </div>
      ))}
    </div>
  );
}

export function BenchmarksSkeleton() {
  return (
    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 16 }}>
      {[1, 2, 3, 4].map((n) => (
        <div key={n} className="glass-panel" style={{ padding: 22 }}>
          <div className="skeleton" style={{ height: 14, width: 110, marginBottom: 12 }} />
          <div className="skeleton" style={{ height: 34, width: 150, marginBottom: 12 }} />
          <div className="skeleton" style={{ height: 12, width: '85%' }} />
        </div>
      ))}
    </div>
  );
}

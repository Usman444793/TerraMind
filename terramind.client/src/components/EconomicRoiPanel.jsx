export function EconomicRoiPanel({ roi }) {
  if (!roi || !Array.isArray(roi.crops) || roi.crops.length === 0) return null;

  const fmt = (val, cur) =>
    `${cur || roi.currency || 'PKR'} ${Number(val || 0).toLocaleString(undefined, { maximumFractionDigits: 0 })}`;

  return (
    <div className="glass-panel" style={{ padding: 24 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 14 }}>
        <div>
          <span className="micro-eyebrow" style={{ marginBottom: 4 }}>
            FARM-LEVEL ECONOMIC INTELLIGENCE • {roi.price_table_version || 'NFDC-PARC REF'}
          </span>
          <h3 style={{ fontSize: '1.08rem', fontWeight: 800, color: 'var(--text-strong)' }}>
            Full Cost-Accounted Net Profit, Scenarios &amp; Break-Even ({roi.currency})
          </h3>
        </div>
        {roi.is_provisional ? (
          <span className="pill pill-crimson">PROVISIONAL — OOD / EXTREME STRESS</span>
        ) : roi.most_profitable_crop ? (
          <span className="pill pill-emerald">
            #1 Ref Benchmark: {roi.most_profitable_crop}
          </span>
        ) : null}
      </div>

      {roi.provisional_reason && (
        <div
          style={{
            marginBottom: 14,
            padding: '10px 14px',
            borderRadius: 10,
            background: 'rgba(212,21,20,0.12)',
            border: '1px solid rgba(212,21,20,0.45)',
            color: '#ffb4b4',
            fontSize: '0.78rem',
            lineHeight: 1.5
          }}
        >
          <strong>Provisional Economic Estimate:</strong> {roi.provisional_reason}
        </div>
      )}

      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(240px, 1fr))', gap: 14 }}>
        {roi.crops.map((c, idx) => {
          const isBest = idx === 0 && !roi.is_provisional;
          const isIncomplete = String(c.estimate_status || '').startsWith('INCOMPLETE');
          const cur = c.currency || roi.currency || 'PKR';
          const cb = c.cost_breakdown;
          const sc = c.scenarios;

          return (
            <div
              key={c.crop}
              style={{
                background: isBest ? 'var(--crimson-soft)' : 'var(--card-inner)',
                border: isBest ? '1px solid var(--crimson)' : '1px solid var(--border)',
                borderRadius: 12,
                padding: 16
              }}
            >
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
                <span style={{ fontWeight: 700, fontSize: '1rem', color: 'var(--text-strong)', textTransform: 'capitalize' }}>
                  #{c.economic_rank || idx + 1} {c.crop}
                </span>
                {!isIncomplete && (
                  <span className="font-mono" style={{ fontSize: '0.72rem', color: 'var(--accent-emerald-text)', fontWeight: 700 }}>
                    BCR {c.benefit_cost_ratio}x
                  </span>
                )}
              </div>

              {isIncomplete ? (
                <div style={{ fontSize: '0.78rem', color: 'var(--accent-amber-text)', lineHeight: 1.5 }}>
                  <strong>Incomplete Estimate:</strong> {c.warning || 'Missing verified cost-of-production table.'}
                </div>
              ) : (
                <>
                  <div
                    className="font-display"
                    style={{
                      fontSize: '1.32rem',
                      fontWeight: 800,
                      color: Number(c.expected_net_profit) < 0 ? 'var(--accent-crimson-text)' : isBest ? 'var(--accent-emerald-text)' : 'var(--text-strong)',
                      marginBottom: 3
                    }}
                  >
                    {fmt(c.expected_net_profit, cur)}
                  </div>
                  <div className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)', marginBottom: 10 }}>
                    NET PROFIT/HA • ROI {c.roi_pct}%{c.net_margin_pct !== undefined ? ` • MARGIN ${c.net_margin_pct}%` : ''}
                  </div>

                  <div style={{ fontSize: '0.75rem', color: 'var(--chrome)', display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 6, marginBottom: 10 }}>
                    <span>Yield: <strong>{c.expected_yield_tons_ha} t/ha</strong></span>
                    <span>Total Cost: <strong>{fmt(c.total_production_cost, cur)}</strong></span>
                    <span>Fert/Amend: <strong>{fmt(c.fertilizer_and_amendment_cost, cur)}</strong></span>
                    <span>Break-Even: <strong>{c.break_even_yield_t_ha ?? '—'} t/ha</strong></span>
                  </div>

                  {cb && (
                    <div
                      className="font-mono"
                      style={{
                        fontSize: '0.65rem',
                        color: 'var(--muted)',
                        borderTop: '1px solid var(--border)',
                        paddingTop: 8,
                        marginBottom: 8,
                        lineHeight: 1.55
                      }}
                    >
                      Seed: {fmt(cb.seed, cur)} • Irrig: {fmt(cb.irrigation_and_energy, cur)} • Labour/Mach: {fmt(cb.labour_and_machinery, cur)} • Prep/Trans: {fmt(cb.land_prep_and_transport, cur)}
                    </div>
                  )}

                  {sc && (
                    <div
                      className="font-mono"
                      style={{
                        display: 'flex',
                        justifyContent: 'space-between',
                        fontSize: '0.64rem',
                        padding: '6px 8px',
                        borderRadius: 8,
                        background: 'rgba(255,255,255,0.03)',
                        border: '1px solid rgba(205,203,202,0.08)'
                      }}
                    >
                      <span style={{ color: 'var(--accent-crimson-text)' }}>Worst: {fmt(sc.worst_case_net_profit, cur)}</span>
                      <span style={{ color: 'var(--accent-emerald-text)' }}>Best: {fmt(sc.best_case_net_profit, cur)}</span>
                    </div>
                  )}
                </>
              )}
            </div>
          );
        })}
      </div>

      {roi.disclaimer && (
        <div className="font-mono" style={{ marginTop: 12, fontSize: '0.66rem', color: 'var(--muted)', lineHeight: 1.45 }}>
          Note: {roi.disclaimer}
        </div>
      )}
    </div>
  );
}

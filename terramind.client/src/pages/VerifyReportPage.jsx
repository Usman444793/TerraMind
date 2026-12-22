import { useEffect, useState } from 'react';
import QRCode from 'qrcode';
import { api } from '../services/api';
import { useTheme } from '../context/ThemeContext';
import { IconBadgeCheck, IconMoon, IconSun, TerraMindLogo } from '../components/Icons';

/**
 * Public Tamper-Evident Lab Report Verification Certificate Page (/verify/:sampleCode).
 * Allows anyone scanning a printed QuestPDF report to confirm authenticity without exposing PII.
 */
export function VerifyReportPage({ sampleCode, onBackHome }) {
  const { theme, toggleTheme } = useTheme();
  const [data, setData] = useState(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [qrUrl, setQrUrl] = useState('');

  useEffect(() => {
    let active = true;
    api
      .verifyReport(sampleCode)
      .then((res) => {
        if (active) setData(res);
      })
      .catch((err) => {
        if (active) setError(err.message || 'Could not verify this laboratory code.');
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    const fullUrl = `${window.location.origin}/verify/${encodeURIComponent(sampleCode)}`;
    QRCode.toDataURL(fullUrl, { width: 160, margin: 1, color: { dark: '#09090B', light: '#FFFFFF' } })
      .then((url) => {
        if (active) setQrUrl(url);
      })
      .catch(() => {});

    return () => {
      active = false;
    };
  }, [sampleCode]);

  return (
    <div style={{ minHeight: '100vh', background: 'var(--surface)', color: 'var(--platinum)', padding: '36px 20px' }}>
      <div style={{ maxWidth: 680, margin: '0 auto' }}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 24 }}>
          <button type="button" onClick={onBackHome} style={{ display: 'inline-flex', alignItems: 'center', gap: 10 }}>
            <TerraMindLogo size={36} />
            <div style={{ textAlign: 'left' }}>
              <div className="font-display" style={{ fontWeight: 800, fontSize: 18, color: 'var(--text-strong)' }}>TERRAMIND</div>
              <div className="font-mono" style={{ fontSize: 10, color: 'var(--muted)' }}>DIGITAL LAB VERIFICATION</div>
            </div>
          </button>
          <button type="button" onClick={toggleTheme} className="btn btn-chrome" style={{ padding: '8px 11px' }} aria-label="Toggle theme">
            {theme === 'dark' ? <IconSun size={16} /> : <IconMoon size={16} />}
          </button>
        </div>

        <div className="glass-panel" style={{ padding: 28 }}>
          {loading ? (
            <div className="skeleton skeleton-title" />
          ) : error || !data?.verified ? (
            <div>
              <span className="pill pill-crimson" style={{ marginBottom: 12 }}>UNVERIFIED RECORD</span>
              <h1 className="font-display" style={{ fontSize: '1.5rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 8 }}>
                Report Not Found ({sampleCode})
              </h1>
              <p style={{ color: 'var(--chrome)', fontSize: '0.88rem' }}>{error || 'No matching laboratory record exists.'}</p>
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 14 }}>
                <div>
                  <span className="pill pill-emerald" style={{ marginBottom: 8 }}>
                    <IconBadgeCheck size={14} /> AUTHENTIC TERRAMIND LAB REPORT
                  </span>
                  <h1 className="font-display" style={{ fontSize: '1.6rem', fontWeight: 800, color: 'var(--text-strong)' }}>
                    Sample {data.sampleCode}
                  </h1>
                  <p className="font-mono" style={{ fontSize: '0.76rem', color: 'var(--accent-emerald-text)', marginTop: 4 }}>
                    Integrity Digest ID (SHA-256 16-hex prefix): TM-VERIFY-{data.sha256Checksum}
                  </p>
                </div>
                {qrUrl && (
                  <div style={{ background: '#FFFFFF', padding: 8, borderRadius: 10 }}>
                    <img src={qrUrl} alt={`Verification QR for ${data.sampleCode}`} width={112} height={112} style={{ display: 'block' }} />
                  </div>
                )}
              </div>

              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))', gap: 10 }}>
                {[
                  ['Region', data.region],
                  ['Fertility Diagnosis', data.fertilityClass],
                  ['Soil Health Index', `${Math.round(data.soilHealthScore)}/100`],
                  ['Top Crop Match', data.topRecommendedCrop],
                  ['LIMS QC Status', data.qcStatus],
                  ['Agronomy Engine', data.ruleEngineVersion]
                ].map(([k, v]) => (
                  <div key={k} style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 10, padding: 12 }}>
                    <div className="font-mono" style={{ fontSize: '0.64rem', color: 'var(--muted)', textTransform: 'uppercase' }}>{k}</div>
                    <div style={{ fontWeight: 700, fontSize: '0.9rem', color: 'var(--text-strong)', marginTop: 4, textTransform: 'capitalize' }}>{v}</div>
                  </div>
                ))}
              </div>

              <p className="font-mono" style={{ fontSize: '0.7rem', color: 'var(--muted)' }}>
                Issued UTC: {new Date(data.issuedAtUtc).toUTCString()} • Personal notes, plot IDs, and farmer PII remain strictly private &amp; encrypted at rest.
              </p>
            </div>
          )}

          <div style={{ marginTop: 22 }}>
            <button type="button" onClick={onBackHome} className="btn btn-crimson">
              Back to TerraMind
            </button>
          </div>
        </div>
      </div>
    </div>
  );
}

import { useEffect, useState } from 'react';
import QRCode from 'qrcode';
import { IconBadgeCheck, IconDownload, IconQrCode } from './Icons';

/**
 * Live In-Dashboard Scannable Report Verification QR Card.
 * Displays the tamper-evident verification QR code right beside your analysis report + 1-click PDF & Verify link.
 */
export function ReportQrCard({ sample, onDownloadPdf, downloadingPdf }) {
  const [qrUrl, setQrUrl] = useState('');

  const verifyUrl = sample?.sampleCode
    ? `${window.location.origin}/verify/${encodeURIComponent(sample.sampleCode)}`
    : '';

  useEffect(() => {
    if (!verifyUrl) return;
    let active = true;
    QRCode.toDataURL(verifyUrl, {
      width: 160,
      margin: 1,
      color: { dark: '#09090B', light: '#FFFFFF' }
    })
      .then((url) => {
        if (active) setQrUrl(url);
      })
      .catch(() => {});
    return () => {
      active = false;
    };
  }, [verifyUrl]);

  if (!sample?.sampleCode) return null;

  return (
    <div className="glass-panel" style={{ padding: 20, display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 18 }}>
      <div style={{ flex: '1 1 260px' }}>
        <span className="micro-eyebrow" style={{ marginBottom: 4 }}>DIGITAL LAB AUTHENTICITY &amp; QR CERTIFICATE</span>
        <h3 style={{ fontSize: '1.05rem', fontWeight: 800, color: 'var(--text-strong)', display: 'flex', alignItems: 'center', gap: 8, marginBottom: 6 }}>
          <IconBadgeCheck size={17} /> Verified Report QR — {sample.sampleCode}
        </h3>
        <p style={{ fontSize: '0.8rem', color: 'var(--chrome)', lineHeight: 1.55, marginBottom: 12 }}>
          Scan this QR code (also stamped inside your downloaded A4 QuestPDF report with a 16-hex SHA-256 verification digest prefix) to open the public non-PII record certificate at <code className="font-mono">{`/verify/${sample.sampleCode}`}</code>.
        </p>
        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
          <button
            type="button"
            disabled={downloadingPdf}
            className="btn btn-crimson"
            style={{ padding: '8px 16px', fontSize: '0.78rem' }}
            onClick={() => onDownloadPdf(sample.id, sample.sampleCode)}
          >
            <IconDownload size={14} /> {downloadingPdf ? 'Generating PDF...' : 'Download QR-Stamped QuestPDF'}
          </button>
          <a
            href={verifyUrl}
            target="_blank"
            rel="noopener noreferrer"
            className="btn btn-chrome"
            style={{ padding: '8px 16px', fontSize: '0.78rem' }}
          >
            <IconQrCode size={14} /> Open Public Verification Page
          </a>
        </div>
      </div>

      <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 6 }}>
        <div style={{ background: '#FFFFFF', padding: 10, borderRadius: 12, border: '1px solid var(--border)' }}>
          {qrUrl ? (
            <img src={qrUrl} alt={`Verification QR code for ${sample.sampleCode}`} width={120} height={120} style={{ display: 'block' }} />
          ) : (
            <div style={{ width: 120, height: 120, display: 'flex', alignItems: 'center', justifyContent: 'center', color: '#09090B', fontSize: 11 }}>
              Generating QR...
            </div>
          )}
        </div>
        <span className="font-mono" style={{ fontSize: '0.66rem', color: 'var(--muted)' }}>
          Scan to Verify Report
        </span>
      </div>
    </div>
  );
}

import { useEffect, useState } from 'react';
import QRCode from 'qrcode';
import { IconCopy, IconLock, IconQrCode, IconShield } from './Icons';

/**
 * 100% Local/Offline RFC 6238 QR-Code Authenticator MFA Setup & Management Card.
 * Generates the scannable QR code directly in-browser (never sends secrets to any external server),
 * tracks the live 30s TOTP rotation window, detects PC/Server clock skew, and supports enable & disable.
 */
export function TotpQrCard({
  user,
  totpSetup,
  totpVerifyCode,
  setTotpVerifyCode,
  totpMessage,
  totpError,
  recoveryCodes = [],
  onSetup,
  onEnable,
  onDisable,
  onRegenerateRecoveryCodes
}) {
  const [qrDataUrl, setQrDataUrl] = useState('');
  const [copied, setCopied] = useState(false);
  const [copiedCodes, setCopiedCodes] = useState(false);
  const [disableCode, setDisableCode] = useState('');
  const [showDisable, setShowDisable] = useState(false);
  const [secondsLeft, setSecondsLeft] = useState(() => 30 - (Math.floor(Date.now() / 1000) % 30));
  const [clockSkewSeconds, setClockSkewSeconds] = useState(0);

  useEffect(() => {
    const timer = setInterval(() => {
      setSecondsLeft(30 - (Math.floor(Date.now() / 1000) % 30));
    }, 1000);
    return () => clearInterval(timer);
  }, []);

  useEffect(() => {
    if (!totpSetup?.otpAuthUri) {
      return;
    }
    let active = true;
    QRCode.toDataURL(totpSetup.otpAuthUri, {
      width: 220,
      margin: 2,
      errorCorrectionLevel: 'M',
      color: { dark: '#09090B', light: '#FFFFFF' }
    })
      .then((url) => {
        if (active) {
          setQrDataUrl(url);
          setClockSkewSeconds(
            totpSetup?.serverUtc ? Math.round(Math.abs(Date.now() - Date.parse(totpSetup.serverUtc)) / 1000) : 0
          );
        }
      })
      .catch(() => {
        if (active) setQrDataUrl('');
      });
    return () => {
      active = false;
    };
  }, [totpSetup?.otpAuthUri, totpSetup?.serverUtc]);

  const handleCopySecret = async () => {
    if (!totpSetup?.secret) return;
    try {
      await navigator.clipboard.writeText(totpSetup.secret);
      setCopied(true);
      setTimeout(() => setCopied(false), 2000);
    } catch {
      setCopied(false);
    }
  };

  return (
    <div className="glass-panel-crimson" style={{ padding: 24, marginBottom: 20 }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 14 }}>
        <div>
          <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap', marginBottom: 6 }}>
            <h3 style={{ fontWeight: 800, color: 'var(--text-strong)', fontSize: '1.08rem' }}>
              Two-Factor Authentication (QR Code Authenticator — 100% Free)
            </h3>
            <span className={`pill ${user?.twoFactorEnabled ? 'pill-emerald' : 'pill-amber'}`}>
              {user?.twoFactorEnabled ? 'ACTIVE • PROTECTED' : 'NOT ENABLED'}
            </span>
          </div>
          <p style={{ fontSize: '0.82rem', color: 'var(--chrome)' }}>
            Scan the QR code with Google Authenticator, Microsoft Authenticator, or Authy to automatically link your individual account ({user?.email}). Secrets are encrypted at rest with AES-256-GCM.
          </p>
        </div>

        <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
          <button type="button" className="btn btn-crimson" onClick={() => onSetup(false)}>
            <IconQrCode size={16} />
            <span>{user?.twoFactorEnabled ? 'Show / Rotate QR' : 'Generate MFA QR Code'}</span>
          </button>
          {user?.twoFactorEnabled && (
            <>
              <button
                type="button"
                className="btn btn-chrome"
                onClick={onRegenerateRecoveryCodes}
              >
                <IconCopy size={15} /> Recovery Codes
              </button>
              <button
                type="button"
                className="btn btn-chrome"
                onClick={() => setShowDisable((v) => !v)}
              >
                <IconLock size={15} /> Disable 2FA
              </button>
            </>
          )}
        </div>
      </div>

      {totpSetup && (
        <div
          style={{
            marginTop: 20,
            paddingTop: 20,
            borderTop: '1px solid rgba(205,203,202,0.16)',
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))',
            gap: 24,
            alignItems: 'center'
          }}
        >
          {/* Left: High-Contrast Scannable QR Code */}
          <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 10 }}>
            <div
              style={{
                background: '#FFFFFF',
                padding: 12,
                borderRadius: 14,
                boxShadow: '0 12px 32px rgba(0,0,0,0.45)',
                display: 'inline-flex',
                alignItems: 'center',
                justifyContent: 'center',
                minWidth: 224,
                minHeight: 224
              }}
            >
              {qrDataUrl ? (
                <img
                  src={qrDataUrl}
                  alt={`Scan QR code in Authenticator app for ${totpSetup.accountEmail || user?.email}`}
                  width={200}
                  height={200}
                  style={{ display: 'block', borderRadius: 6 }}
                />
              ) : (
                <span className="font-mono" style={{ color: '#09090B', fontSize: 12 }}>Generating QR...</span>
              )}
            </div>
            <div className="font-mono" style={{ fontSize: '0.7rem', color: 'var(--chrome)', textAlign: 'center' }}>
              Scan with Google / Microsoft Authenticator or Authy
            </div>
          </div>

          {/* Right: Live Verification Form + 30s Window + Manual Fallback Key */}
          <form onSubmit={onEnable} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div>
              <div className="micro-eyebrow" style={{ marginBottom: 6 }}>STEP 1 • SCAN QR OR COPY KEY</div>
              <div
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  gap: 10,
                  padding: '10px 12px',
                  borderRadius: 10,
                  background: 'var(--card-inner)',
                  border: '1px solid var(--border)'
                }}
              >
                <code className="font-mono" style={{ fontSize: '0.8rem', color: 'var(--accent-crimson-text)', letterSpacing: '0.06em', wordBreak: 'break-all' }}>
                  {totpSetup.secret}
                </code>
                <button
                  type="button"
                  onClick={handleCopySecret}
                  className="btn btn-chrome"
                  style={{ padding: '6px 12px', fontSize: '0.72rem', flexShrink: 0 }}
                >
                  <IconCopy size={14} /> {copied ? 'Copied!' : 'Copy'}
                </button>
              </div>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginTop: 8, gap: 8, flexWrap: 'wrap' }}>
                <span className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)' }}>
                  Code rotates every 30s • <strong style={{ color: secondsLeft <= 6 ? '#fbbf24' : '#34d399' }}>{secondsLeft}s remaining</strong>
                </span>
                <button
                  type="button"
                  onClick={() => onSetup(true)}
                  style={{ fontSize: '0.72rem', color: 'var(--on-primary-container)', textDecoration: 'underline' }}
                >
                  Generate New Secret
                </button>
              </div>
              <div style={{ height: 4, borderRadius: 99, background: 'var(--track-bg)', marginTop: 6, overflow: 'hidden' }}>
                <div
                  style={{
                    height: '100%',
                    width: `${(secondsLeft / 30) * 100}%`,
                    background: secondsLeft <= 6 ? '#F59E0B' : '#22C55E',
                    transition: 'width 0.9s linear'
                  }}
                />
              </div>
            </div>

            {clockSkewSeconds > 45 && (
              <div
                style={{
                  padding: '10px 12px',
                  borderRadius: 10,
                  background: 'rgba(245,158,11,0.14)',
                  border: '1px solid rgba(245,158,11,0.45)',
                  color: '#FDE68A',
                  fontSize: '0.76rem',
                  lineHeight: 1.5
                }}
              >
                <strong>Clock Sync Notice:</strong> Your browser clock differs from the server by ~{clockSkewSeconds}s. TOTP codes require both your PC and phone to use automatic network time (NTP).
              </div>
            )}

            <div>
              <div className="micro-eyebrow" style={{ marginBottom: 6 }}>STEP 2 • ENTER 6-DIGIT CODE TO ACTIVATE</div>
              <div style={{ display: 'flex', gap: 10, flexWrap: 'wrap' }}>
                <input
                  className="input-dark font-mono"
                  inputMode="numeric"
                  autoComplete="one-time-code"
                  maxLength={6}
                  required
                  placeholder="000000"
                  style={{ maxWidth: 180, fontSize: '1.05rem', letterSpacing: '0.24em', textAlign: 'center' }}
                  value={totpVerifyCode}
                  onChange={(e) => setTotpVerifyCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
                />
                <button type="submit" className="btn btn-crimson" style={{ borderRadius: 10 }}>
                  <IconShield size={15} /> Verify &amp; Activate MFA
                </button>
              </div>
            </div>
          </form>
        </div>
      )}

      {showDisable && user?.twoFactorEnabled && (
        <form
          onSubmit={(e) => {
            e.preventDefault();
            onDisable(disableCode).then((ok) => {
              if (ok) {
                setDisableCode('');
                setShowDisable(false);
              }
            });
          }}
          style={{
            marginTop: 16,
            paddingTop: 16,
            borderTop: '1px solid var(--border)',
            display: 'flex',
            alignItems: 'center',
            gap: 10,
            flexWrap: 'wrap'
          }}
        >
          <span style={{ fontSize: '0.8rem', color: 'var(--chrome)' }}>Enter current 6-digit Authenticator code to disable 2FA:</span>
          <input
            className="input-dark font-mono"
            inputMode="numeric"
            maxLength={6}
            required
            placeholder="6-digit OTP"
            style={{ width: 150, textAlign: 'center', letterSpacing: '0.18em' }}
            value={disableCode}
            onChange={(e) => setDisableCode(e.target.value.replace(/\D/g, '').slice(0, 6))}
          />
          <button type="submit" className="btn btn-chrome" style={{ borderRadius: 10 }}>
            Confirm Disable
          </button>
        </form>
      )}

      {recoveryCodes.length > 0 && (
        <div
          style={{
            marginTop: 18,
            padding: 18,
            borderRadius: 12,
            background: 'var(--card-inner)',
            border: '1px solid rgba(34, 197, 94, 0.45)'
          }}
        >
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 10, marginBottom: 12 }}>
            <div>
              <div className="micro-eyebrow" style={{ marginBottom: 4 }}>SAVE THESE 8 ONE-TIME MFA RECOVERY BACKUP CODES</div>
              <p style={{ fontSize: '0.78rem', color: 'var(--chrome)' }}>
                Each code works once in place of your 6-digit Authenticator OTP if you lose your phone or encounter clock drift.
              </p>
            </div>
            <div style={{ display: 'flex', gap: 8 }}>
              <button
                type="button"
                className="btn btn-chrome"
                style={{ padding: '6px 12px', fontSize: '0.74rem' }}
                onClick={async () => {
                  try {
                    await navigator.clipboard.writeText(recoveryCodes.join('\n'));
                    setCopiedCodes(true);
                    setTimeout(() => setCopiedCodes(false), 2000);
                  } catch {
                    setCopiedCodes(false);
                  }
                }}
              >
                <IconCopy size={14} /> {copiedCodes ? 'Copied All!' : 'Copy All'}
              </button>
              <button
                type="button"
                className="btn btn-crimson"
                style={{ padding: '6px 12px', fontSize: '0.74rem' }}
                onClick={() => {
                  const blob = new Blob(
                    [`TerraMind MFA Recovery Backup Codes (${user?.email})\nKeep these secret. Each code can be used once.\n\n${recoveryCodes.join('\n')}\n`],
                    { type: 'text/plain;charset=utf-8;' }
                  );
                  const url = URL.createObjectURL(blob);
                  const a = document.createElement('a');
                  a.href = url;
                  a.download = `TerraMind-MFA-Recovery-${user?.email || 'account'}.txt`;
                  a.click();
                  URL.revokeObjectURL(url);
                }}
              >
                Download .txt
              </button>
            </div>
          </div>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(145px, 1fr))', gap: 8 }}>
            {recoveryCodes.map((code) => (
              <div
                key={code}
                className="font-mono"
                style={{
                  padding: '8px 10px',
                  borderRadius: 8,
                  background: 'var(--surface-container)',
                  border: '1px solid var(--border)',
                  textAlign: 'center',
                  fontSize: '0.8rem',
                  fontWeight: 600,
                  color: 'var(--text-strong)',
                  letterSpacing: '0.06em'
                }}
              >
                {code}
              </div>
            ))}
          </div>
        </div>
      )}

      {totpMessage && <div style={{ marginTop: 12, fontSize: '0.82rem', color: 'var(--accent-emerald-text)', fontWeight: 600 }}>{totpMessage}</div>}
      {totpError && (
        <div
          style={{
            marginTop: 12,
            padding: '10px 14px',
            borderRadius: 10,
            background: 'var(--crimson-soft)',
            border: '1px solid rgba(220,38,38,0.4)',
            color: 'var(--on-primary-container)',
            fontSize: '0.8rem'
          }}
        >
          {totpError}
        </div>
      )}
    </div>
  );
}

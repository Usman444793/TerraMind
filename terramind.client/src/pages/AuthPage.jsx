import { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { useTheme } from '../context/ThemeContext';
import { api } from '../services/api';
import { IconArrowRight, IconGoogle, IconLock, IconMeta, IconMicrosoft, IconMoon, IconShield, IconSun, TerraMindLogo } from '../components/Icons';

function evaluatePasswordStrength(pw) {
  let score = 0;
  if (pw.length >= 10) score++;
  if (/[A-Z]/.test(pw)) score++;
  if (/[a-z]/.test(pw)) score++;
  if (/\d/.test(pw)) score++;
  if (/[^a-zA-Z\d]/.test(pw)) score++;
  return score;
}

export function AuthPage({ mode = 'login', onSwitchMode, onSuccess, onBackHome }) {
  const { login, register } = useAuth();
  const { theme, toggleTheme } = useTheme();
  const [providers, setProviders] = useState({ google: { enabled: false }, meta: { enabled: false }, microsoft: { enabled: false } });
  const [form, setForm] = useState({
    fullName: '',
    email: '',
    password: '',
    totpCode: '',
    organization: '',
    contactPhone: ''
  });
  const [needsTotp, setNeedsTotp] = useState(false);
  const [showReset, setShowReset] = useState(false);
  const [resetEmail, setResetEmail] = useState('');
  const [resetToken, setResetToken] = useState('');
  const [resetNewPassword, setResetNewPassword] = useState('');
  const [resetStage, setResetStage] = useState('request');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState('');
  const [infoNotice, setInfoNotice] = useState('');

  useEffect(() => {
    api.getProviders().then(setProviders).catch(() => {});
  }, []);

  const isRegister = mode === 'register';
  const pwScore = evaluatePasswordStrength(form.password);
  const showDemoLogin = Boolean(import.meta.env.DEV || import.meta.env.MODE === 'test');

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError('');
    setInfoNotice('');
    setSubmitting(true);
    try {
      if (isRegister) {
        await register({
          fullName: form.fullName,
          email: form.email,
          password: form.password,
          organization: form.organization,
          contactPhone: form.contactPhone
        });
      } else {
        await login(form.email, form.password, form.totpCode || null);
      }
      onSuccess();
    } catch (err) {
      if (err.code === 'TwoFactorRequired') {
        setNeedsTotp(true);
        setInfoNotice('Two-Factor Authentication is enabled on this account. Enter your 6-digit Authenticator code below.');
      } else {
        setError(err.message || 'Authentication failed.');
      }
    } finally {
      setSubmitting(false);
    }
  };

  const handleExternalOAuth = (provider) => {
    setError('');
    const cfg = providers[provider];
    const providerLabels = { google: 'Google', meta: 'Meta (Facebook)', microsoft: 'Microsoft (Entra ID / Account)' };
    if (cfg?.enabled) {
      window.location.href = `/api/v1/auth/external/${provider}?returnUrl=/dashboard`;
    } else {
      setInfoNotice(
        `${providerLabels[provider] || provider} OAuth 2.0 endpoint is wired at /api/v1/auth/external/${provider}. Add ClientId & ClientSecret in appsettings.json or .env to enable live redirect, or sign in with Local JWT below.`
      );
    }
  };

  const handlePasswordResetRequest = async (e) => {
    e.preventDefault();
    setError('');
    setInfoNotice('');
    setSubmitting(true);
    try {
      const res = await api.requestPasswordReset(resetEmail);
      setResetStage('confirm');
      if (res.devResetToken) {
        setResetToken(res.devResetToken);
        setInfoNotice(`Reset token generated (Dev/Local mode): ${res.devResetToken} — valid for 15 minutes.`);
      } else {
        setInfoNotice(res.message || 'Password reset token issued. Enter your token and new password below.');
      }
    } catch (err) {
      setError(err.message || 'Could not request password reset.');
    } finally {
      setSubmitting(false);
    }
  };

  const handlePasswordResetConfirm = async (e) => {
    e.preventDefault();
    setError('');
    setInfoNotice('');
    setSubmitting(true);
    try {
      const res = await api.confirmPasswordReset({
        email: resetEmail,
        resetToken,
        newPassword: resetNewPassword
      });
      setInfoNotice(res.message || 'Password updated! Sign in with your new password.');
      setForm((f) => ({ ...f, email: resetEmail, password: '' }));
      setShowReset(false);
      setResetStage('request');
      setResetToken('');
      setResetNewPassword('');
    } catch (err) {
      setError(err.message || 'Password reset failed.');
    } finally {
      setSubmitting(false);
    }
  };

  const fillDemoAgronomist = () => {
    onSwitchMode('login');
    setForm((f) => ({
      ...f,
      email: 'agronomist@terramind.ai',
      password: 'TerraMind@2026!'
    }));
    setError('');
    setInfoNotice('Demo Lead Agronomist credentials filled. Click Sign In to launch the workbench.');
  };

  return (
    <div
      style={{
        minHeight: '100vh',
        display: 'flex',
        flexDirection: 'column',
        background: 'radial-gradient(circle at 20% 10%, rgba(4,120,87,0.16), transparent 45%), var(--surface)',
        color: 'var(--platinum)'
      }}
    >
      {/* Top Gateway Navbar */}
      <header className="portal-header">
        <div
          className="container"
          style={{ height: 68, display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 12 }}
        >
          <button
            type="button"
            onClick={onBackHome}
            style={{ display: 'inline-flex', alignItems: 'center', gap: 10 }}
          >
            <TerraMindLogo size={34} />
            <div style={{ textAlign: 'left' }}>
              <div className="font-display" style={{ fontWeight: 800, fontSize: '1.05rem', letterSpacing: '0.1em', color: 'var(--text-strong)' }}>
                TERRAMIND
              </div>
              <div className="font-mono" style={{ fontSize: '0.6rem', color: 'var(--muted)', letterSpacing: '0.12em' }}>
                ZERO-TRUST GATEWAY
              </div>
            </div>
          </button>

          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <button
              type="button"
              onClick={onBackHome}
              className="btn btn-chrome"
              style={{ height: 34, padding: '0 14px', fontSize: '0.78rem' }}
            >
              Back to Home
            </button>
            <button
              type="button"
              onClick={toggleTheme}
              aria-label={`Switch to ${theme === 'dark' ? 'light' : 'dark'} mode`}
              className="portal-icon-btn"
            >
              {theme === 'dark' ? <IconSun size={15} /> : <IconMoon size={15} />}
            </button>
          </div>
        </div>
      </header>

      {/* Main Centered 2-Column Split Bento Gateway */}
      <main style={{ flex: 1, display: 'flex', alignItems: 'center', padding: '36px 20px' }}>
        <div className="container" style={{ maxWidth: 1120 }}>
          <div className="auth-split-grid">
            {/* Left Orbital Soil Orb Showcase Panel */}
            <div
              className="glass-panel-crimson"
              style={{
                padding: '36px 34px',
                display: 'flex',
                flexDirection: 'column',
                justifyContent: 'space-between',
                gap: 28,
                position: 'relative',
                overflow: 'hidden'
              }}
            >
              <div>
                <div className="micro-eyebrow" style={{ marginBottom: 14 }}>ZERO-TRUST IDENTITY GATEWAY</div>
                <h1 className="font-display" style={{ fontSize: 'clamp(1.9rem, 3vw, 2.45rem)', fontWeight: 800, lineHeight: 1.12, color: 'var(--text-strong)', marginBottom: 14 }}>
                  Your farm records, <span style={{ color: 'var(--secondary)' }}>safe in one place.</span>
                </h1>
                <p style={{ color: 'var(--chrome)', fontSize: '0.9rem', lineHeight: 1.7, maxWidth: 460 }}>
                  Every session is guarded with HMAC-SHA512 JWTs, rotating HttpOnly refresh tokens with replay-attack
                  family revocation, QR TOTP MFA, PBKDF2-SHA512 hashing, and AES-256-GCM at-rest encryption.
                </p>
              </div>

              <div style={{ display: 'flex', justifyContent: 'center', margin: '4px 0' }}>
                <div className="spatial-orb-ring" style={{ maxWidth: 230 }}>
                  <div className="spatial-orb-inner">
                    <img
                      src="/images/hero-soil-orb.jpg"
                      alt="TerraMind Encrypted Soil Intelligence Orb"
                      style={{ width: '100%', height: '100%', objectFit: 'cover', display: 'block' }}
                    />
                  </div>
                </div>
              </div>

              <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
                <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                  <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: '12px 14px' }}>
                    <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>ENCRYPTION</div>
                    <div className="font-display" style={{ fontWeight: 800, fontSize: '1.05rem', color: 'var(--accent-emerald-text)' }}>AES-256-GCM</div>
                  </div>
                  <div style={{ background: 'var(--card-inner)', border: '1px solid var(--border)', borderRadius: 12, padding: '12px 14px' }}>
                    <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)' }}>DATA ISOLATION</div>
                    <div className="font-display" style={{ fontWeight: 800, fontSize: '1.05rem', color: 'var(--text-strong)' }}>Per-User Tenant</div>
                  </div>
                </div>

                <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 10, fontSize: '0.82rem', color: 'var(--chrome)' }}>
                    <IconShield size={16} /> Google, Microsoft &amp; Meta OAuth 2.0 + Local Enterprise JWT
                  </div>
                  <div style={{ display: 'flex', alignItems: 'center', gap: 10, fontSize: '0.82rem', color: 'var(--chrome)' }}>
                    <IconLock size={16} /> Rate-Limited Anti-DoS &amp; Brute-Force Account Lockout
                  </div>
                </div>
              </div>
            </div>

            {/* Right Auth Form Panel */}
            <div className="glass-panel" style={{ padding: '34px 32px', display: 'flex', flexDirection: 'column', justifyContent: 'center' }}>
              {/* Rounded-Full Segmented Toggle */}
              <div style={{ display: 'flex', gap: 6, background: 'var(--card-inner)', padding: 5, borderRadius: 9999, marginBottom: 22, border: '1px solid var(--border)' }}>
                <button
                  type="button"
                  onClick={() => { onSwitchMode('login'); setError(''); setInfoNotice(''); }}
                  style={{
                    flex: 1,
                    padding: '9px 14px',
                    borderRadius: 9999,
                    fontWeight: 600,
                    fontSize: '0.85rem',
                    background: !isRegister ? 'var(--primary)' : 'transparent',
                    color: !isRegister ? '#fff' : 'var(--chrome)'
                  }}
                >
                  Sign In
                </button>
                <button
                  type="button"
                  onClick={() => { onSwitchMode('register'); setError(''); setInfoNotice(''); }}
                  style={{
                    flex: 1,
                    padding: '9px 14px',
                    borderRadius: 9999,
                    fontWeight: 600,
                    fontSize: '0.85rem',
                    background: isRegister ? 'var(--primary)' : 'transparent',
                    color: isRegister ? '#fff' : 'var(--chrome)'
                  }}
                >
                  Create Account
                </button>
              </div>

              <h2 className="font-display" style={{ fontSize: '1.55rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 6 }}>
                {isRegister ? 'Register Agronomist Account' : 'Welcome Back'}
              </h2>
              <p style={{ fontSize: '0.84rem', color: 'var(--muted)', marginBottom: 20 }}>
                {isRegister
                  ? 'Provision encrypted workspace access to TerraMind ML, pgvector & Gemini MCP.'
                  : 'Authenticate to access protected soil laboratory analytics.'}
              </p>

              {/* External OAuth Providers: Google, Microsoft & Meta */}
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: 8, marginBottom: 18 }}>
                <button
                  type="button"
                  className="btn btn-chrome"
                  style={{ borderRadius: 12, padding: '10px 10px', fontSize: '0.78rem' }}
                  onClick={() => handleExternalOAuth('google')}
                >
                  <IconGoogle size={15} /> Google
                </button>
                <button
                  type="button"
                  className="btn btn-chrome"
                  style={{ borderRadius: 12, padding: '10px 10px', fontSize: '0.78rem' }}
                  onClick={() => handleExternalOAuth('microsoft')}
                >
                  <IconMicrosoft size={15} /> Microsoft
                </button>
                <button
                  type="button"
                  className="btn btn-chrome"
                  style={{ borderRadius: 12, padding: '10px 10px', fontSize: '0.78rem' }}
                  onClick={() => handleExternalOAuth('meta')}
                >
                  <IconMeta size={15} /> Meta
                </button>
              </div>

              <div style={{ display: 'flex', alignItems: 'center', gap: 12, marginBottom: 18, color: 'var(--muted)', fontSize: '0.72rem' }}>
                <div style={{ flex: 1, height: 1, background: 'var(--border)' }} />
                <span>OR CONTINUE WITH CREDENTIALS</span>
                <div style={{ flex: 1, height: 1, background: 'var(--border)' }} />
              </div>

              {error && (
                <div style={{ padding: '10px 14px', borderRadius: 12, background: 'rgba(220,38,38,0.12)', border: '1px solid rgba(220,38,38,0.38)', color: 'var(--accent-crimson-text)', fontSize: '0.82rem', marginBottom: 16 }}>
                  {error}
                </div>
              )}

              {infoNotice && (
                <div style={{ padding: '10px 14px', borderRadius: 12, background: 'rgba(4,120,87,0.12)', border: '1px solid rgba(52,211,153,0.35)', color: 'var(--accent-emerald-text)', fontSize: '0.8rem', marginBottom: 16 }}>
                  {infoNotice}
                </div>
              )}

              <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
                {isRegister && (
                  <div>
                    <label className="field-label">Full Name</label>
                    <input
                      className="input-dark"
                      required
                      minLength={2}
                      placeholder="Dr. Amna Rehman"
                      value={form.fullName}
                      onChange={(e) => setForm({ ...form, fullName: e.target.value })}
                    />
                  </div>
                )}

                <div>
                  <label className="field-label">Work Email</label>
                  <input
                    type="email"
                    className="input-dark"
                    required
                    placeholder="name@organization.com"
                    value={form.email}
                    onChange={(e) => setForm({ ...form, email: e.target.value })}
                  />
                </div>

                <div>
                  <label className="field-label">Password</label>
                  <input
                    type="password"
                    className="input-dark"
                    required
                    minLength={isRegister ? 10 : 6}
                    placeholder="Min 10 chars, upper, lower, number, symbol"
                    value={form.password}
                    onChange={(e) => setForm({ ...form, password: e.target.value })}
                  />
                  {isRegister && form.password && (
                    <div style={{ marginTop: 8 }}>
                      <div style={{ display: 'grid', gridTemplateColumns: 'repeat(5, 1fr)', gap: 4 }}>
                        {[1, 2, 3, 4, 5].map((lvl) => (
                          <div
                            key={lvl}
                            style={{
                              height: 4,
                              borderRadius: 4,
                              background:
                                pwScore >= lvl
                                  ? pwScore >= 4
                                    ? '#10B981'
                                    : pwScore >= 3
                                      ? '#F59E0B'
                                      : '#DC2626'
                                  : 'var(--surface-container-highest)'
                            }}
                          />
                        ))}
                      </div>
                      <div className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)', marginTop: 4 }}>
                        Entropy Score: {pwScore}/5 {pwScore === 5 ? '(Enterprise Strong)' : '(Needs upper, lower, digit, symbol, 10+ chars)'}
                      </div>
                    </div>
                  )}
                </div>

                {!isRegister && needsTotp && (
                  <div>
                    <label className="field-label">6-Digit Authenticator OTP or 1-Time Recovery Code</label>
                    <input
                      className="input-dark font-mono"
                      required
                      maxLength={24}
                      placeholder="123456 or TM-XXXX-XXXX"
                      value={form.totpCode}
                      onChange={(e) => setForm({ ...form, totpCode: e.target.value })}
                    />
                  </div>
                )}

                {!isRegister && !showReset && (
                  <div style={{ display: 'flex', justifyContent: 'flex-end' }}>
                    <button
                      type="button"
                      onClick={() => {
                        setShowReset(true);
                        setResetEmail(form.email);
                        setError('');
                        setInfoNotice('');
                      }}
                      style={{ fontSize: '0.76rem', color: 'var(--accent-emerald-text)', textDecoration: 'underline' }}
                    >
                      Forgot password? Reset securely
                    </button>
                  </div>
                )}

                {isRegister && (
                  <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 10 }}>
                    <div>
                      <label className="field-label">Lab / Organization</label>
                      <input
                        className="input-dark"
                        placeholder="Soil Fertility Lab"
                        value={form.organization}
                        onChange={(e) => setForm({ ...form, organization: e.target.value })}
                      />
                    </div>
                    <div>
                      <label className="field-label">Phone (AES-256 Encrypted)</label>
                      <input
                        className="input-dark"
                        placeholder="+92-300-..."
                        value={form.contactPhone}
                        onChange={(e) => setForm({ ...form, contactPhone: e.target.value })}
                      />
                    </div>
                  </div>
                )}

                <button
                  type="submit"
                  disabled={submitting}
                  className="btn btn-crimson"
                  style={{ width: '100%', marginTop: 8, padding: '13px 20px' }}
                >
                  {submitting ? 'Authenticating...' : isRegister ? 'Provision Secure Account' : 'Sign In Securely'}
                  <IconArrowRight />
                </button>
              </form>

              {showReset && (
                <div style={{ marginTop: 18, padding: 16, borderRadius: 12, background: 'var(--card-inner)', border: '1px solid var(--border)' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 10 }}>
                    <span className="micro-eyebrow">SECURE PASSWORD RESET</span>
                    <button type="button" onClick={() => setShowReset(false)} style={{ fontSize: '0.74rem', color: 'var(--muted)' }}>
                      Close
                    </button>
                  </div>
                  {resetStage === 'request' ? (
                    <form onSubmit={handlePasswordResetRequest} style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                      <input
                        type="email"
                        required
                        className="input-dark"
                        placeholder="Enter your account email"
                        value={resetEmail}
                        onChange={(e) => setResetEmail(e.target.value)}
                      />
                      <button type="submit" disabled={submitting} className="btn btn-crimson" style={{ borderRadius: 10 }}>
                        {submitting ? 'Issuing Token...' : 'Request 15-Min Reset Token'}
                      </button>
                    </form>
                  ) : (
                    <form onSubmit={handlePasswordResetConfirm} style={{ display: 'flex', flexDirection: 'column', gap: 10 }}>
                      <input
                        type="text"
                        required
                        className="input-dark font-mono"
                        placeholder="Reset Token (TMR-...)"
                        value={resetToken}
                        onChange={(e) => setResetToken(e.target.value)}
                      />
                      <input
                        type="password"
                        required
                        minLength={10}
                        className="input-dark"
                        placeholder="New strong password (10+ chars, upper/lower/digit/symbol)"
                        value={resetNewPassword}
                        onChange={(e) => setResetNewPassword(e.target.value)}
                      />
                      <button type="submit" disabled={submitting} className="btn btn-crimson" style={{ borderRadius: 10 }}>
                        {submitting ? 'Updating Password...' : 'Confirm Password Reset'}
                      </button>
                    </form>
                  )}
                </div>
              )}

              {showDemoLogin && (
                <div style={{ marginTop: 18, paddingTop: 16, borderTop: '1px solid var(--border)', display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 10 }}>
                  <span style={{ fontSize: '0.76rem', color: 'var(--muted)' }}>Local Dev / Test Sandbox?</span>
                  <button
                    type="button"
                    onClick={fillDemoAgronomist}
                    className="font-mono"
                    style={{ fontSize: '0.74rem', color: 'var(--accent-emerald-text)', fontWeight: 600 }}
                  >
                    Fill Demo Agronomist →
                  </button>
                </div>
              )}
            </div>
          </div>
        </div>
      </main>
    </div>
  );
}

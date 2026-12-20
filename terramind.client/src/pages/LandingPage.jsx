import { useEffect, useState } from 'react';
import { api } from '../services/api';
import { useTheme } from '../context/ThemeContext';
import { IconArrowRight, IconCamera, IconMoon, IconSun, TerraMindLogo } from '../components/Icons';

export function LandingPage({ onNavigate, onNavigateAuth, onOpenDashboard, isAuthenticated }) {
  const { theme, toggleTheme } = useTheme();
  const [benchmarks, setBenchmarks] = useState(null);

  useEffect(() => {
    let active = true;
    api
      .getBenchmarks()
      .then((data) => {
        if (active) setBenchmarks(data);
      })
      .catch(() => {
        if (active) setBenchmarks(null);
      });
    return () => {
      active = false;
    };
  }, []);

  const navigateTo = (route, initialTab = null) => {
    if (typeof onNavigate === 'function') {
      onNavigate(route, initialTab);
      return;
    }
    if (route === 'dashboard' && typeof onOpenDashboard === 'function') {
      onOpenDashboard(initialTab);
      return;
    }
    if ((route === 'login' || route === 'register') && typeof onNavigateAuth === 'function') {
      onNavigateAuth(route);
    }
  };

  const goPortal = (initialTab = null) => {
    if (isAuthenticated) {
      navigateTo('dashboard', initialTab);
    } else {
      navigateTo('login', initialTab);
    }
  };

  const topCropBench = benchmarks?.crop_benchmarks?.[0];
  const topFertBench = benchmarks?.fertility_benchmarks?.[0];

  return (
    <div style={{ minHeight: '100vh', display: 'flex', flexDirection: 'column', background: 'var(--obsidian)', color: 'var(--platinum)' }}>
      {/* Minimal Luxury Obsidian Navigation */}
      <header className="nav-bar">
        <div
          className="container"
          style={{ height: 74, display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 16 }}
        >
          <a href="#top" style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
            <TerraMindLogo size={36} />
            <div>
              <div className="font-display" style={{ fontWeight: 800, fontSize: '1.15rem', letterSpacing: '0.12em', color: 'var(--text-strong)' }}>
                TERRAMIND
              </div>
              <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)', letterSpacing: '0.14em' }}>
                SOIL INTELLIGENCE OS
              </div>
            </div>
          </a>

          <nav
            aria-label="Main navigation"
            style={{
              display: 'flex',
              alignItems: 'center',
              gap: 28,
              fontSize: '0.78rem',
              letterSpacing: '0.12em',
              textTransform: 'uppercase',
              color: 'var(--chrome)',
              flexWrap: 'wrap'
            }}
          >
            <a href="#how-it-works" style={{ opacity: 0.85 }}>How It Works</a>
            <a href="#crop-profits" style={{ opacity: 0.85 }}>Crop Profits</a>
            <a href="#farmer-tools" style={{ opacity: 0.85 }}>Farmer Tools</a>
            <a href="#community" style={{ opacity: 0.85 }}>Research</a>
          </nav>

          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <button
              type="button"
              onClick={toggleTheme}
              aria-label={`Switch to ${theme === 'dark' ? 'light' : 'dark'} mode`}
              title={`Switch to ${theme === 'dark' ? 'light' : 'dark'} mode`}
              className="btn btn-chrome"
              style={{ padding: '8px 11px' }}
            >
              {theme === 'dark' ? <IconSun size={16} /> : <IconMoon size={16} />}
            </button>
            {isAuthenticated ? (
              <button type="button" className="btn btn-crimson" onClick={() => navigateTo('dashboard')}>
                Open Workbench <IconArrowRight />
              </button>
            ) : (
              <>
                <button type="button" className="btn btn-ghost" onClick={() => navigateTo('login')}>
                  Sign In
                </button>
                <button type="button" className="btn btn-crimson" onClick={() => navigateTo('register')}>
                  Get Early Access <IconArrowRight />
                </button>
              </>
            )}
          </div>
        </div>
      </header>

      <main id="top" style={{ flex: 1 }}>
        {/* Restored Full-Bleed Obsidian + Crimson Editorial Hero */}
        <section className="hero-section" aria-label="Hero">
          <div className="hero-bg-image" />
          <div className="hero-bg-vignette" />
          <div className="container" style={{ position: 'relative', zIndex: 2 }}>
            <div style={{ maxWidth: 680 }}>
              <div className="micro-eyebrow" style={{ marginBottom: 20 }}>
                PRECISION AGRONOMY • EXPLAINABLE ML • GEMINI + MCP
              </div>
              <h1 className="hero-headline" style={{ marginBottom: 22 }}>
                THE NEXT <br />
                <span className="accent">SOIL</span> <br />
                INTELLIGENCE
              </h1>
              <p style={{ color: 'var(--chrome)', fontSize: '1.05rem', maxWidth: 560, marginBottom: 34, lineHeight: 1.75 }}>
                Enterprise-grade soil fertility classification, Top-3 crop recommendation, real-time SHAP attribution,
                128-dimensional PostgreSQL <code className="font-mono" style={{ color: '#ff6b6a' }}>pgvector</code> similarity search,
                and Google Gemini grounded via Agronomy MCP tools — built in plain English &amp; اردو.
              </p>

              <div style={{ display: 'flex', alignItems: 'center', gap: 16, flexWrap: 'wrap', marginBottom: 52 }}>
                <button
                  type="button"
                  className="btn btn-crimson"
                  style={{ padding: '14px 28px', fontSize: '0.92rem' }}
                  onClick={() => goPortal('workbench')}
                >
                  {isAuthenticated ? 'Launch Soil Workbench' : 'Launch Enterprise Portal'} <IconArrowRight />
                </button>
                <button
                  type="button"
                  className="btn btn-chrome"
                  style={{ padding: '14px 26px', fontSize: '0.92rem' }}
                  onClick={() => goPortal('vision')}
                >
                  <IconCamera size={17} />
                  <span>Check with a Photo</span>
                </button>
              </div>

              {/* Live Hero Telemetry Bar */}
              <div
                style={{
                  display: 'grid',
                  gridTemplateColumns: 'repeat(auto-fit, minmax(125px, 1fr))',
                  gap: 18,
                  paddingTop: 26,
                  borderTop: '1px solid rgba(205,203,202,0.14)'
                }}
              >
                <div>
                  <div className="font-display" style={{ fontSize: '1.75rem', fontWeight: 800, color: '#fff' }}>
                    {topCropBench ? `${(topCropBench.test_top3_accuracy * 100).toFixed(1)}%` : '269,656'}
                  </div>
                  <div className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)', letterSpacing: '0.08em' }}>
                    {topCropBench ? 'TOP-3 CROP BENCH' : 'GLOBAL LAB PROFILES'}
                  </div>
                </div>
                <div>
                  <div className="font-display" style={{ fontSize: '1.75rem', fontWeight: 800, color: '#ff514f' }}>
                    {topFertBench ? `${(topFertBench.test_f1_macro * 100).toFixed(1)}%` : '156'}
                  </div>
                  <div className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)', letterSpacing: '0.08em' }}>
                    {topFertBench ? 'FERTILITY F1-MACRO' : 'COUNTRIES (WOSIS)'}
                  </div>
                </div>
                <div>
                  <div className="font-display" style={{ fontSize: '1.75rem', fontWeight: 800, color: '#fff' }}>
                    128D
                  </div>
                  <div className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)', letterSpacing: '0.08em' }}>
                    PGVECTOR HNSW
                  </div>
                </div>
                <div>
                  <div className="font-display" style={{ fontSize: '1.75rem', fontWeight: 800, color: '#fff' }}>
                    AES-256
                  </div>
                  <div className="font-mono" style={{ fontSize: '0.68rem', color: 'var(--muted)', letterSpacing: '0.08em' }}>
                    GCM AT-REST VAULT
                  </div>
                </div>
              </div>
            </div>
          </div>
        </section>

        {/* Warm Band: 3 Simple Steps for Farmers & Agronomists */}
        <section
          id="how-it-works"
          style={{
            background: 'var(--surface-warm)',
            padding: '64px 0',
            borderTop: '1px solid var(--border)',
            borderBottom: '1px solid var(--border)'
          }}
        >
          <div className="container" style={{ display: 'flex', flexDirection: 'column', gap: 32 }}>
            <div style={{ maxWidth: 680 }}>
              <div className="micro-eyebrow" style={{ marginBottom: 10 }}>SIMPLE FIELD WORKFLOW</div>
              <h2 className="font-display" style={{ fontSize: 'clamp(24px, 3vw, 32px)', lineHeight: 1.25, fontWeight: 800, color: 'var(--text-strong)' }}>
                How TerraMind helps your farm in three steps
              </h2>
              <p style={{ fontSize: 15, color: 'var(--chrome)', marginTop: 8 }}>
                Built for both laboratory scientists and everyday farmers—clear numbers, transparent chemistry, and plain English or Urdu action plans.
              </p>
            </div>

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 32 }}>
              {[
                {
                  step: '1',
                  title: 'Share your soil numbers or photo',
                  body: 'Type in basic readings from a local soil test (or optional SAR/ESP/CEC lab data), or snap a clear picture of your topsoil and leaves.'
                },
                {
                  step: '2',
                  title: 'Compare crops & expected profit',
                  body: 'See your top three crops ranked by soil suitability and full cost-accounted harvest income in PKR or USD with risk scenarios.'
                },
                {
                  step: '3',
                  title: 'Follow a simple fertilizer guide',
                  body: 'Get exact Urea, DAP, MOP, and lime/gypsum amounts per hectare, plus a printable English & Urdu PDF report.'
                }
              ].map((s) => (
                <div key={s.step} className="glass-panel" style={{ padding: 24, display: 'flex', flexDirection: 'column', gap: 10 }}>
                  <span
                    className="font-display"
                    style={{
                      width: 40,
                      height: 40,
                      borderRadius: '9999px',
                      background: 'var(--crimson)',
                      color: '#fff',
                      display: 'inline-flex',
                      alignItems: 'center',
                      justifyContent: 'center',
                      fontSize: 18,
                      fontWeight: 700
                    }}
                  >
                    {s.step}
                  </span>
                  <h3 className="font-display" style={{ fontSize: 18, fontWeight: 700, color: 'var(--text-strong)' }}>
                    {s.title}
                  </h3>
                  <p style={{ fontSize: 14, color: 'var(--chrome)', lineHeight: 1.6 }}>{s.body}</p>
                </div>
              ))}
            </div>
          </div>
        </section>

        {/* Regional Crop & Profit Showcase */}
        <section id="crop-profits" style={{ background: 'var(--surface)', padding: '64px 0' }}>
          <div className="container" style={{ display: 'flex', flexDirection: 'column', gap: 24 }}>
            <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'flex-end', justifyContent: 'space-between', gap: 16 }}>
              <div>
                <div className="micro-eyebrow" style={{ marginBottom: 8 }}>GLOBAL SOIL + LIVE NASA TELEMETRY</div>
                <h2 className="font-display" style={{ fontSize: 'clamp(24px, 3vw, 32px)', fontWeight: 800, color: 'var(--text-strong)' }}>
                  See what thrives on farms like yours
                </h2>
                <p style={{ fontSize: 14, color: 'var(--chrome)', marginTop: 4 }}>
                  Grounded in 269,656 real global soil profiles (ISRIC WoSIS 156 countries, USDA SSURGO, EU LUCAS) and live NASA POWER weather.
                </p>
              </div>
              <button
                type="button"
                onClick={() => goPortal('pgvector')}
                style={{ fontSize: 13, fontWeight: 600, color: 'var(--on-primary-container)', display: 'inline-flex', alignItems: 'center', gap: 4 }}
              >
                <span>Explore similar farms nearby</span>
                <IconArrowRight size={16} />
              </button>
            </div>

            <div style={{ background: 'var(--surface-container)', border: '1px solid var(--border)', borderRadius: 12, overflowX: 'auto' }}>
              <table className="tm-table">
                <thead>
                  <tr>
                    <th>Crop</th>
                    <th>Best Soil Type</th>
                    <th>Reference Net Profit / ha</th>
                    <th>Match Rating</th>
                  </tr>
                </thead>
                <tbody>
                  <tr>
                    <td style={{ fontWeight: 600 }}>Maize (Corn)</td>
                    <td style={{ color: 'var(--chrome)' }}>Irrigated Loam</td>
                    <td className="font-mono">PKR 142,000</td>
                    <td><span className="pill pill-emerald">Top Choice (Ref)</span></td>
                  </tr>
                  <tr>
                    <td style={{ fontWeight: 600 }}>Wheat</td>
                    <td style={{ color: 'var(--chrome)' }}>Balanced Clay Loam</td>
                    <td className="font-mono">PKR 118,500</td>
                    <td><span className="pill pill-emerald">Strong Match</span></td>
                  </tr>
                  <tr>
                    <td style={{ fontWeight: 600 }}>Chickpea</td>
                    <td style={{ color: 'var(--chrome)' }}>Dry / Low-Water Soil</td>
                    <td className="font-mono">PKR 96,400</td>
                    <td><span className="pill pill-amber">Good Backup</span></td>
                  </tr>
                </tbody>
              </table>
            </div>
          </div>
        </section>

        {/* Farmer Tools Band */}
        <section
          id="farmer-tools"
          style={{ background: 'var(--surface-warm)', padding: '64px 0', borderTop: '1px solid var(--border)' }}
        >
          <div
            className="container"
            style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 24 }}
          >
            {[
              {
                title: 'Voice & Urdu Guides',
                sub: 'Easy to read or listen',
                body: 'Listen to your soil results read aloud or download a clear Urdu and English PDF for your family or farm team.'
              },
              {
                title: 'Local Weather Included',
                sub: 'Automatic rainfall & heat check',
                body: 'Every recommendation checks live NASA POWER solar radiation, root-zone soil moisture, rainfall, and temperature in your area.'
              },
              {
                title: 'Upload Lab Spreadsheets',
                sub: 'For cooperatives & advisors',
                body: 'Checking many plots at once? Upload a lab CSV spreadsheet, preview row-level validation, and generate reports for every field.'
              }
            ].map((card) => (
              <article
                key={card.title}
                style={{
                  background: 'var(--surface-container-low)',
                  border: '1px solid var(--border)',
                  borderRadius: 12,
                  padding: 24,
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 8
                }}
              >
                <h3 className="font-display" style={{ fontSize: 18, fontWeight: 700, color: 'var(--text-strong)' }}>{card.title}</h3>
                <p style={{ fontSize: 12, color: 'var(--chrome)' }}>{card.sub}</p>
                <p style={{ fontSize: 14, color: 'var(--chrome)', marginTop: 4 }}>{card.body}</p>
              </article>
            ))}
          </div>
        </section>
      </main>

      {/* Research Squad & Website Footer */}
      <footer id="community" style={{ background: 'var(--surface-warm)', borderTop: '1px solid var(--border)', padding: '44px 0 32px' }}>
        <div className="container">
          <div
            className="glass-panel-crimson"
            style={{
              padding: 32,
              marginBottom: 24,
              display: 'flex',
              flexWrap: 'wrap',
              alignItems: 'center',
              justifyContent: 'space-between',
              gap: 20
            }}
          >
            <div>
              <div className="micro-eyebrow" style={{ marginBottom: 8 }}>RESEARCH COLLABORATION • GROUP NO. 7</div>
              <div className="font-display" style={{ fontSize: '1.45rem', fontWeight: 800, color: 'var(--text-strong)', marginBottom: 6 }}>
                TerraMind — Soil Fertility &amp; Crop Recommendation Initiative
              </div>
              <p style={{ fontSize: 13, color: 'var(--chrome)', maxWidth: 780, lineHeight: 1.65 }}>
                Created by Group No. 7: Amna Rehman (Leader) · Hadia Imran · Maham Munir · Sibgha Mushtaq · M. Talal · Tayyaba · Samra Khalid · M. Haris · Momina Imran · M. Usman Amjad
              </p>
            </div>
            <button type="button" onClick={() => goPortal('workbench')} className="btn btn-crimson">
              {isAuthenticated ? 'Open Farmer Portal' : 'Enter TerraMind Lab'} <IconArrowRight />
            </button>
          </div>

          <div style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 12, fontSize: 12, color: 'var(--muted)' }}>
            <span>© {new Date().getFullYear()} TerraMind Global Soil Intelligence. ASP.NET Core + PostgreSQL pgvector + FastAPI + Gemini MCP.</span>
            <span className="font-mono">TM-AGRO-2.0.0 · GROUP 7</span>
          </div>
        </div>
      </footer>
    </div>
  );
}

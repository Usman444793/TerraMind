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
      {/* Futuristic Emerald + Obsidian Floating Pill Navigation */}
      <header className="nav-bar">
        <div
          className="container"
          style={{ height: 74, display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 16 }}
        >
          <a href="#top" style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
            <TerraMindLogo size={36} />
            <div>
              <div className="font-display" style={{ fontWeight: 800, fontSize: '1.12rem', letterSpacing: '0.1em', color: 'var(--text-strong)' }}>
                TERRAMIND
              </div>
              <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)', letterSpacing: '0.14em' }}>
                GLOBAL SOIL INTELLIGENCE OS
              </div>
            </div>
          </a>

          <nav
            aria-label="Main navigation"
            className="portal-pill-nav portal-desktop-nav"
          >
            <a href="#how-it-works" className="portal-pill-tab">How It Works</a>
            <a href="#crop-profits" className="portal-pill-tab">Crop Profits</a>
            <a href="#farmer-tools" className="portal-pill-tab">Farmer Tools</a>
            <a href="#community" className="portal-pill-tab">Research</a>
          </nav>

          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
            <button
              type="button"
              onClick={toggleTheme}
              aria-label={`Switch to ${theme === 'dark' ? 'light' : 'dark'} mode`}
              title={`Switch to ${theme === 'dark' ? 'light' : 'dark'} mode`}
              className="portal-icon-btn"
            >
              {theme === 'dark' ? <IconSun size={15} /> : <IconMoon size={15} />}
            </button>
            {isAuthenticated ? (
              <button type="button" className="btn btn-crimson" style={{ height: 36, padding: '0 18px', fontSize: '0.82rem' }} onClick={() => navigateTo('dashboard')}>
                Open Workbench <IconArrowRight />
              </button>
            ) : (
              <>
                <button type="button" className="btn btn-ghost" style={{ height: 36, padding: '0 14px', fontSize: '0.82rem' }} onClick={() => navigateTo('login')}>
                  Sign In
                </button>
                <button type="button" className="btn btn-crimson" style={{ height: 36, padding: '0 18px', fontSize: '0.82rem' }} onClick={() => navigateTo('register')}>
                  Get Early Access <IconArrowRight />
                </button>
              </>
            )}
          </div>
        </div>
      </header>

      <main id="top" style={{ flex: 1 }}>
        {/* 3-Column Atmospheric Spatial Emerald + Obsidian Hero */}
        <section className="spatial-hero" aria-label="Hero">
          <div className="container" style={{ position: 'relative', zIndex: 2 }}>
            <div className="spatial-hero-grid">
              {/* Left Column: Headline & Primary Farmer Actions */}
              <div className="spatial-col-left">
                <div className="micro-eyebrow" style={{ marginBottom: 18 }}>
                  PRECISION AGRONOMY • EXPLAINABLE ML • GEMINI + MCP
                </div>
                <h1 className="hero-headline" style={{ marginBottom: 20 }}>
                  THE NEXT <br />
                  <span style={{ color: 'var(--secondary)' }}>SOIL</span> <br />
                  INTELLIGENCE
                </h1>
                <p style={{ color: 'var(--chrome)', fontSize: '0.98rem', maxWidth: 500, marginBottom: 28, lineHeight: 1.72 }}>
                  Biophysical Maas-Hoffman &amp; USDA Handbook 60 soil diagnostics, absolute crop suitability with tie bands,
                  real-time SHAP attribution, 128-dimensional PostgreSQL <code className="font-mono" style={{ color: 'var(--accent-emerald-text)' }}>pgvector</code> twin search,
                  and Google Gemini MCP advisory — in plain English &amp; اردو.
                </p>

                <div style={{ display: 'flex', alignItems: 'center', gap: 12, flexWrap: 'wrap' }}>
                  <button
                    type="button"
                    className="btn btn-crimson"
                    style={{ padding: '13px 26px', fontSize: '0.9rem' }}
                    onClick={() => goPortal('workbench')}
                  >
                    {isAuthenticated ? 'Launch Soil Workbench' : 'Launch Enterprise Portal'} <IconArrowRight />
                  </button>
                  <button
                    type="button"
                    className="btn btn-chrome"
                    style={{ padding: '13px 22px', fontSize: '0.9rem' }}
                    onClick={() => goPortal('vision')}
                  >
                    <IconCamera size={17} />
                    <span>Check with a Photo</span>
                  </button>
                </div>
              </div>

              {/* Center Column: Orbital 3D Emerald Soil Orb Showcase */}
              <div className="spatial-col-center">
                <div className="spatial-orb-ring">
                  <div className="spatial-orb-inner">
                    <img
                      src="/images/hero-soil-orb.jpg"
                      alt="TerraMind 3D Emerald Soil Intelligence Orb"
                      style={{ width: '100%', height: '100%', objectFit: 'cover', display: 'block' }}
                    />
                  </div>
                  <div className="spatial-orb-pill">
                    <span className="status-dot" style={{ background: 'var(--secondary)' }} />
                    <span>NASA POWER • SOILGRIDS • 29 CROPS</span>
                  </div>
                </div>
              </div>

              {/* Right Column: Live Vertical Bento Telemetry Cards */}
              <div className="spatial-col-right">
                <div className="glass-panel" style={{ padding: '16px 18px', borderColor: 'rgba(52, 211, 153, 0.28)' }}>
                  <div className="font-mono" style={{ fontSize: '0.64rem', color: 'var(--muted)', letterSpacing: '0.1em' }}>
                    {topCropBench ? 'TOP-3 CROP BENCH' : 'GLOBAL LAB PROFILES'}
                  </div>
                  <div className="font-display" style={{ fontSize: '1.75rem', fontWeight: 800, color: 'var(--text-strong)', marginTop: 2 }}>
                    {topCropBench ? `${(topCropBench.test_top3_accuracy * 100).toFixed(1)}%` : '269,656'}
                  </div>
                  <div style={{ fontSize: '0.72rem', color: 'var(--accent-emerald-text)', marginTop: 2 }}>
                    ISRIC WoSIS • USDA SSURGO • EU LUCAS
                  </div>
                </div>

                <div className="glass-panel" style={{ padding: '16px 18px' }}>
                  <div className="font-mono" style={{ fontSize: '0.64rem', color: 'var(--muted)', letterSpacing: '0.1em' }}>
                    {topFertBench ? 'FERTILITY F1-MACRO' : 'COUNTRIES (WOSIS)'}
                  </div>
                  <div className="font-display" style={{ fontSize: '1.75rem', fontWeight: 800, color: 'var(--accent-emerald-text)', marginTop: 2 }}>
                    {topFertBench ? `${(topFertBench.test_f1_macro * 100).toFixed(1)}%` : '156'}
                  </div>
                  <div style={{ fontSize: '0.72rem', color: 'var(--chrome)', marginTop: 2 }}>
                    Spatial-CV &amp; Conformal Abstention Guard
                  </div>
                </div>

                <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 12 }}>
                  <div className="glass-panel" style={{ padding: '14px 16px' }}>
                    <div className="font-display" style={{ fontSize: '1.35rem', fontWeight: 800, color: 'var(--text-strong)' }}>
                      128D
                    </div>
                    <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)', letterSpacing: '0.08em' }}>
                      PGVECTOR HNSW
                    </div>
                  </div>
                  <div className="glass-panel" style={{ padding: '14px 16px' }}>
                    <div className="font-display" style={{ fontSize: '1.35rem', fontWeight: 800, color: 'var(--text-strong)' }}>
                      AES-256
                    </div>
                    <div className="font-mono" style={{ fontSize: '0.62rem', color: 'var(--muted)', letterSpacing: '0.08em' }}>
                      GCM AT-REST VAULT
                    </div>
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

            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))', gap: 24 }}>
              {[
                {
                  step: '1',
                  title: 'Share your soil numbers or photo',
                  body: 'Type in basic readings from a local soil test (or optional SAR/ESP/CEC lab data), or snap a clear picture of your topsoil and leaves.'
                },
                {
                  step: '2',
                  title: 'Compare crops & expected profit',
                  body: 'See your top crops ranked by absolute biophysical suitability (with honest tie bands) and full cost-accounted harvest income in PKR or USD.'
                },
                {
                  step: '3',
                  title: 'Follow a simple fertilizer guide',
                  body: 'Get exact Urea, DAP, MOP, Zinc, Iron, Boron, and lime/gypsum amounts per hectare, plus a tamper-evident QR English & Urdu PDF report.'
                }
              ].map((s) => (
                <div key={s.step} className="glass-panel" style={{ padding: 24, display: 'flex', flexDirection: 'column', gap: 10 }}>
                  <span
                    className="font-display"
                    style={{
                      width: 40,
                      height: 40,
                      borderRadius: '9999px',
                      background: 'var(--primary)',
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
                  Grounded in 269,656 global soil reference profiles (ISRIC WoSIS 156 countries, USDA SSURGO horizon estimates, EU LUCAS) across a 29-crop biophysical knowledge base and live NASA POWER telemetry.
                </p>
              </div>
              <button
                type="button"
                onClick={() => goPortal('pgvector')}
                style={{ fontSize: 13, fontWeight: 600, color: 'var(--accent-emerald-text)', display: 'inline-flex', alignItems: 'center', gap: 4 }}
              >
                <span>Explore similar farms nearby</span>
                <IconArrowRight size={16} />
              </button>
            </div>

            <div style={{ background: 'var(--surface-container)', border: '1px solid var(--border)', borderRadius: 16, overflowX: 'auto' }}>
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
                    <td style={{ fontWeight: 600 }}>Chickpea / Guar</td>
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
                body: 'Listen to your soil results read aloud or download a clear Urdu and English PDF with QR verification for your family or farm team.'
              },
              {
                title: 'Local Weather Included',
                sub: 'Automatic rainfall & heat check',
                body: 'Every recommendation checks live NASA POWER solar radiation, root-zone soil moisture, 7-day spray windows, rainfall, and temperature.'
              },
              {
                title: 'Upload Lab Spreadsheets',
                sub: 'For cooperatives & advisors',
                body: 'Checking many plots at once? Upload a lab CSV spreadsheet, preview row-level plausibility checks, and generate reports for every field.'
              }
            ].map((card) => (
              <article
                key={card.title}
                className="glass-panel"
                style={{
                  padding: 24,
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 8
                }}
              >
                <h3 className="font-display" style={{ fontSize: 18, fontWeight: 700, color: 'var(--text-strong)' }}>{card.title}</h3>
                <p className="font-mono" style={{ fontSize: 11, color: 'var(--accent-emerald-text)', textTransform: 'uppercase', letterSpacing: '0.08em' }}>{card.sub}</p>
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
            <span className="font-mono">TM-AGRO-2.0.0 · TM-CROP-KB-2.4.0 · 29 CROPS · GROUP 7</span>
          </div>
        </div>
      </footer>
    </div>
  );
}

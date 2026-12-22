import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi, beforeEach } from 'vitest';
import { ThemeProvider } from '../context/ThemeContext';
import { DashboardPage } from '../pages/DashboardPage';
import { api } from '../services/api';

const renderDash = (ui) => render(<ThemeProvider>{ui}</ThemeProvider>);

vi.mock('../context/AuthContext', () => ({
  useAuth: () => ({
    user: {
      id: 'u-7',
      fullName: 'Dr. Amna Rehman (Lead Agronomist)',
      email: 'agronomist@terramind.ai',
      role: 'Admin',
      twoFactorEnabled: false,
      organization: 'TerraMind Soil Fertility Lab — Group 7'
    },
    logout: vi.fn(),
    refreshProfile: vi.fn(),
    setUser: vi.fn()
  })
}));

vi.mock('qrcode', () => ({
  default: {
    toDataURL: vi.fn(() => Promise.resolve('data:image/png;base64,TERRAMIND_QR_CODE'))
  }
}));

vi.mock('../services/api', () => ({
  api: {
    analyzeSoil: vi.fn(),
    analyzeVision: vi.fn(),
    approveSample: vi.fn(),
    downloadPdf: vi.fn(),
    enableTwoFactor: vi.fn(),
    generateAdvisory: vi.fn(),
    getBenchmarks: vi.fn(),
    getDataDrift: vi.fn(),
    getFieldValidationMetrics: vi.fn(() => Promise.resolve({
      totalOutcomesLogged: 2,
      yieldComparisonPairs: 2,
      yieldMaeTHa: 0.35,
      yieldRmseTHa: 0.41,
      top1CropMatchRatePct: 100.0,
      top3CropMatchRatePct: 100.0,
      agronomistReviewedCount: 2,
      agronomistAgreementRatePct: 100.0,
      brierScore: 0.042,
      expectedCalibrationError: 0.05,
      meanPostSeasonEcDeltaDsM: -0.35
    })),
    downloadFieldValidationCsv: vi.fn(() => Promise.resolve(new Blob(['csv'], { type: 'text/csv' }))),
    getGovernance: vi.fn(),
    getHealth: vi.fn(),
    getMcpTools: vi.fn(),
    getSample: vi.fn(),
    getSecurityPosture: vi.fn(),
    getSimilarSamples: vi.fn(),
    listSamples: vi.fn(),
    lookupGeoClimate: vi.fn(),
    previewBatchCsv: vi.fn(),
    setupTwoFactor: vi.fn(),
    uploadBatchCsv: vi.fn(),
    vectorSearch: vi.fn(),
    searchLocations: vi.fn()
  }
}));

const MOCK_ANALYSIS_RESULT = {
  id: 'sample-101',
  sampleCode: 'TM-2026-0101',
  region: 'Punjab Indus Basin',
  fertilityClass: 'Optimal / High Fertility',
  fertilityConfidence: 0.94,
  soilHealthScore: 86.5,
  topRecommendedCrop: 'rice',
  topCrops: [
    { crop: 'rice', probability: 0.89 },
    { crop: 'maize', probability: 0.08 },
    { crop: 'cotton', probability: 0.03 }
  ],
  shapFertility: [
    { feature: 'OrganicCarbon', display_name: 'Organic Carbon', value: 0.94, shap_value: 0.42 },
    { feature: 'Nitrogen', display_name: 'Nitrogen', value: 92, shap_value: 0.28 }
  ],
  shapCrop: [
    { feature: 'Rainfall', display_name: 'Rainfall', value: 228, shap_value: 0.51 }
  ],
  reliability: {
    decision_status: 'VALIDATED_IN_DOMAIN',
    ood_warning: false,
    calibration_note: 'Calibrated RF/XGBoost ensemble.'
  },
  agronomicAssessment: {
    rule_engine_version: 'TM-AGRO-2.0.0',
    primary_constraint: 'No Major Chemical Constraint',
    summary_en: 'Balanced alluvial topsoil suitable for irrigated paddy or maize.',
    unverified_parameters: ['SAR', 'ESP']
  },
  latestAdvisory: {
    language: 'en',
    engineMode: 'google_gemini_mcp_live',
    modelUsed: 'gemini-2.5-flash',
    advisoryMarkdown: '## Agronomy Action Plan\nApply split Urea and monitor canal irrigation.',
    voiceSummaryText: 'Your soil health score is 86.5. Top recommended crop is rice.',
    fertilizerPrescription: {
      urea_46_0_0_kg_ha: 145,
      dap_18_46_0_kg_ha: 92,
      mop_0_0_60_kg_ha: 40,
      amendments: []
    },
    economicRoi: {
      currency: 'PKR',
      roi_formula: 'NetProfit / TotalCost * 100',
      most_profitable_crop: 'rice',
      crops: [
        {
          crop: 'rice',
          expected_yield_t_ha: 4.6,
          gross_revenue: 368000,
          total_cost: 215000,
          fertilizer_cost: 48500,
          net_profit: 153000,
          roi_percent: 71.2,
          breakeven_yield_t_ha: 2.69,
          scenarios: { worst_net_profit: 64000, expected_net_profit: 153000, best_net_profit: 235000 }
        }
      ]
    }
  }
};

describe('DashboardPage Comprehensive Farmer & Lab UI Verification', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    api.analyzeSoil.mockResolvedValue(MOCK_ANALYSIS_RESULT);
    api.approveSample.mockResolvedValue({ approved: true, approvedBy: 'Dr. Amna Rehman' });
    api.downloadPdf.mockResolvedValue(new Blob(['%PDF-1.4 test'], { type: 'application/pdf' }));
    api.getSimilarSamples.mockResolvedValue({ matches: [] });
    api.vectorSearch.mockResolvedValue({ matches: [] });
    api.disableTwoFactor = vi.fn().mockResolvedValue({ twoFactorEnabled: false, message: '2FA disabled.' });
    api.setupTwoFactor = vi.fn().mockResolvedValue({
      secret: 'GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ',
      otpAuthUri: 'otpauth://totp/TerraMind%3Aagronomist%40terramind.ai?secret=GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ&issuer=TerraMind',
      accountEmail: 'agronomist@terramind.ai',
      serverUtc: new Date().toISOString(),
      twoFactorEnabled: false
    });
    api.enableTwoFactor = vi.fn().mockResolvedValue({
      twoFactorEnabled: true,
      recoveryCodes: ['TM-AAAA-1111', 'TM-BBBB-2222'],
      message: 'Two-Factor Authentication (QR Authenticator) is now active.'
    });
    api.regenerateRecoveryCodes = vi.fn().mockResolvedValue({
      recoveryCodes: ['TM-CCCC-3333', 'TM-DDDD-4444']
    });
    api.getOutcomeFeedbacks = vi.fn().mockResolvedValue({ items: [] });
    api.recordOutcomeFeedback = vi.fn().mockResolvedValue({
      id: 'fb-1',
      actualCropPlanted: 'rice',
      followedRecommendation: true,
      actualHarvestedYieldTHa: 5.2,
      currency: 'PKR',
      verificationStatus: 'Recorded'
    });
    api.listSamples.mockResolvedValue({
      items: [
        { id: 'h1', sampleCode: 'TM-1', region: 'Multan', nitrogen: 80, phosphorus: 40, potassium: 45, ph: 6.8, ec: 1.1, fertilityClass: 'Optimal', soilHealthScore: 88, topRecommendedCrop: 'maize' }
      ],
      total: 1,
      page: 1,
      pageSize: 30
    });
    api.getBenchmarks.mockResolvedValue({ crop_benchmarks: [], fertility_benchmarks: [] });
    api.getGovernance.mockResolvedValue({ rule_engine_version: 'TM-AGRO-2.0.0', models: [] });
    api.getMcpTools.mockResolvedValue({ tools: [] });
    api.getDataDrift.mockResolvedValue({ status: 'healthy', overall_psi: 0.02, features: [] });
    api.getHealth.mockResolvedValue({ status: 'operational', database: { provider: 'PostgreSQL', totalSoilSamples: 6 } });
    api.getSecurityPosture.mockResolvedValue({
      encryption: 'AES-256-GCM',
      authentication: 'HS512 JWT + TOTP 2FA',
      twoFactorEnabled: false,
      activeSessions: 1,
      controls: [{ name: 'AES-256-GCM Vault', status: 'Active', detail: 'Column-level encryption at rest' }],
      recentAuditLogs: []
    });
    api.lookupGeoClimate.mockResolvedValue({ mode: 'live_nasa_open_meteo', temperature: 25, humidity: 70, rainfall: 140 });
    api.searchLocations.mockResolvedValue({ results: [] });
    api.getSprayForecast = vi.fn().mockResolvedValue({
      source: 'open-meteo-7day-forecast',
      days: [
        { date: '2026-12-21', tempMaxC: 24.5, tempMinC: 11.2, rainMm: 0, windKmh: 9.4, et0Mm: 3.1, verdict: 'Ideal Spray / Urea', tone: 'emerald' }
      ]
    });
  });

  it('shows the GPS location modal on first visit and dismisses it cleanly', async () => {
    const user = userEvent.setup();
    renderDash(<DashboardPage onBackHome={vi.fn()} />);

    expect(screen.getByText(/Enable Live Location for NASA POWER/i)).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /Use Manual \/ Presets/i }));

    await waitFor(() => {
      expect(screen.queryByText(/Enable Live Location for NASA POWER/i)).not.toBeInTheDocument();
    });
  });

  it('switches cleanly across all 7 navigation tabs, Dark/Light mode, and language/currency toggles', async () => {
    window.sessionStorage.setItem('tm_geo_prompt_seen', '1');
    const user = userEvent.setup();
    renderDash(<DashboardPage onBackHome={vi.fn()} />);

    // Dark -> Light -> Dark theme toggle
    await user.click(screen.getByRole('button', { name: /Switch to light mode/i }));
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');
    await user.click(screen.getByRole('button', { name: /Switch to dark mode/i }));
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');

    // Language & Currency segmented pills
    await user.click(screen.getByRole('button', { name: /اردو/i }));
    await user.click(screen.getByRole('button', { name: /^USD$/i }));
    await user.click(screen.getByRole('button', { name: /^EN$/i }));
    await user.click(screen.getByRole('button', { name: /^PKR$/i }));

    // Visit every single sidebar module
    const tabs = [
      'Photo Soil Check',
      'Similar Farms Nearby',
      'Lab Sheet Upload',
      'Past Farm Reports',
      'Forecast Accuracy',
      'Account & Safety',
      'Soil Health Check'
    ];
    for (const label of tabs) {
      await user.click(screen.getByRole('button', { name: new RegExp(label, 'i') }));
    }

    await waitFor(() => {
      expect(api.listSamples).toHaveBeenCalled();
      expect(api.getBenchmarks).toHaveBeenCalled();
      expect(api.getHealth).toHaveBeenCalled();
      expect(api.getSecurityPosture).toHaveBeenCalled();
    });
  });

  it('opens the Soil Input modal, applies presets, expands extended lab fields, analyzes, tests What-If & Rotation, and exports PDF', async () => {
    window.sessionStorage.setItem('tm_geo_prompt_seen', '1');
    const user = userEvent.setup();
    renderDash(<DashboardPage onBackHome={vi.fn()} />);

    // Open Soil Input Slide-Over Modal
    await user.click(screen.getByRole('button', { name: /Enter Soil Test Numbers/i }));
    expect(screen.getByRole('dialog', { name: /Enter Soil Test Numbers/i })).toBeInTheDocument();

    // Apply preset button inside drawer
    const presetButtons = screen.getAllByRole('button', { name: /Saline-Sodic Hazard/i });
    await user.click(presetButtons[presetButtons.length - 1]);
    expect(screen.getByDisplayValue('Sindh Lower Delta')).toBeInTheDocument();

    // Expand extended laboratory chemistry panel (SAR, ESP, CEC, Zn, Fe, Water ECw/SARw/RSC)
    await user.click(screen.getByRole('button', { name: /Extended Lab Chemistry & LIMS Methods/i }));
    expect(screen.getByText('SAR')).toBeInTheDocument();
    expect(screen.getByText('ESP (%)')).toBeInTheDocument();
    expect(screen.getByText('CEC (cmol+/kg)')).toBeInTheDocument();
    expect(screen.getByText('Water ECw (dS/m)')).toBeInTheDocument();
    expect(screen.getByText('Water SARw')).toBeInTheDocument();
    expect(screen.getByText('Water RSC (meq/L)')).toBeInTheDocument();
    expect(screen.getByText('Irrigation Source')).toBeInTheDocument();

    // Submit analysis form -> modal closes & full-width dashboard displays results
    await user.click(screen.getByRole('button', { name: /Analyze Soil & Fuse NASA Data/i }));

    await waitFor(() => {
      expect(api.analyzeSoil).toHaveBeenCalledTimes(1);
    });

    expect(await screen.findByText(/Optimal \/ High Fertility/i)).toBeInTheDocument();
    expect(screen.getByText('87')).toBeInTheDocument();

    // Inspect What-If Simulator & Rotation / Harvest Feedback tabs
    await user.click(screen.getByRole('tab', { name: /What-If Simulator/i }));
    expect(screen.getByText(/Soil Amendment & Yield Response Simulator/i)).toBeInTheDocument();

    await user.click(screen.getByRole('tab', { name: /Rotation & Harvest Log/i }));
    expect(screen.getByText(/Recommended 3-Season Crop Rotation Plan/i)).toBeInTheDocument();

    const pdfBtn = screen.getByRole('button', { name: /PDF/i });
    await user.click(pdfBtn);
    await waitFor(() => {
      expect(api.downloadPdf).toHaveBeenCalledWith('sample-101');
    });
  });

  it('opens directly to a requested initialTab when navigated from Landing Page shortcuts', async () => {
    window.sessionStorage.setItem('tm_geo_prompt_seen', '1');
    renderDash(<DashboardPage initialTab="vision" onBackHome={vi.fn()} />);

    expect(screen.getByRole('heading', { name: /Photo Soil Check/i })).toBeInTheDocument();
  });

  it('renders crisp SVG icons (zero broken Material Symbols) and live nutrient charts before analysis', () => {
    window.sessionStorage.setItem('tm_geo_prompt_seen', '1');
    const { container } = renderDash(<DashboardPage onBackHome={vi.fn()} />);

    expect(container.querySelectorAll('.material-symbols-outlined').length).toBe(0);
    expect(screen.getByText(/Live Nutrient Adequacy vs\. Optimal Agronomic Zones/i)).toBeInTheDocument();
  });

  it('generates a scannable QR code for MFA, activates 2FA, and displays one-time recovery codes', async () => {
    window.sessionStorage.setItem('tm_geo_prompt_seen', '1');
    const user = userEvent.setup();
    renderDash(<DashboardPage initialTab="security" onBackHome={vi.fn()} />);

    await user.click(screen.getByRole('button', { name: /Generate MFA QR Code/i }));
    await waitFor(() => expect(api.setupTwoFactor).toHaveBeenCalledWith(false));

    const qrImg = await screen.findByAltText(/Scan QR code in Authenticator app/i);
    expect(qrImg).toHaveAttribute('src', 'data:image/png;base64,TERRAMIND_QR_CODE');

    const otpInput = screen.getByPlaceholderText('000000');
    await user.type(otpInput, '123456');
    await user.click(screen.getByRole('button', { name: /Verify & Activate MFA/i }));

    await waitFor(() => {
      expect(api.enableTwoFactor).toHaveBeenCalledWith('123456');
    });
    expect(await screen.findByText(/Two-Factor Authentication \(QR Authenticator\) is now active/i)).toBeInTheDocument();
    expect(screen.getByText('TM-AAAA-1111')).toBeInTheDocument();
  });
});

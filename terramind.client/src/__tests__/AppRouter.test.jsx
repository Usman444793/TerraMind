import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi, beforeEach } from 'vitest';
import App from '../App';
import { api } from '../services/api';

vi.mock('../services/api', () => ({
  getAccessToken: vi.fn(() => null),
  setTokens: vi.fn(),
  clearTokens: vi.fn(),
  api: {
    getBenchmarks: vi.fn(),
    getProviders: vi.fn(),
    getGovernance: vi.fn(),
    getGeoClimate: vi.fn(),
    login: vi.fn(),
    register: vi.fn(),
    logout: vi.fn(),
    me: vi.fn()
  }
}));

describe('App Full End-to-End Router & Auth Flow', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    window.sessionStorage.setItem('tm_geo_prompt_seen', '1');
    api.getBenchmarks.mockResolvedValue({ crop_benchmarks: [], fertility_benchmarks: [] });
    api.getProviders.mockResolvedValue({ google: { enabled: false }, meta: { enabled: false } });
    api.getGovernance.mockResolvedValue({ rule_engine_version: 'TM-AGRO-2.0.0' });
    api.getGeoClimate.mockResolvedValue({ mode: 'live_nasa_open_meteo', temperature: 27, humidity: 65, rainfall: 120 });
    api.getSprayForecast = vi.fn().mockResolvedValue({ source: 'offline', days: [] });
    api.login.mockResolvedValue({
      accessToken: 'fake.jwt.token',
      refreshToken: 'fake-refresh',
      user: {
        id: 'u-1',
        fullName: 'Dr. Amna Rehman (Lead Agronomist)',
        email: 'agronomist@terramind.ai',
        role: 'Admin',
        organization: 'TerraMind Soil Fertility Lab — Group 7'
      }
    });
    api.logout.mockResolvedValue({});
  });

  it('navigates Landing -> Sign In -> Credential Login -> Farmer Portal -> Back Home seamlessly (zero demo button)', async () => {
    const user = userEvent.setup();
    render(<App />);

    // 1. Starts on Landing Page
    expect(await screen.findByRole('heading', { level: 1 })).toHaveTextContent(/THE NEXT\s+SOIL\s+INTELLIGENCE/i);

    // 2. Click Sign In button -> navigates to AuthPage (must NOT expose any demo quick-fill button)
    await user.click(screen.getByRole('button', { name: /Sign In/i }));
    expect(window.location.pathname).toBe('/login');
    const emailInput = await screen.findByPlaceholderText(/name@organization\.com/i);
    expect(screen.queryByRole('button', { name: /Fill Demo Agronomist/i })).not.toBeInTheDocument();

    // 3. Enter credentials & Submit -> logs in & opens DashboardPage
    await user.type(emailInput, 'agronomist@terramind.ai');
    await user.type(screen.getByPlaceholderText(/Min 10 chars/i), 'TerraMind@2026!');
    await user.click(screen.getByRole('button', { name: /Sign In Securely|Access Soil Workbench|Sign In to TerraMind/i }));

    await waitFor(() => {
      expect(api.login).toHaveBeenCalledWith({
        email: 'agronomist@terramind.ai',
        password: 'TerraMind@2026!',
        totpCode: null
      });
    });

    expect(window.location.pathname).toBe('/dashboard');
    expect(await screen.findByRole('heading', { name: /Soil Health Check/i }, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.getByText(/Dr\. Amna Rehman/i)).toBeInTheDocument();

    // 4. Return to Landing Page via sidebar brand button -> authenticated state reflected
    await user.click(screen.getByRole('button', { name: /TerraMind/i }));
    expect(window.location.pathname).toBe('/');
    expect(await screen.findByRole('button', { name: /Open Workbench/i })).toBeInTheDocument();
  });
});

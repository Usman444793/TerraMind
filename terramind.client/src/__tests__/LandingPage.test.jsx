import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi, beforeEach } from 'vitest';
import { LandingPage } from '../pages/LandingPage';
import { api } from '../services/api';

vi.mock('../services/api', () => ({
  api: {
    getBenchmarks: vi.fn()
  }
}));

describe('LandingPage UI & Navigation Verification', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    api.getBenchmarks.mockResolvedValue({
      crop_benchmarks: [{ test_top3_accuracy: 0.984 }],
      fertility_benchmarks: [{ test_f1_macro: 0.95 }]
    });
  });

  it('renders the Emerald + Obsidian 3-Column Spatial Hero, orbital Soil Orb, and live telemetry cards', async () => {
    const { container } = render(<LandingPage onNavigate={vi.fn()} isAuthenticated={false} />);

    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(/THE NEXT\s+SOIL\s+INTELLIGENCE/i);
    expect(container.querySelector('.spatial-hero')).toBeInTheDocument();
    expect(container.querySelector('.spatial-orb-ring')).toBeInTheDocument();
    expect(screen.getByAltText(/TerraMind 3D Emerald Soil Intelligence Orb/i)).toHaveAttribute('src', '/images/hero-soil-orb.jpg');

    await waitFor(() => {
      expect(screen.getByText('98.4%')).toBeInTheDocument();
      expect(screen.getByText('95.0%')).toBeInTheDocument();
    });
    expect(screen.getByText('128D')).toBeInTheDocument();
    expect(screen.getByText('AES-256')).toBeInTheDocument();
  });

  it('wires every unauthenticated CTA button to onNavigate without throwing', async () => {
    const user = userEvent.setup();
    const onNavigate = vi.fn();
    render(<LandingPage onNavigate={onNavigate} isAuthenticated={false} />);

    await user.click(screen.getByRole('button', { name: /Sign In/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('login', null);

    await user.click(screen.getByRole('button', { name: /Get Early Access/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('register', null);

    await user.click(screen.getByRole('button', { name: /Launch Enterprise Portal/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('login', 'workbench');

    await user.click(screen.getByRole('button', { name: /Check with a Photo/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('login', 'vision');

    await user.click(screen.getByRole('button', { name: /Explore similar farms nearby/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('login', 'pgvector');

    await user.click(screen.getByRole('button', { name: /Enter TerraMind Lab/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('login', 'workbench');
  });

  it('routes authenticated users directly to the dashboard and requested tab', async () => {
    const user = userEvent.setup();
    const onNavigate = vi.fn();
    render(<LandingPage onNavigate={onNavigate} isAuthenticated={true} />);

    await user.click(screen.getByRole('button', { name: /Open Workbench/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('dashboard', null);

    await user.click(screen.getByRole('button', { name: /Launch Soil Workbench/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('dashboard', 'workbench');

    await user.click(screen.getByRole('button', { name: /Check with a Photo/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('dashboard', 'vision');

    await user.click(screen.getByRole('button', { name: /Open Farmer Portal/i }));
    expect(onNavigate).toHaveBeenLastCalledWith('dashboard', 'workbench');
  });

  it('displays Group No. 7 and exact corrected team member names in the footer', async () => {
    render(<LandingPage onNavigate={vi.fn()} isAuthenticated={false} />);
    await waitFor(() => expect(api.getBenchmarks).toHaveBeenCalled());
    const footer = screen.getByRole('contentinfo');

    expect(footer).toHaveTextContent(/Group No\. 7/i);
    for (const member of [
      'Amna Rehman',
      'Hadia Imran',
      'Maham Munir',
      'Sibgha Mushtaq',
      'M. Talal',
      'Tayyaba',
      'Samra Khalid',
      'M. Haris',
      'Momina Imran',
      'M. Usman Amjad'
    ]) {
      expect(footer).toHaveTextContent(member);
    }

    expect(footer).not.toHaveTextContent(/Group No\. 6/i);
    expect(footer).not.toHaveTextContent(/Huda Ikram/i);
    expect(footer).not.toHaveTextContent(/Maham Murid/i);
    expect(footer).not.toHaveTextContent(/Shigufta Mushtaq/i);
  });
});

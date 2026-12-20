import { lazy, Suspense, useEffect, useState } from 'react';
import { AuthProvider, useAuth } from './context/AuthContext';
import { ThemeProvider } from './context/ThemeContext';
import { LandingPage } from './pages/LandingPage';

// Route-level code splitting keeps Landing Page JS tiny for ultra-low First Contentful Paint
const AuthPage = lazy(() => import('./pages/AuthPage').then((m) => ({ default: m.AuthPage })));
const DashboardPage = lazy(() => import('./pages/DashboardPage').then((m) => ({ default: m.DashboardPage })));
const VerifyReportPage = lazy(() => import('./pages/VerifyReportPage').then((m) => ({ default: m.VerifyReportPage })));

function resolveRouteFromPath(path) {
  if (path.startsWith('/verify/')) return 'verify';
  if (path.startsWith('/dashboard')) return 'dashboard';
  if (path.startsWith('/register')) return 'register';
  if (path.startsWith('/login')) return 'login';
  return 'landing';
}

function PageLoaderSkeleton() {
  return (
    <div style={{ minHeight: '100vh', background: 'var(--obsidian)', display: 'flex', alignItems: 'center', justifyContent: 'center', padding: 32 }}>
      <div style={{ width: '100%', maxWidth: 420 }}>
        <div className="skeleton" style={{ height: 34, width: 180, margin: '0 auto 24px' }} />
        <div className="skeleton skeleton-line" />
        <div className="skeleton skeleton-line" style={{ width: '80%' }} />
        <div className="skeleton skeleton-line" style={{ width: '60%' }} />
      </div>
    </div>
  );
}

function TerraMindRouter() {
  const { user, isAuthenticated, loading } = useAuth();
  const [route, setRoute] = useState(() => resolveRouteFromPath(window.location.pathname));
  const [preferredTab, setPreferredTab] = useState('workbench');

  useEffect(() => {
    const onPopState = () => {
      setRoute(resolveRouteFromPath(window.location.pathname));
    };
    window.addEventListener('popstate', onPopState);
    return () => window.removeEventListener('popstate', onPopState);
  }, []);

  const navigate = (nextRoute, nextTab = null) => {
    if (nextTab) {
      setPreferredTab(nextTab);
    }
    setRoute(nextRoute);
    const pathMap = { landing: '/', login: '/login', register: '/register', dashboard: '/dashboard' };
    window.history.pushState(null, '', pathMap[nextRoute] || '/');
    if (typeof window.scrollTo === 'function') {
      window.scrollTo({ top: 0, behavior: 'smooth' });
    }
  };

  if (loading) {
    return <PageLoaderSkeleton />;
  }

  if (route === 'verify') {
    const code = decodeURIComponent(window.location.pathname.replace(/^\/verify\//, '').split('/')[0] || '');
    return (
      <Suspense fallback={<PageLoaderSkeleton />}>
        <VerifyReportPage sampleCode={code} onBackHome={() => navigate('landing')} />
      </Suspense>
    );
  }

  const effectiveRoute = isAuthenticated && (route === 'login' || route === 'register') ? 'dashboard' : route;

  if (effectiveRoute === 'dashboard') {
    if (!isAuthenticated) {
      return (
        <Suspense fallback={<PageLoaderSkeleton />}>
          <AuthPage
            mode="login"
            onSwitchMode={(m) => navigate(m)}
            onSuccess={() => navigate('dashboard')}
            onBackHome={() => navigate('landing')}
          />
        </Suspense>
      );
    }
    return (
      <Suspense fallback={<PageLoaderSkeleton />}>
        <DashboardPage key={user?.id || 'anon'} initialTab={preferredTab} onBackHome={() => navigate('landing')} />
      </Suspense>
    );
  }

  if (effectiveRoute === 'login' || effectiveRoute === 'register') {
    return (
      <Suspense fallback={<PageLoaderSkeleton />}>
        <AuthPage
          mode={effectiveRoute}
          onSwitchMode={(m) => navigate(m)}
          onSuccess={() => navigate('dashboard')}
          onBackHome={() => navigate('landing')}
        />
      </Suspense>
    );
  }

  return <LandingPage onNavigate={navigate} isAuthenticated={isAuthenticated} />;
}

export default function App() {
  return (
    <ThemeProvider>
      <AuthProvider>
        <TerraMindRouter />
      </AuthProvider>
    </ThemeProvider>
  );
}

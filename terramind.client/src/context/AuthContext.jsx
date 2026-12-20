import { createContext, useContext, useEffect, useState } from 'react';
import { api, clearTokens, getAccessToken, setTokens } from '../services/api';

const AuthContext = createContext(null);

export function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [loading, setLoading] = useState(true);

  useEffect(() => {
    async function bootstrap() {
      // Check if returning from External OAuth callback (/auth/callback#access_token=...)
      if (window.location.hash && window.location.hash.includes('access_token=')) {
        const hashParams = new URLSearchParams(window.location.hash.slice(1));
        const token = hashParams.get('access_token');
        if (token) {
          setTokens(token, null);
          window.history.replaceState(null, '', '/dashboard');
        }
      }

      if (!getAccessToken()) {
        setLoading(false);
        return;
      }

      try {
        const profile = await api.me();
        setUser(profile);
      } catch {
        clearTokens();
        setUser(null);
      } finally {
        setLoading(false);
      }
    }

    bootstrap();
  }, []);

  const login = async (email, password, totpCode = null) => {
    const res = await api.login({ email, password, totpCode });
    sessionStorage.clear();
    setTokens(res.accessToken, res.refreshToken);
    setUser(res.user);
    return res.user;
  };

  const register = async (payload) => {
    const res = await api.register(payload);
    sessionStorage.clear();
    setTokens(res.accessToken, res.refreshToken);
    setUser(res.user);
    return res.user;
  };

  const refreshProfile = async () => {
    try {
      const profile = await api.me();
      setUser(profile);
      return profile;
    } catch {
      return null;
    }
  };

  const logout = async () => {
    try {
      await api.logout();
    } catch {
      // Always clear local session even if backend token already expired
    } finally {
      clearTokens();
      sessionStorage.clear();
      setUser(null);
    }
  };

  return (
    <AuthContext.Provider value={{ user, loading, isAuthenticated: !!user, login, register, logout, refreshProfile, setUser }}>
      {children}
    </AuthContext.Provider>
  );
}

// eslint-disable-next-line react-refresh/only-export-components
export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}

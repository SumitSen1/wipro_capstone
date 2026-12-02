import { createContext, useContext, useEffect, useMemo, useState } from 'react';
import * as authService from '../services/authService';
import { getApiErrorMessage } from '../services/api';

const AuthContext = createContext(null);

const normalizeUser = (user) => ({
  ...user,
  id: user.id || user.userId,
  roles: Array.isArray(user.roles) ? user.roles : [],
});

export function AuthProvider({ children }) {
  const [user, setUser] = useState(null);
  const [loading, setLoading] = useState(true);
  const [sessionError, setSessionError] = useState('');

  useEffect(() => {
    let active = true;
    const token = localStorage.getItem('token');

    const handleExpired = () => {
      localStorage.removeItem('token');
      setUser(null);
      setSessionError('Your session expired. Please sign in again.');
      setLoading(false);
    };

    window.addEventListener('auth:expired', handleExpired);

    if (!token) {
      setLoading(false);
      return () => {
        active = false;
        window.removeEventListener('auth:expired', handleExpired);
      };
    }

    authService.getCurrentUser()
      .then((profile) => {
        if (active) setUser(normalizeUser(profile));
      })
      .catch((error) => {
        if (active) {
          setUser(null);
          if (error.response?.status !== 401) {
            setSessionError(getApiErrorMessage(error, 'Could not restore your session.'));
          }
        }
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
      window.removeEventListener('auth:expired', handleExpired);
    };
  }, []);

  const value = useMemo(() => ({
    user,
    loading,
    sessionError,
    signIn: async (credentials) => {
      setSessionError('');
      const response = await authService.login(credentials);
      localStorage.setItem('token', response.token);
      setUser(normalizeUser(response));
      return response;
    },
    signUp: async (details) => {
      setSessionError('');
      const response = await authService.register(details);
      localStorage.setItem('token', response.token);
      setUser(normalizeUser(response));
      return response;
    },
    updateProfile: async (details) => {
      const profile = await authService.updateCurrentUserProfile(details);
      setUser(normalizeUser(profile));
      return profile;
    },
    signOut: () => {
      localStorage.removeItem('token');
      setUser(null);
      setSessionError('');
    },
  }), [user, loading, sessionError]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const context = useContext(AuthContext);
  if (!context) {
    throw new Error('useAuth must be used within an AuthProvider.');
  }
  return context;
}

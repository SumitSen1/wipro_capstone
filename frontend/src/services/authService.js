import api from './api';

export const login = async (credentials) => (await api.post('/auth/login', credentials)).data;
export const register = async (details) => (await api.post('/auth/register', details)).data;
export const getCurrentUser = async () => (await api.get('/auth/me')).data;
export const updateCurrentUserProfile = async (details) =>
  (await api.put('/auth/me', details)).data;
export const requestPasswordReset = async (email) =>
  (await api.post('/auth/forgot-password', { email })).data;
export const resetPassword = async (details) =>
  (await api.post('/auth/reset-password', details)).data;

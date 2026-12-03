import axios from 'axios';

// Create an Axios instance
// Using relative URL '/api' so it works seamlessly via Vite proxy in dev
// and via reverse proxy / direct domain in production.
const api = axios.create({
  baseURL: import.meta.env.VITE_API_URL || '/api',
  timeout: 10000,
  headers: {
    'Content-Type': 'application/json',
  },
});

// Request interceptor to attach JWT token if available in localStorage
api.interceptors.request.use(
  (config) => {
    const token = localStorage.getItem('token');
    if (token) {
      config.headers.Authorization = `Bearer ${token}`;
    }
    console.log('Request Config:', config); //
    return config;
  },
  (error) => Promise.reject(error)
);

// Response interceptor for unified error handling
api.interceptors.response.use(
  (response) => response,
  (error) => {
    if (error.response?.status === 401 && localStorage.getItem('token')) {
      localStorage.removeItem('token');
      window.dispatchEvent(new Event('auth:expired'));
    }

    return Promise.reject(error);
  }
);

export const getApiErrorMessage = (error, fallback = 'The request could not be completed.') => {
  const data = error.response?.data;
  if (typeof data?.message === 'string') {
    return data.message;
  }

  if (data?.errors && typeof data.errors === 'object') {
    const messages = Object.values(data.errors).flat().filter(Boolean);
    if (messages.length) {
      return messages.join(' ');
    }
  }

  if (!error.response) {
    return 'Unable to reach the API. Check that the backend is running and try again.';
  }

  return fallback;
};

export const checkBackendHealth = async () => {
  const response = await api.get('/health');
  return response.data;
};

export default api;

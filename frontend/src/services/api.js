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
    // We can handle global 401 unauthorized or server errors here
    return Promise.reject(error);
  }
);

export const checkBackendHealth = async () => {
  const response = await api.get('/health');
  return response.data;
};

export default api;

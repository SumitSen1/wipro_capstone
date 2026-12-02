import api from './api';

export const getEvents = async (params = {}) => (await api.get('/events', { params })).data;
export const getEvent = async (id) => (await api.get(`/events/${id}`)).data;
export const createEvent = async (event) => (await api.post('/events', event)).data;
export const updateEvent = async (id, event) => (await api.put(`/events/${id}`, event)).data;
export const deleteEvent = async (id) => (await api.delete(`/events/${id}`)).data;
export const publishEvent = async (id) => (await api.patch(`/events/${id}/publish`)).data;
export const cancelEvent = async (id) => (await api.patch(`/events/${id}/cancel`)).data;

import api from './api';

export const createBooking = async (eventId) => (
  await api.post('/bookings', { eventId })
).data;
export const getMyBookings = async () => (await api.get('/bookings/mine')).data;
export const getEventBookings = async (eventId) => (await api.get(`/bookings/events/${eventId}`)).data;
export const cancelBooking = async (id) => (await api.delete(`/bookings/${id}`)).data;

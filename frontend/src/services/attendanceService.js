import api from './api';

export const getMyAttendance = async () => (await api.get('/attendance/mine')).data;
export const getAttendanceReport = async (eventId) => (
  await api.get(`/attendance/events/${eventId}/report`)
).data;
export const markAttendance = async (eventId, bookingId, isPresent) => (
  await api.put(`/attendance/events/${eventId}/bookings/${bookingId}`, { isPresent })
).data;

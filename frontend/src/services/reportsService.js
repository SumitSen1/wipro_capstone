import api from './api';

export const getEventAggregate = async (params = {}) => (
  await api.get('/reports/events', { params })
).data;
export const getAttendanceAggregate = async (params = {}) => (
  await api.get('/reports/attendance', { params })
).data;

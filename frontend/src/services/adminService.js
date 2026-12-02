import api from './api';

export const getUsers = async (params = {}) => (await api.get('/admin/users', { params })).data;
export const updateUserStatus = async (userId, isActive) => (
  await api.patch(`/admin/users/${userId}/status`, { isActive })
).data;
export const getRoles = async () => (await api.get('/admin/roles')).data;
export const updateUserRoles = async (userId, roles) => (
  await api.put(`/admin/users/${userId}/roles`, { roles })
).data;

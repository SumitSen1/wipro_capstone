import api from './api';

export const getNotifications = async () => (await api.get('/notifications')).data;
export const getUnreadCount = async () => (await api.get('/notifications/unread-count')).data;
export const markNotificationRead = async (id) => api.patch(`/notifications/${id}/read`);
export const markAllNotificationsRead = async () => api.patch('/notifications/read-all');

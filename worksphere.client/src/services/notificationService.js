import api from "./api";

export const notificationService = {
  getNotifications: (params = {}) =>
    api.get("/Notification", { params }),
  getUnreadCount: () =>
    api.get("/Notification/unread-count"),
  getById: (id) =>
    api.get(`/Notification/${id}`),
  markAsRead: (id) =>
    api.patch(`/Notification/${id}/read`),
  markSelectedAsRead: (ids) =>
    api.patch("/Notification/read-bulk", { ids }),
  markAllAsRead: () =>
    api.patch("/Notification/read-all"),
  deleteNotification: (id) =>
    api.delete(`/Notification/${id}`),
  getPreferences: () =>
    api.get("/Notification/preferences"),
  updatePreferences: (preferences) =>
    api.put("/Notification/preferences", { preferences }),
  resetPreferences: () =>
    api.post("/Notification/preferences/reset"),
  getActivityFeed: (params = {}) =>
    api.get("/Notification/activity-feed", { params })
};

export function maskNotificationMessage(notification, { maskSecurity = false } = {}) {
  const category = notification?.category?.toLowerCase();
  if (category === "payroll") {
    return "Payroll update available. Open My Payslips to view details securely.";
  }
  if (maskSecurity && category === "security") {
    return "Open WorkSphere to view details.";
  }
  return notification?.message || "";
}

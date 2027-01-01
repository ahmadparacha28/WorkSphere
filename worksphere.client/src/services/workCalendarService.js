import api from "./api";

export const workCalendarService = {
  getWorkWeek: () => api.get("/settings/workweek"),
  updateWorkWeek: data => api.put("/settings/workweek", data),
  getHolidays: params => api.get("/holidays", { params }),
  getHoliday: id => api.get(`/holidays/${id}`),
  createHoliday: data => api.post("/holidays", data),
  updateHoliday: (id, data) => api.put(`/holidays/${id}`, data),
  deleteHoliday: id => api.delete(`/holidays/${id}`),
  getCalendarDays: params => api.get("/holidays/calendar", { params })
};

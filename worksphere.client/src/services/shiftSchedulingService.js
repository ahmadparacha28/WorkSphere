import api from "./api";

export const shiftSchedulingService = {
  // Shift Templates
  getTemplates: (params = {}) =>
    api.get("/ShiftScheduling/templates", { params }),
  getTemplateById: (id) =>
    api.get(`/ShiftScheduling/templates/${id}`),
  createTemplate: (data) =>
    api.post("/ShiftScheduling/templates", data),
  updateTemplate: (id, data) =>
    api.put(`/ShiftScheduling/templates/${id}`, data),
  setTemplateStatus: (id, isActive) =>
    api.patch(`/ShiftScheduling/templates/${id}/status`, null, {
      params: { isActive }
    }),
  deleteTemplate: (id) =>
    api.delete(`/ShiftScheduling/templates/${id}`),

  // Shift Assignments & Bulk Scheduling
  getAssignments: (params = {}) =>
    api.get("/ShiftScheduling/assignments", { params }),
  getAssignmentById: (id) =>
    api.get(`/ShiftScheduling/assignments/${id}`),
  createAssignment: (data) =>
    api.post("/ShiftScheduling/assignments", data),
  previewBulkAssignments: (data) =>
    api.post("/ShiftScheduling/assignments/bulk/preview", data),
  createBulkAssignments: (data) =>
    api.post("/ShiftScheduling/assignments/bulk", data),
  updateAssignment: (id, data) =>
    api.put(`/ShiftScheduling/assignments/${id}`, data),
  cancelAssignment: (id, reason = "") =>
    api.post(`/ShiftScheduling/assignments/${id}/cancel`, { reason }),

  // Conflict Check
  checkConflicts: (data) =>
    api.post("/ShiftScheduling/conflicts/check", data),

  // Roster & Staffing Coverage
  getRoster: (params = {}) =>
    api.get("/ShiftScheduling/roster", { params }),
  getStaffingRequirements: (params = {}) =>
    api.get("/ShiftScheduling/staffing-requirements", { params }),
  createStaffingRequirement: (data) =>
    api.post("/ShiftScheduling/staffing-requirements", data),
  updateStaffingRequirement: (id, data) =>
    api.put(`/ShiftScheduling/staffing-requirements/${id}`, data),
  deactivateStaffingRequirement: (id) =>
    api.delete(`/ShiftScheduling/staffing-requirements/${id}`),
  getStaffingCoverage: (params = {}) =>
    api.get("/ShiftScheduling/coverage", { params }),

  // Employee Self-Service
  getMyShifts: (params = {}) =>
    api.get("/ShiftScheduling/my-shifts", { params }),
  getMyUpcomingShifts: (days = 14) =>
    api.get("/ShiftScheduling/my-shifts/upcoming", { params: { days } }),
  getMyShiftById: (id) =>
    api.get(`/ShiftScheduling/my-shifts/${id}`),
  getEligibleColleagues: (departmentId) =>
    api.get("/ShiftScheduling/colleagues/eligible", {
      params: departmentId ? { departmentId } : {}
    }),

  // Availability
  getTeamAvailability: (params = {}) =>
    api.get("/ShiftScheduling/availability", { params }),
  getMyAvailability: () =>
    api.get("/ShiftScheduling/availability/my"),
  createAvailability: (data) =>
    api.post("/ShiftScheduling/availability", data),
  updateAvailability: (id, data) =>
    api.put(`/ShiftScheduling/availability/${id}`, data),
  deleteAvailability: (id) =>
    api.delete(`/ShiftScheduling/availability/${id}`),

  // Shift Swap Requests
  getSwapRequests: (params = {}) =>
    api.get("/ShiftScheduling/swap-requests", { params }),
  createSwapRequest: (data) =>
    api.post("/ShiftScheduling/swap-requests", data),
  respondToSwapRequest: (id, data) =>
    api.post(`/ShiftScheduling/swap-requests/${id}/respond`, data),
  approveSwapRequest: (id, reviewComments = "") =>
    api.post(`/ShiftScheduling/swap-requests/${id}/approve`, { reviewComments }),
  rejectSwapRequest: (id, reviewComments) =>
    api.post(`/ShiftScheduling/swap-requests/${id}/reject`, { reviewComments }),
  cancelSwapRequest: (id) =>
    api.post(`/ShiftScheduling/swap-requests/${id}/cancel`),

  // Shift Change Requests
  getChangeRequests: (params = {}) =>
    api.get("/ShiftScheduling/change-requests", { params }),
  createChangeRequest: (data) =>
    api.post("/ShiftScheduling/change-requests", data),
  approveChangeRequest: (id, reviewComments = "") =>
    api.post(`/ShiftScheduling/change-requests/${id}/approve`, { reviewComments }),
  rejectChangeRequest: (id, reviewComments) =>
    api.post(`/ShiftScheduling/change-requests/${id}/reject`, { reviewComments }),
  cancelChangeRequest: (id) =>
    api.post(`/ShiftScheduling/change-requests/${id}/cancel`),

  // Attendance Comparison
  getAttendanceComparison: (params = {}) =>
    api.get("/ShiftScheduling/attendance-comparison", { params }),

  // Overtime
  getOvertimeRecords: (params = {}) =>
    api.get("/ShiftScheduling/overtime", { params }),
  generateOvertimeCandidates: (params = {}) =>
    api.post("/ShiftScheduling/overtime/generate", null, { params }),
  approveOvertime: (id, reviewComments = "") =>
    api.post(`/ShiftScheduling/overtime/${id}/approve`, { reviewComments }),
  rejectOvertime: (id, reviewComments) =>
    api.post(`/ShiftScheduling/overtime/${id}/reject`, { reviewComments }),
  getOvertimePayrollSummary: (params = {}) =>
    api.get("/ShiftScheduling/overtime/payroll-summary", { params }),

  // Reports & CSV Export
  getSummaryReport: (params = {}) =>
    api.get("/ShiftScheduling/reports/summary", { params }),
  getCoverageReport: (params = {}) =>
    api.get("/ShiftScheduling/reports/coverage", { params }),
  getAttendanceReport: (params = {}) =>
    api.get("/ShiftScheduling/reports/attendance", { params }),
  getOvertimeReport: (params = {}) =>
    api.get("/ShiftScheduling/reports/overtime", { params }),
  exportReportCsv: (params = {}) =>
    api.get("/ShiftScheduling/reports/export/csv", {
      params,
      responseType: "blob"
    })
};

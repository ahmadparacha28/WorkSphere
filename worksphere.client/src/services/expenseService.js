import api from "./api";

export const expenseService = {
  getCategories: (includeInactive = false) =>
    api.get("/Expense/categories", { params: { includeInactive } }),
  getExpenses: (params = {}) => api.get("/Expense", { params }),
  getExpense: (id) => api.get(`/Expense/${id}`),
  createExpense: (data) => api.post("/Expense", data),
  updateExpense: (id, data) => api.put(`/Expense/${id}`, data),
  submitExpense: (id) => api.post(`/Expense/${id}/submit`),
  resubmitExpense: (id) => api.post(`/Expense/${id}/resubmit`),
  cancelExpense: (id) => api.post(`/Expense/${id}/cancel`),
  deleteExpense: (id) => api.delete(`/Expense/${id}`),
  getAttachments: (id) => api.get(`/Expense/${id}/attachments`),
  uploadAttachment: (id, file) => {
    const formData = new FormData();
    formData.append("file", file);
    return api.post(`/Expense/${id}/attachments`, formData, {
      headers: { "Content-Type": "multipart/form-data" }
    });
  },
  deleteAttachment: (attachmentId) =>
    api.delete(`/Expense/attachments/${attachmentId}`),
  downloadAttachment: (attachmentId) =>
    api.get(`/Expense/attachments/${attachmentId}`, {
      responseType: "blob"
    }),
  getApprovalQueue: (params = {}) =>
    api.get("/Expense/approvals", { params }),
  getApprovalHistory: (id) =>
    api.get(`/Expense/${id}/approval-history`),
  approveExpense: (id, data) =>
    api.post(`/Expense/${id}/approve`, data),
  rejectExpense: (id, data) =>
    api.post(`/Expense/${id}/reject`, data),
  requestExpenseInfo: (id, data) =>
    api.post(`/Expense/${id}/request-info`, data),
  getPayments: (params = {}) =>
    api.get("/Expense/payments", { params }),
  getExpensePayments: (id) => api.get(`/Expense/${id}/payments`),
  processPayment: (id, data) =>
    api.post(`/Expense/${id}/payments`, data),
  createCategory: (data) =>
    api.post("/Expense/categories", data),
  updateCategory: (id, data) =>
    api.put(`/Expense/categories/${id}`, data),
  deleteCategory: (id) =>
    api.delete(`/Expense/categories/${id}`),
  getReportSummary: (params = {}) =>
    api.get("/Expense/reports/summary", { params }),
  getMonthlyReport: (params = {}) =>
    api.get("/Expense/reports/monthly", { params }),
  getDepartmentReport: (params = {}) =>
    api.get("/Expense/reports/department", { params }),
  getCategoryReport: (params = {}) =>
    api.get("/Expense/reports/category", { params }),
  getEmployeeReport: (params = {}) =>
    api.get("/Expense/reports/employee", { params }),
  exportExpenseCsv: (params = {}) =>
    api.get("/Expense/reports/export/csv", {
      params,
      responseType: "blob"
    })
};

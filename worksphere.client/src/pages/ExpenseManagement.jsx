import { useEffect, useState } from "react";
import {
  LayoutDashboard,
  ClipboardCheck,
  Wallet,
  Tags,
  RefreshCw,
  CheckCircle,
  XCircle,
  MessageCircle,
  BarChart3,
  Download
} from "lucide-react";
import {
  BarChart,
  Bar,
  XAxis,
  YAxis,
  Tooltip,
  ResponsiveContainer
} from "recharts";
import { useAuth } from "../context/AuthContext";
import { expenseService } from "../services/expenseService";
import "./Expenses.css";

function getError(error, fallback) {
  const data = error.response?.data;
  if (typeof data === "string") return data;
  if (data?.message) return data.message;
  if (data?.errors) return Object.values(data.errors).flat().join(" ");
  return fallback;
}

function formatDate(value) {
  if (!value) return "—";
  return new Date(value).toLocaleDateString("en-GB", {
    day: "2-digit",
    month: "short",
    year: "numeric"
  });
}

export default function ExpenseManagement() {
  const { user } = useAuth();
  const roles = (user?.roles || []).map(role => role.toLowerCase());
  const isReviewer = roles.includes("admin") || roles.includes("hr");
  const isFinance = roles.includes("admin") || roles.includes("finance");
  const isAdmin = roles.includes("admin");
  const canReport = isAdmin || roles.includes("hr") || roles.includes("finance");

  const [activeTab, setActiveTab] = useState(
    isReviewer ? "Approvals" : isFinance ? "Payments" : "Dashboard"
  );
  const [expenses, setExpenses] = useState([]);
  const [queue, setQueue] = useState([]);
  const [queueSummary, setQueueSummary] = useState({});
  const [payments, setPayments] = useState([]);
  const [categories, setCategories] = useState([]);
  const [reportSummary, setReportSummary] = useState({});
  const [monthlyReport, setMonthlyReport] = useState([]);
  const [categoryReport, setCategoryReport] = useState([]);
  const [categoryModal, setCategoryModal] = useState(null);
  const [categoryForm, setCategoryForm] = useState({
    name: "",
    description: "",
    maximumAllowedAmount: "",
    requiresReceipt: false,
    isActive: true
  });
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [decisionModal, setDecisionModal] = useState(null);
  const [decisionType, setDecisionType] = useState("approve");
  const [comments, setComments] = useState("");
  const [paymentModal, setPaymentModal] = useState(null);
  const [payment, setPayment] = useState({
    amountPaid: "",
    paymentDate: new Date().toISOString().slice(0, 10),
    paymentMethod: "Bank Transfer",
    transactionReference: "",
    paymentNotes: ""
  });

  const loadDashboard = async () => {
    const result = await expenseService.getExpenses({ pageSize: 100 });
    setExpenses(result.data.data || []);
  };

  const loadApprovals = async () => {
    const result = await expenseService.getApprovalQueue({ pageSize: 100 });
    setQueue(result.data.data || []);
    setQueueSummary(result.data);
  };

  const loadPayments = async () => {
    const result = await expenseService.getPayments({ pageSize: 100 });
    setPayments(result.data.data || []);
  };

  const loadCategories = async () => {
    const result = await expenseService.getCategories(true);
    setCategories(Array.isArray(result.data) ? result.data : []);
  };

  const loadReports = async () => {
    const [summary, monthly, categories] = await Promise.all([
      expenseService.getReportSummary(),
      expenseService.getMonthlyReport(),
      expenseService.getCategoryReport()
    ]);
    setReportSummary(summary.data);
    setMonthlyReport(monthly.data.map(item => ({
      name: `${item.year}-${String(item.month).padStart(2, "0")}`,
      amount: Number(item.amount)
    })));
    setCategoryReport(categories.data.map(item => ({
      name: item.name,
      amount: Number(item.amount)
    })));
  };

  const load = async () => {
    try {
      setLoading(true);
      setError("");
      await Promise.all([
        loadDashboard(),
        isReviewer ? loadApprovals() : Promise.resolve(),
        isFinance ? loadPayments() : Promise.resolve(),
        isAdmin ? loadCategories() : Promise.resolve(),
        canReport ? loadReports() : Promise.resolve()
      ]);
    } catch (err) {
      setError(getError(err, "Unable to load expense management data."));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const exportCsv = async () => {
    try {
      const result = await expenseService.exportExpenseCsv();
      const url = window.URL.createObjectURL(result.data);
      const link = document.createElement("a");
      link.href = url;
      link.download = "expense-report.csv";
      document.body.appendChild(link);
      link.click();
      link.remove();
      window.setTimeout(() => window.URL.revokeObjectURL(url), 60000);
    } catch (err) {
      setError(getError(err, "Unable to export the expense report."));
    }
  };

  const openDecision = (expense, type) => {
    setDecisionModal(expense);
    setDecisionType(type);
    setComments("");
  };

  const submitDecision = async () => {
    try {
      setError("");
      setNotice("");
      if (decisionType === "approve") {
        await expenseService.approveExpense(decisionModal.id, { comments });
      } else if (decisionType === "reject") {
        await expenseService.rejectExpense(decisionModal.id, {
          comments,
          rejectionReason: comments || "Rejected by reviewer"
        });
      } else {
        if (!comments.trim()) throw new Error("Please enter information requested from the employee.");
        await expenseService.requestExpenseInfo(decisionModal.id, { comments });
      }
      setDecisionModal(null);
      setNotice("Expense decision recorded.");
      await load();
    } catch (err) {
      setError(getError(err, "Unable to record the expense decision."));
    }
  };

  const openCategory = (category = null) => {
    setCategoryModal(category || {});
    setCategoryForm(category ? {
      name: category.name,
      description: category.description || "",
      maximumAllowedAmount: category.maximumAllowedAmount || "",
      requiresReceipt: category.requiresReceipt,
      isActive: category.isActive
    } : {
      name: "",
      description: "",
      maximumAllowedAmount: "",
      requiresReceipt: false,
      isActive: true
    });
  };

  const submitCategory = async () => {
    try {
      setError("");
      setNotice("");
      const payload = {
        ...categoryForm,
        maximumAllowedAmount: categoryForm.maximumAllowedAmount
          ? Number(categoryForm.maximumAllowedAmount)
          : null
      };
      if (categoryModal?.id) {
        await expenseService.updateCategory(categoryModal.id, payload);
      } else {
        await expenseService.createCategory(payload);
      }
      setCategoryModal(null);
      setNotice("Expense category saved.");
      await loadCategories();
    } catch (err) {
      setError(getError(err, "Unable to save the expense category."));
    }
  };

  const deactivateCategory = async (category) => {
    if (!window.confirm(`Deactivate ${category.name}?`)) return;
    try {
      await expenseService.deleteCategory(category.id);
      setNotice("Expense category updated.");
      await loadCategories();
    } catch (err) {
      setError(getError(err, "Unable to update the expense category."));
    }
  };

  const openPayment = (expense) => {
    setPaymentModal(expense);
    setPayment({
      amountPaid: String(expense.remainingAmount || expense.approvedAmount || ""),
      paymentDate: new Date().toISOString().slice(0, 10),
      paymentMethod: "Bank Transfer",
      transactionReference: "",
      paymentNotes: ""
    });
  };

  const submitPayment = async () => {
    try {
      setError("");
      setNotice("");
      await expenseService.processPayment(paymentModal.expenseId, {
        ...payment,
        amountPaid: Number(payment.amountPaid)
      });
      setPaymentModal(null);
      setNotice("Reimbursement recorded.");
      await load();
    } catch (err) {
      setError(getError(err, "Unable to record the reimbursement."));
    }
  };

  const pendingCount = expenses.filter(expense =>
    ["Submitted", "UnderReview", "MoreInformationRequired"].includes(expense.status)
  ).length;
  const approvedCount = expenses.filter(expense =>
    ["Approved", "PaymentPending", "PartiallyPaid", "Paid"].includes(expense.status)
  ).length;
  const reimbursed = expenses.reduce((sum, expense) => sum + Number(expense.amountPaid || 0), 0);

  return (
    <div className="expense-module">
      <div className="expense-heading">
        <div>
          <span className="expense-eyebrow">EXPENSE MANAGEMENT</span>
          <h2>Expense Operations</h2>
          <p>Review claims and manage reimbursements.</p>
        </div>
        <button className="expense-icon-button" onClick={load} title="Refresh">
          <RefreshCw size={16} />
        </button>
      </div>

      {error && <div className="expense-alert error">{error}</div>}
      {notice && <div className="expense-alert success">{notice}</div>}

      <div className="expense-tabs">
        <button className={activeTab === "Dashboard" ? "active" : ""} onClick={() => setActiveTab("Dashboard")}>
          <LayoutDashboard size={16} /> Dashboard
        </button>
        {isReviewer && (
          <button className={activeTab === "Approvals" ? "active" : ""} onClick={() => setActiveTab("Approvals")}>
            <ClipboardCheck size={16} /> Approvals
          </button>
        )}
        {isFinance && (
          <button className={activeTab === "Payments" ? "active" : ""} onClick={() => setActiveTab("Payments")}>
            <Wallet size={16} /> Reimbursements
          </button>
        )}
        {isAdmin && (
          <button className={activeTab === "Categories" ? "active" : ""} onClick={() => setActiveTab("Categories")}>
            <Tags size={16} /> Categories
          </button>
        )}
        {canReport && (
          <button className={activeTab === "Reports" ? "active" : ""} onClick={() => setActiveTab("Reports")}>
            <BarChart3 size={16} /> Reports
          </button>
        )}
      </div>

      {loading ? (
        <div className="expense-empty">Loading expense operations...</div>
      ) : (
        <>
          {activeTab === "Dashboard" && (
            <div className="expense-dashboard">
              <div className="expense-stats">
                <div><span>Total Expenses</span><strong>{expenses.length}</strong></div>
                <div><span>Pending Claims</span><strong>{pendingCount}</strong></div>
                <div><span>Approved Claims</span><strong>{approvedCount}</strong></div>
                <div><span>Total Reimbursed</span><strong>{reimbursed.toFixed(2)}</strong></div>
              </div>
              <section className="expense-panel">
                <div className="expense-panel-heading"><h3>Recent Expense Activity</h3></div>
                {expenses.length === 0 ? (
                  <div className="expense-empty">No expense activity available.</div>
                ) : (
                  <div className="expense-table-scroll">
                    <table className="expense-table">
                      <thead>
                        <tr><th>ID</th><th>Employee</th><th>Category</th><th>Amount</th><th>Status</th><th>Date</th></tr>
                      </thead>
                      <tbody>
                        {expenses.slice(0, 10).map(expense => (
                          <tr key={expense.id}>
                            <td>#{expense.id}</td><td>{expense.employeeName}</td><td>{expense.categoryName}</td>
                            <td>{expense.currency} {Number(expense.amount).toFixed(2)}</td>
                            <td>{expense.status}</td><td>{formatDate(expense.expenseDate)}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </section>
            </div>
          )}

          {activeTab === "Approvals" && isReviewer && (
            <section className="expense-panel">
              <div className="expense-panel-heading">
                <div>
                  <h3>Approval Queue</h3>
                  <p>{queueSummary.pendingRequests || 0} pending · {queueSummary.awaitingAmount || 0} awaiting review</p>
                </div>
              </div>
              {queue.length === 0 ? (
                <div className="expense-empty">No expense claims require review.</div>
              ) : (
                <div className="expense-table-scroll">
                  <table className="expense-table">
                    <thead>
                      <tr><th>ID</th><th>Employee</th><th>Department</th><th>Category</th><th>Amount</th><th>Status</th><th>Actions</th></tr>
                    </thead>
                    <tbody>
                      {queue.map(expense => (
                        <tr key={expense.id}>
                          <td>#{expense.id}</td><td>{expense.employeeName}</td><td>{expense.departmentName}</td>
                          <td>{expense.categoryName}</td><td>{expense.currency} {Number(expense.amount).toFixed(2)}</td><td>{expense.status}</td>
                          <td className="expense-actions">
                            {["Submitted", "UnderReview"].includes(expense.status) && (
                              <>
                                <button onClick={() => openDecision(expense, "approve")} title="Approve"><CheckCircle size={15} /></button>
                                <button onClick={() => openDecision(expense, "reject")} title="Reject"><XCircle size={15} /></button>
                                <button onClick={() => openDecision(expense, "request")} title="Request information"><MessageCircle size={15} /></button>
                              </>
                            )}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          )}

          {activeTab === "Payments" && isFinance && (
            <section className="expense-panel">
              <div className="expense-panel-heading"><h3>Reimbursement Processing</h3></div>
              {payments.length === 0 ? (
                <div className="expense-empty">No approved reimbursements available.</div>
              ) : (
                <div className="expense-table-scroll">
                  <table className="expense-table">
                    <thead>
                      <tr><th>Expense</th><th>Employee</th><th>Approved</th><th>Paid</th><th>Remaining</th><th>Status</th><th>Action</th></tr>
                    </thead>
                    <tbody>
                      {payments.map(payment => (
                        <tr key={payment.expenseId}>
                          <td>#{payment.expenseId}</td><td>{payment.employeeName}</td>
                          <td>{Number(payment.approvedAmount).toFixed(2)}</td>
                          <td>{Number(payment.amountPaid).toFixed(2)}</td>
                          <td>{Number(payment.remainingAmount).toFixed(2)}</td>
                          <td>{payment.status}</td>
                          <td>
                            {payment.status !== "Paid" && (
                              <button className="expense-table-button" onClick={() => openPayment(payment)}>Record Payment</button>
                            )}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          )}

          {activeTab === "Categories" && isAdmin && (
            <section className="expense-panel">
              <div className="expense-panel-heading">
                <h3>Expense Categories</h3>
                <button className="expense-primary" onClick={() => openCategory()}>
                  <Tags size={15} /> Add Category
                </button>
              </div>
              <div className="expense-table-scroll">
                <table className="expense-table">
                  <thead><tr><th>Name</th><th>Description</th><th>Receipt Required</th><th>Maximum</th><th>Status</th><th>Actions</th></tr></thead>
                  <tbody>
                    {categories.map(category => (
                      <tr key={category.id}>
                        <td>{category.name}</td><td>{category.description}</td>
                        <td>{category.requiresReceipt ? "Yes" : "No"}</td>
                        <td>{category.maximumAllowedAmount ? Number(category.maximumAllowedAmount).toFixed(2) : "—"}</td>
                        <td>{category.isActive ? "Active" : "Inactive"}</td>
                        <td className="expense-actions">
                          <button onClick={() => openCategory(category)} title="Edit category">Edit</button>
                          {category.isActive && (
                            <button onClick={() => deactivateCategory(category)} title="Deactivate category">Deactivate</button>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </section>
          )}

          {activeTab === "Reports" && canReport && (
            <div className="expense-dashboard">
              <div className="expense-stats">
                <div><span>Total Expense Amount</span><strong>{Number(reportSummary.totalAmount || 0).toFixed(2)}</strong></div>
                <div><span>Approved Claims</span><strong>{reportSummary.approvedCount ?? 0}</strong></div>
                <div><span>Pending Reimbursement</span><strong>{Number(reportSummary.pendingReimbursement || 0).toFixed(2)}</strong></div>
                <div><span>Completed Reimbursement</span><strong>{Number(reportSummary.completedReimbursement || 0).toFixed(2)}</strong></div>
              </div>
              <div className="expense-report-actions">
                <button className="expense-primary" onClick={exportCsv}>
                  <Download size={16} /> Export CSV
                </button>
              </div>
              <section className="expense-panel expense-chart-panel">
                <div className="expense-panel-heading"><h3>Monthly Expense Trend</h3></div>
                <div className="expense-chart">
                  <ResponsiveContainer width="100%" height={260}>
                    <BarChart data={monthlyReport}>
                      <XAxis dataKey="name" />
                      <YAxis />
                      <Tooltip />
                      <Bar dataKey="amount" fill="#6366f1" radius={[4, 4, 0, 0]} />
                    </BarChart>
                  </ResponsiveContainer>
                </div>
              </section>
              <section className="expense-panel expense-chart-panel">
                <div className="expense-panel-heading"><h3>Expenses by Category</h3></div>
                <div className="expense-chart">
                  <ResponsiveContainer width="100%" height={260}>
                    <BarChart data={categoryReport} layout="vertical">
                      <XAxis type="number" />
                      <YAxis type="category" dataKey="name" width={150} />
                      <Tooltip />
                      <Bar dataKey="amount" fill="#14b8a6" radius={[0, 4, 4, 0]} />
                    </BarChart>
                  </ResponsiveContainer>
                </div>
              </section>
            </div>
          )}
        </>
      )}

      {categoryModal !== null && (
        <div className="expense-modal-overlay" onClick={() => setCategoryModal(null)}>
          <div className="expense-modal small" onClick={event => event.stopPropagation()}>
            <div className="expense-modal-heading">
              <h3>{categoryModal?.id ? "Edit Category" : "Add Category"}</h3>
              <button onClick={() => setCategoryModal(null)}>×</button>
            </div>
            <div className="expense-form-grid">
              <label className="expense-full">Name<input value={categoryForm.name}
                onChange={e => setCategoryForm({ ...categoryForm, name: e.target.value })} /></label>
              <label className="expense-full">Description<textarea rows={3} value={categoryForm.description}
                onChange={e => setCategoryForm({ ...categoryForm, description: e.target.value })} /></label>
              <label>Maximum Amount<input type="number" step="0.01" value={categoryForm.maximumAllowedAmount}
                onChange={e => setCategoryForm({ ...categoryForm, maximumAllowedAmount: e.target.value })} /></label>
              <label>Requires Receipt
                <select value={categoryForm.requiresReceipt ? "yes" : "no"}
                  onChange={e => setCategoryForm({ ...categoryForm, requiresReceipt: e.target.value === "yes" })}>
                  <option value="no">No</option><option value="yes">Yes</option>
                </select>
              </label>
            </div>
            <div className="expense-modal-actions">
              <button onClick={() => setCategoryModal(null)}>Cancel</button>
              <button className="expense-primary" onClick={submitCategory}>Save Category</button>
            </div>
          </div>
        </div>
      )}

      {decisionModal && (
        <div className="expense-modal-overlay" onClick={() => setDecisionModal(null)}>
          <div className="expense-modal small" onClick={event => event.stopPropagation()}>
            <div className="expense-modal-heading">
              <h3>{decisionType === "approve" ? "Approve Expense" : decisionType === "reject" ? "Reject Expense" : "Request Information"}</h3>
              <button onClick={() => setDecisionModal(null)}>×</button>
            </div>
            <label className="expense-full">
              Reviewer Comments
              <textarea rows={4} value={comments} onChange={e => setComments(e.target.value)} />
            </label>
            <div className="expense-modal-actions">
              <button onClick={() => setDecisionModal(null)}>Cancel</button>
              <button className="expense-primary" onClick={submitDecision}>Submit Decision</button>
            </div>
          </div>
        </div>
      )}

      {paymentModal && (
        <div className="expense-modal-overlay" onClick={() => setPaymentModal(null)}>
          <div className="expense-modal small" onClick={event => event.stopPropagation()}>
            <div className="expense-modal-heading">
              <h3>Record Reimbursement</h3>
              <button onClick={() => setPaymentModal(null)}>×</button>
            </div>
            <div className="expense-form-grid">
              <label>Amount<input type="number" step="0.01" value={payment.amountPaid}
                onChange={e => setPayment({ ...payment, amountPaid: e.target.value })} /></label>
              <label>Payment Date<input type="date" value={payment.paymentDate}
                onChange={e => setPayment({ ...payment, paymentDate: e.target.value })} /></label>
              <label>Payment Method
                <select value={payment.paymentMethod}
                  onChange={e => setPayment({ ...payment, paymentMethod: e.target.value })}>
                  <option>Bank Transfer</option><option>Cash</option><option>Other</option>
                </select>
              </label>
              <label>Transaction Reference<input value={payment.transactionReference}
                onChange={e => setPayment({ ...payment, transactionReference: e.target.value })} /></label>
              <label className="expense-full">Notes<textarea rows={3} value={payment.paymentNotes}
                onChange={e => setPayment({ ...payment, paymentNotes: e.target.value })} /></label>
            </div>
            <div className="expense-modal-actions">
              <button onClick={() => setPaymentModal(null)}>Cancel</button>
              <button className="expense-primary" onClick={submitPayment}>Record Payment</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

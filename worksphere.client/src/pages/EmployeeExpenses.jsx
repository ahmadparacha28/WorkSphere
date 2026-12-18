import { useEffect, useState } from "react";
import {
  Plus,
  ReceiptText,
  Upload,
  Eye,
  Pencil,
  XCircle,
  RefreshCw
} from "lucide-react";
import { expenseService } from "../services/expenseService";
import "./Expenses.css";

const emptyForm = {
  categoryId: "",
  amount: "",
  currency: "USD",
  expenseDate: new Date().toISOString().slice(0, 10),
  merchantName: "",
  businessPurpose: "",
  description: ""
};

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

function statusClass(status) {
  return String(status || "").replace(/([A-Z])/g, "-$1").toLowerCase().replace(/^-/, "");
}

export default function EmployeeExpenses() {
  const [expenses, setExpenses] = useState([]);
  const [categories, setCategories] = useState([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [modalOpen, setModalOpen] = useState(false);
  const [detail, setDetail] = useState(null);
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(emptyForm);
  const [files, setFiles] = useState([]);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  const load = async () => {
    try {
      setLoading(true);
      setError("");
      const [expenseResult, categoryResult] = await Promise.all([
        expenseService.getExpenses({ pageSize: 100 }),
        expenseService.getCategories(false)
      ]);
      setExpenses(expenseResult.data.data || []);
      setCategories(Array.isArray(categoryResult.data) ? categoryResult.data : []);
    } catch (err) {
      setError(getError(err, "Unable to load expenses."));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    load();
  }, []);

  const openCreate = () => {
    setEditingId(null);
    setForm(emptyForm);
    setFiles([]);
    setModalOpen(true);
  };

  const openEdit = (expense) => {
    setEditingId(expense.id);
    setForm({
      categoryId: expense.categoryId,
      amount: expense.amount,
      currency: expense.currency,
      expenseDate: expense.expenseDate?.slice(0, 10),
      merchantName: expense.merchantName,
      businessPurpose: expense.businessPurpose,
      description: expense.description
    });
    setFiles([]);
    setModalOpen(true);
  };

  const saveExpense = async (submit) => {
    try {
      setSaving(true);
      setError("");
      setNotice("");
      const category = categories.find(item => item.id === Number(form.categoryId));
      if (!category) throw new Error("Please select an expense category.");
      if (category.requiresReceipt && files.length === 0 && editingId == null) {
        throw new Error("A receipt is required for this expense category.");
      }

      const payload = {
        ...form,
        categoryId: Number(form.categoryId),
        amount: Number(form.amount)
      };

      let id = editingId;
      if (id) {
        await expenseService.updateExpense(id, payload);
      } else {
        const result = await expenseService.createExpense(payload);
        id = result.data.expenseId;
      }

      for (const file of files) {
        await expenseService.uploadAttachment(id, file);
      }

      if (submit) {
        await expenseService.submitExpense(id);
      }

      setModalOpen(false);
      setNotice(submit ? "Expense submitted successfully." : "Expense draft saved.");
      await load();
    } catch (err) {
      setError(getError(err, err.message || "Unable to save the expense."));
    } finally {
      setSaving(false);
    }
  };

  const cancelExpense = async (expense) => {
    if (!window.confirm(`Cancel expense #${expense.id}?`)) return;
    try {
      await expenseService.cancelExpense(expense.id);
      setNotice("Expense cancelled.");
      await load();
    } catch (err) {
      setError(getError(err, "Unable to cancel the expense."));
    }
  };

  const viewDetail = async (expense) => {
    try {
      const [detailResult, attachmentsResult, historyResult, paymentsResult] =
        await Promise.all([
          expenseService.getExpense(expense.id),
          expenseService.getAttachments(expense.id),
          expenseService.getApprovalHistory(expense.id),
          expenseService.getExpensePayments(expense.id)
        ]);
      setDetail({
        expense: detailResult.data,
        attachments: attachmentsResult.data,
        history: historyResult.data,
        payments: paymentsResult.data
      });
    } catch (err) {
      setError(getError(err, "Unable to load expense details."));
    }
  };

  const downloadReceipt = async (attachmentId) => {
    try {
      const result = await expenseService.downloadAttachment(attachmentId);
      const url = window.URL.createObjectURL(result.data);
      window.open(url, "_blank", "noopener,noreferrer");
      window.setTimeout(() => window.URL.revokeObjectURL(url), 60000);
    } catch (err) {
      setError(getError(err, "Unable to open the receipt."));
    }
  };

  return (
    <div className="expense-module">
      <div className="expense-heading">
        <div>
          <span className="expense-eyebrow">EMPLOYEE EXPENSES</span>
          <h2>My Expenses</h2>
          <p>Submit claims and track reimbursement status.</p>
        </div>
        <button className="expense-primary" onClick={openCreate}>
          <Plus size={17} /> New Expense
        </button>
      </div>

      {error && <div className="expense-alert error">{error}</div>}
      {notice && <div className="expense-alert success">{notice}</div>}

      <section className="expense-panel">
        <div className="expense-panel-heading">
          <h3>Expense History</h3>
          <button className="expense-icon-button" onClick={load} title="Refresh">
            <RefreshCw size={16} />
          </button>
        </div>

        {loading ? (
          <div className="expense-empty">Loading expenses...</div>
        ) : expenses.length === 0 ? (
          <div className="expense-empty">
            <ReceiptText size={38} />
            <h3>No expenses yet</h3>
            <p>Create your first business expense claim.</p>
          </div>
        ) : (
          <div className="expense-table-scroll">
            <table className="expense-table">
              <thead>
                <tr>
                  <th>ID</th>
                  <th>Category</th>
                  <th>Description</th>
                  <th>Amount</th>
                  <th>Expense Date</th>
                  <th>Status</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {expenses.map(expense => (
                  <tr key={expense.id}>
                    <td>#{expense.id}</td>
                    <td>{expense.categoryName}</td>
                    <td>{expense.description}</td>
                    <td>{expense.currency} {Number(expense.amount).toFixed(2)}</td>
                    <td>{formatDate(expense.expenseDate)}</td>
                    <td>
                      <span className={`expense-status ${statusClass(expense.status)}`}>
                        {expense.status}
                      </span>
                    </td>
                    <td className="expense-actions">
                      <button onClick={() => viewDetail(expense)} title="View details">
                        <Eye size={15} />
                      </button>
                      {(expense.status === "Draft" || expense.status === "MoreInformationRequired") && (
                        <>
                          <button onClick={() => openEdit(expense)} title="Edit expense">
                            <Pencil size={15} />
                          </button>
                          {expense.status !== "MoreInformationRequired" && (
                            <button onClick={() => cancelExpense(expense)} title="Cancel expense">
                              <XCircle size={15} />
                            </button>
                          )}
                        </>
                      )}
                      {expense.status === "Submitted" && (
                        <button onClick={() => cancelExpense(expense)} title="Cancel request">
                          <XCircle size={15} />
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>

      {modalOpen && (
        <div className="expense-modal-overlay" onClick={() => !saving && setModalOpen(false)}>
          <div className="expense-modal" onClick={event => event.stopPropagation()}>
            <div className="expense-modal-heading">
              <div>
                <h3>{editingId ? "Edit Expense" : "Submit Expense"}</h3>
                <p>Provide the claim details and supporting receipt.</p>
              </div>
              <button onClick={() => setModalOpen(false)} disabled={saving}>×</button>
            </div>
            <div className="expense-form-grid">
              <label>
                Category
                <select value={form.categoryId} onChange={e => setForm({ ...form, categoryId: e.target.value })}>
                  <option value="">Select category</option>
                  {categories.map(category => (
                    <option key={category.id} value={category.id}>
                      {category.name}{category.requiresReceipt ? " (Receipt required)" : ""}
                    </option>
                  ))}
                </select>
              </label>
              <label>
                Amount
                <input type="number" min="0.01" step="0.01" value={form.amount}
                  onChange={e => setForm({ ...form, amount: e.target.value })} />
              </label>
              <label>
                Currency
                <input value={form.currency} maxLength={3}
                  onChange={e => setForm({ ...form, currency: e.target.value.toUpperCase() })} />
              </label>
              <label>
                Expense Date
                <input type="date" value={form.expenseDate}
                  onChange={e => setForm({ ...form, expenseDate: e.target.value })} />
              </label>
              <label>
                Merchant / Vendor
                <input value={form.merchantName}
                  onChange={e => setForm({ ...form, merchantName: e.target.value })} />
              </label>
              <label>
                Business Purpose
                <input value={form.businessPurpose}
                  onChange={e => setForm({ ...form, businessPurpose: e.target.value })} />
              </label>
              <label className="expense-full">
                Description
                <textarea rows={3} value={form.description}
                  onChange={e => setForm({ ...form, description: e.target.value })} />
              </label>
              <label className="expense-full">
                Receipt or Invoice
                <input type="file" accept=".pdf,.jpg,.jpeg,.png"
                  multiple onChange={e => setFiles(Array.from(e.target.files || []))} />
              </label>
            </div>
            <div className="expense-modal-actions">
              <button onClick={() => setModalOpen(false)} disabled={saving}>Cancel</button>
              <button className="expense-secondary" onClick={() => saveExpense(false)} disabled={saving}>
                Save Draft
              </button>
              <button className="expense-primary" onClick={() => saveExpense(true)} disabled={saving}>
                <Upload size={16} /> Submit Expense
              </button>
            </div>
          </div>
        </div>
      )}

      {detail && (
        <div className="expense-modal-overlay" onClick={() => setDetail(null)}>
          <div className="expense-detail-modal" onClick={event => event.stopPropagation()}>
            <div className="expense-modal-heading">
              <div>
                <h3>Expense #{detail.expense.id}</h3>
                <p>{detail.expense.categoryName} · {detail.expense.status}</p>
              </div>
              <button onClick={() => setDetail(null)}>×</button>
            </div>
            <div className="expense-detail-grid">
              <div><span>Amount</span><strong>{detail.expense.currency} {Number(detail.expense.amount).toFixed(2)}</strong></div>
              <div><span>Expense Date</span><strong>{formatDate(detail.expense.expenseDate)}</strong></div>
              <div><span>Merchant</span><strong>{detail.expense.merchantName || "—"}</strong></div>
              <div><span>Purpose</span><strong>{detail.expense.businessPurpose || "—"}</strong></div>
            </div>
            <h4>Receipts</h4>
            {detail.attachments.length === 0 ? (
              <p className="expense-muted">No receipts uploaded.</p>
            ) : detail.attachments.map(attachment => (
              <button className="expense-file-link" key={attachment.id}
                onClick={() => downloadReceipt(attachment.id)}>
                <ReceiptText size={16} /> {attachment.originalFileName}
              </button>
            ))}
            <h4>Approval History</h4>
            {detail.history.length === 0 ? (
              <p className="expense-muted">No approval decisions yet.</p>
            ) : detail.history.map(item => (
              <div className="expense-history-item" key={item.id}>
                <strong>{item.decision}</strong>
                <span>{item.reviewerName} · {formatDate(item.reviewedAt)}</span>
                {item.comments && <p>{item.comments}</p>}
              </div>
            ))}
            <h4>Payment History</h4>
            {detail.payments.data?.length ? detail.payments.data.map(payment => (
              <div className="expense-history-item" key={payment.id}>
                <strong>{payment.paymentMethod} · {Number(payment.amountPaid).toFixed(2)}</strong>
                <span>{formatDate(payment.paymentDate)} · {payment.transactionReference || "No reference"}</span>
              </div>
            )) : <p className="expense-muted">No reimbursements recorded.</p>}
          </div>
        </div>
      )}
    </div>
  );
}

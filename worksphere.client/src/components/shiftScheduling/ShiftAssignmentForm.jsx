import { useEffect, useState } from "react";
import { AlertTriangle, Eye } from "lucide-react";
import { shiftSchedulingService } from "../../services/shiftSchedulingService";
import { WEEKDAYS, formatDate, formatTime, getErrorMessage, toDateInput } from "./shiftUtils";

function ShiftAssignmentForm({
  editingAssignment,
  employees = [],
  departments = [],
  templates = [],
  onClose,
  onSaved
}) {
  const isEditing = Boolean(editingAssignment);
  const activeTemplates = templates.filter((t) => t.isActive || t.id === editingAssignment?.shiftTemplateId);

  const [mode, setMode] = useState("single"); // "single" | "bulk"
  const [departmentId, setDepartmentId] = useState("");
  const [employeeId, setEmployeeId] = useState("");
  const [selectedEmployeeIds, setSelectedEmployeeIds] = useState([]);
  const [shiftTemplateId, setShiftTemplateId] = useState("");
  const [shiftDate, setShiftDate] = useState(toDateInput());
  const [endDate, setEndDate] = useState(toDateInput());
  const [recurrenceType, setRecurrenceType] = useState("Weekdays");
  const [daysOfWeek, setDaysOfWeek] = useState([1, 2, 3, 4, 5]);
  const [notes, setNotes] = useState("");
  const [allowOverride, setAllowOverride] = useState(false);
  const [overrideReason, setOverrideReason] = useState("");

  const [preview, setPreview] = useState(null);
  const [conflictCheck, setConflictCheck] = useState(null);
  const [checking, setChecking] = useState(false);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");

  useEffect(() => {
    if (editingAssignment) {
      setMode("single");
      setDepartmentId(String(editingAssignment.departmentId || ""));
      setEmployeeId(String(editingAssignment.employeeId || ""));
      setShiftTemplateId(editingAssignment.shiftTemplateId ? String(editingAssignment.shiftTemplateId) : "");
      setShiftDate(String(editingAssignment.shiftDate).slice(0, 10));
      setNotes(editingAssignment.notes || "");
      setAllowOverride(false);
      setOverrideReason("");
    }
  }, [editingAssignment]);

  const filteredEmployees = departmentId
    ? employees.filter((e) => String(e.departmentId) === departmentId)
    : employees;

  const toggleBulkEmployee = (id) => {
    setSelectedEmployeeIds((prev) =>
      prev.includes(id) ? prev.filter((item) => item !== id) : [...prev, id]
    );
  };

  const toggleWeekday = (day) => {
    setDaysOfWeek((prev) =>
      prev.includes(day) ? prev.filter((item) => item !== day) : [...prev, day]
    );
  };

  const runPreviewOrCheck = async () => {
    setError("");
    setPreview(null);
    setConflictCheck(null);

    try {
      setChecking(true);
      if (mode === "bulk") {
        if (selectedEmployeeIds.length === 0) {
          setError("Select at least one employee to preview.");
          return;
        }
        if (!shiftTemplateId) {
          setError("Select a shift template.");
          return;
        }
        const response = await shiftSchedulingService.previewBulkAssignments({
          departmentId: departmentId ? Number(departmentId) : null,
          employeeIds: selectedEmployeeIds,
          shiftTemplateId: Number(shiftTemplateId),
          startDate: shiftDate,
          endDate,
          recurrenceType: recurrenceType === "None" ? 0 : recurrenceType === "Daily" ? 1 : recurrenceType === "Weekdays" ? 2 : recurrenceType === "Weekly" ? 3 : 4,
          daysOfWeek: recurrenceType === "Weekdays" ? daysOfWeek : [],
          notes
        });
        setPreview(response.data);
      } else {
        if (!employeeId || !shiftTemplateId) {
          setError("Select an employee and a shift template.");
          return;
        }
        const tpl = templates.find((t) => String(t.id) === shiftTemplateId);
        const emp = employees.find((e) => String(e.id) === employeeId);
        const startStr = `${shiftDate}T${String(tpl.startTime).slice(0, 8)}`;
        let endDateStr = shiftDate;
        if (tpl.isOvernight && tpl.endTime <= tpl.startTime) {
          const next = new Date(`${shiftDate}T00:00:00`);
          next.setDate(next.getDate() + 1);
          endDateStr = toDateInput(next);
        }
        const endStr = `${endDateStr}T${String(tpl.endTime).slice(0, 8)}`;

        const response = await shiftSchedulingService.checkConflicts({
          employeeId: Number(employeeId),
          departmentId: departmentId ? Number(departmentId) : Number(emp?.departmentId || 0),
          shiftTemplateId: Number(shiftTemplateId),
          shiftDate,
          scheduledStart: startStr,
          scheduledEnd: endStr,
          breakDurationMinutes: tpl.breakDurationMinutes || 0,
          excludeAssignmentId: editingAssignment?.id || null
        });
        setConflictCheck(response.data);
      }
    } catch (err) {
      setError(getErrorMessage(err, "Unable to validate schedule."));
    } finally {
      setChecking(false);
    }
  };

  const handleSubmit = async (e) => {
    e.preventDefault();
    setError("");

    if (allowOverride && !overrideReason.trim()) {
      setError("Override reason is required when overriding conflicts.");
      return;
    }

    try {
      setSaving(true);
      if (isEditing) {
        await shiftSchedulingService.updateAssignment(editingAssignment.id, {
          employeeId: Number(employeeId),
          departmentId: departmentId ? Number(departmentId) : null,
          shiftTemplateId: shiftTemplateId ? Number(shiftTemplateId) : null,
          shiftDate,
          notes: notes.trim() || null,
          allowOverride,
          overrideReason: allowOverride ? overrideReason.trim() : null
        });
        onSaved("Shift assignment updated successfully.");
      } else if (mode === "bulk") {
        if (selectedEmployeeIds.length === 0) {
          setError("Select at least one employee.");
          return;
        }
        const res = await shiftSchedulingService.createBulkAssignments({
          departmentId: departmentId ? Number(departmentId) : null,
          employeeIds: selectedEmployeeIds,
          shiftTemplateId: Number(shiftTemplateId),
          startDate: shiftDate,
          endDate,
          recurrenceType: recurrenceType === "None" ? 0 : recurrenceType === "Daily" ? 1 : recurrenceType === "Weekdays" ? 2 : recurrenceType === "Weekly" ? 3 : 4,
          daysOfWeek: recurrenceType === "Weekdays" ? daysOfWeek : [],
          notes: notes.trim() || null,
          allowOverride,
          overrideReason: allowOverride ? overrideReason.trim() : null
        });
        onSaved(res.data?.message || "Bulk shift assignments created.");
      } else {
        await shiftSchedulingService.createAssignment({
          employeeId: Number(employeeId),
          departmentId: departmentId ? Number(departmentId) : null,
          shiftTemplateId: shiftTemplateId ? Number(shiftTemplateId) : null,
          shiftDate,
          notes: notes.trim() || null,
          allowOverride,
          overrideReason: allowOverride ? overrideReason.trim() : null
        });
        onSaved("Shift assigned successfully.");
      }
    } catch (err) {
      setError(getErrorMessage(err, "Unable to save shift assignment."));
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="shift-modal-overlay" onClick={() => !saving && onClose()}>
      <div className="shift-modal" onClick={(e) => e.stopPropagation()}>
        <div className="shift-modal-heading">
          <div>
            <h3>{isEditing ? "Edit Shift Assignment" : mode === "bulk" ? "Bulk Schedule Shifts" : "Assign Shift"}</h3>
            <p>Validate conflicts before saving shifts to the roster.</p>
          </div>
          <button type="button" onClick={onClose} disabled={saving}>×</button>
        </div>

        {!isEditing && (
          <div className="shift-tabs" style={{ marginBottom: 14 }}>
            <button type="button" className={mode === "single" ? "active" : ""} onClick={() => { setMode("single"); setPreview(null); }}>
              Individual Assignment
            </button>
            <button type="button" className={mode === "bulk" ? "active" : ""} onClick={() => { setMode("bulk"); setConflictCheck(null); }}>
              Bulk / Recurring Schedule
            </button>
          </div>
        )}

        {error && (
          <div className="shift-alert error">
            <span>{error}</span>
            <button type="button" onClick={() => setError("")}>×</button>
          </div>
        )}

        <form onSubmit={handleSubmit}>
          <div className="shift-form-grid">
            <label>
              Department Filter / Target
              <select value={departmentId} onChange={(e) => setDepartmentId(e.target.value)}>
                <option value="">All / Employee Default</option>
                {departments.map((d) => (
                  <option key={d.id} value={d.id}>{d.name}</option>
                ))}
              </select>
            </label>

            <label>
              Shift Template
              <select value={shiftTemplateId} onChange={(e) => setShiftTemplateId(e.target.value)} required>
                <option value="">Select template...</option>
                {activeTemplates.map((t) => (
                  <option key={t.id} value={t.id}>
                    {t.name} ({formatTime(t.startTime)}–{formatTime(t.endTime)}{t.isOvernight ? " +1d" : ""})
                  </option>
                ))}
              </select>
              {activeTemplates.length === 0 && (
                <small style={{ color: "#92400e", fontWeight: 400 }}>
                  No active shift templates found. Create one in the Templates tab first.
                </small>
              )}
            </label>

            {mode === "single" ? (
              <label className="shift-full">
                Employee
                <select value={employeeId} onChange={(e) => setEmployeeId(e.target.value)} required>
                  <option value="">Select employee...</option>
                  {filteredEmployees.map((emp) => (
                    <option key={emp.id} value={emp.id}>
                      {emp.firstName} {emp.lastName} — {emp.department || "Unassigned"}
                    </option>
                  ))}
                </select>
                {filteredEmployees.length === 0 && (
                  <small style={{ color: "#92400e", fontWeight: 400 }}>
                    No employees found for this filter.
                  </small>
                )}
              </label>
            ) : (
              <div className="shift-field shift-full">
                <span>Employees ({selectedEmployeeIds.length} selected)</span>
                <div className="shift-employee-chips">
                  {filteredEmployees.map((emp) => {
                    const checked = selectedEmployeeIds.includes(emp.id);
                    return (
                      <button
                        key={emp.id}
                        type="button"
                        className={`shift-btn sm ${checked ? "primary" : ""}`}
                        onClick={() => toggleBulkEmployee(emp.id)}
                      >
                        {emp.firstName} {emp.lastName}
                      </button>
                    );
                  })}
                </div>
              </div>
            )}

            <label>
              {mode === "bulk" ? "Start Date" : "Shift Date"}
              <input
                type="date"
                value={shiftDate}
                onChange={(e) => setShiftDate(e.target.value)}
                required
              />
            </label>

            {mode === "bulk" && (
              <>
                <label>
                  End Date
                  <input
                    type="date"
                    value={endDate}
                    min={shiftDate}
                    onChange={(e) => setEndDate(e.target.value)}
                    required
                  />
                </label>

                <label>
                  Recurrence
                  <select value={recurrenceType} onChange={(e) => setRecurrenceType(e.target.value)}>
                    <option value="None">Single Day</option>
                    <option value="Daily">Every Day</option>
                    <option value="Weekdays">Selected Weekdays</option>
                    <option value="Weekly">Weekly (same weekday)</option>
                    <option value="CustomRange">Custom Date Range (all days)</option>
                  </select>
                </label>

                {recurrenceType === "Weekdays" && (
                  <div className="shift-field">
                    <span>Weekdays</span>
                    <div className="shift-weekday-pills">
                      {WEEKDAYS.map((day) => (
                        <button
                          key={day.value}
                          type="button"
                          className={daysOfWeek.includes(day.value) ? "active" : ""}
                          onClick={() => toggleWeekday(day.value)}
                        >
                          {day.label}
                        </button>
                      ))}
                    </div>
                  </div>
                )}
              </>
            )}

            <label className="shift-full">
              Notes
              <textarea
                rows={2}
                maxLength={500}
                value={notes}
                onChange={(e) => setNotes(e.target.value)}
                placeholder="Optional scheduling notes..."
              />
            </label>

            <label className="shift-checkbox shift-full">
              <input
                type="checkbox"
                checked={allowOverride}
                onChange={(e) => setAllowOverride(e.target.checked)}
              />
              Override overridable critical conflicts (requires reason & writes audit log)
            </label>

            {allowOverride && (
              <label className="shift-full">
                Override Reason
                <input
                  value={overrideReason}
                  onChange={(e) => setOverrideReason(e.target.value)}
                  maxLength={500}
                  placeholder="Provide business justification for overriding..."
                  required
                />
              </label>
            )}
          </div>

          {conflictCheck && (
            <div className="shift-conflict-list">
              {conflictCheck.conflicts?.length === 0 ? (
                <div className="shift-alert success" style={{ marginBottom: 0 }}>
                  No scheduling conflicts detected.
                </div>
              ) : (
                conflictCheck.conflicts.map((c, idx) => (
                  <div
                    key={`${c.code}-${idx}`}
                    className={`shift-conflict-item ${c.severity?.toLowerCase() === "critical" ? "critical" : "warning"}`}
                  >
                    <AlertTriangle size={15} />
                    <span><strong>{c.code}:</strong> {c.message}</span>
                  </div>
                ))
              )}
            </div>
          )}

          {preview && (
            <div className="shift-panel" style={{ marginTop: 12 }}>
              <div className="shift-panel-heading">
                <h3>Bulk Preview ({preview.totalPlanned} planned)</h3>
                <p>
                  Valid: {preview.validCount} · Warnings: {preview.warningCount} · Critical Conflicts: {preview.conflictCount}
                </p>
              </div>
              <div className="shift-table-wrap" style={{ maxHeight: 220 }}>
                <table className="shift-table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Date</th>
                      <th>Hours</th>
                      <th>Checks</th>
                    </tr>
                  </thead>
                  <tbody>
                    {preview.items.map((item, idx) => (
                      <tr key={`${item.employeeId}-${item.shiftDate}-${idx}`}>
                        <td>{item.employeeName}</td>
                        <td>{formatDate(item.shiftDate)}</td>
                        <td>{formatTime(item.scheduledStart)}–{formatTime(item.scheduledEnd)}</td>
                        <td>
                          {item.conflicts.length === 0
                            ? <span className="shift-badge approved">OK</span>
                            : item.conflicts.map((c, i) => (
                                <div key={i} style={{ fontSize: 11, color: c.severity === "Critical" ? "#b91c1c" : "#92400e" }}>
                                  {c.code}: {c.message}
                                </div>
                              ))}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}

          <div className="shift-modal-actions">
            <button type="button" className="shift-btn secondary" onClick={runPreviewOrCheck} disabled={checking || saving}>
              <Eye size={15} /> {checking ? "Checking..." : mode === "bulk" ? "Preview & Check" : "Check Conflicts"}
            </button>
            <button type="button" className="shift-btn" onClick={onClose} disabled={saving}>Cancel</button>
            <button type="submit" className="shift-btn primary" disabled={saving}>
              {saving ? "Saving..." : isEditing ? "Save Changes" : mode === "bulk" ? "Create Bulk Shifts" : "Assign Shift"}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}

export default ShiftAssignmentForm;

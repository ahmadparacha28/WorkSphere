import { useEffect, useState } from "react";
import { toTimeInput, toTimeSpan } from "./shiftUtils";

const emptyTemplate = {
  name: "",
  description: "",
  startTime: "08:00",
  endTime: "16:00",
  breakDurationMinutes: 30,
  isOvernight: false,
  isActive: true,
  departmentId: ""
};

function ShiftTemplateForm({ template, departments = [], saving, onSave, onClose }) {
  const [form, setForm] = useState(emptyTemplate);

  useEffect(() => {
    if (template) {
      setForm({
        name: template.name || "",
        description: template.description || "",
        startTime: toTimeInput(template.startTime, "08:00"),
        endTime: toTimeInput(template.endTime, "16:00"),
        breakDurationMinutes: template.breakDurationMinutes ?? 0,
        isOvernight: Boolean(template.isOvernight),
        isActive: template.isActive ?? true,
        departmentId: template.departmentId ? String(template.departmentId) : ""
      });
    } else {
      setForm(emptyTemplate);
    }
  }, [template]);

  const handleSubmit = (e) => {
    e.preventDefault();
    onSave({
      name: form.name.trim(),
      description: form.description.trim(),
      startTime: toTimeSpan(form.startTime),
      endTime: toTimeSpan(form.endTime),
      breakDurationMinutes: Number(form.breakDurationMinutes || 0),
      isOvernight: Boolean(form.isOvernight),
      isActive: Boolean(form.isActive),
      departmentId: form.departmentId ? Number(form.departmentId) : null
    });
  };

  return (
    <div className="shift-modal-overlay" onClick={() => !saving && onClose()}>
      <div className="shift-modal small" onClick={(e) => e.stopPropagation()}>
        <div className="shift-modal-heading">
          <div>
            <h3>{template ? "Edit Shift Template" : "Create Shift Template"}</h3>
            <p>Define reusable shift hours, breaks, and overnight behavior.</p>
          </div>
          <button type="button" onClick={onClose} disabled={saving}>×</button>
        </div>

        <form onSubmit={handleSubmit}>
          <div className="shift-form-grid">
            <label className="shift-full">
              Template Name
              <input
                value={form.name}
                onChange={(e) => setForm({ ...form, name: e.target.value })}
                placeholder="e.g. Morning Shift"
                maxLength={100}
                required
              />
            </label>

            <label>
              Start Time
              <input
                type="time"
                value={form.startTime}
                onChange={(e) => setForm({ ...form, startTime: e.target.value })}
                required
              />
            </label>

            <label>
              End Time
              <input
                type="time"
                value={form.endTime}
                onChange={(e) => setForm({ ...form, endTime: e.target.value })}
                required
              />
            </label>

            <label>
              Break Duration (minutes)
              <input
                type="number"
                min={0}
                max={720}
                value={form.breakDurationMinutes}
                onChange={(e) => setForm({ ...form, breakDurationMinutes: e.target.value })}
              />
            </label>

            <label>
              Department (optional)
              <select
                value={form.departmentId}
                onChange={(e) => setForm({ ...form, departmentId: e.target.value })}
              >
                <option value="">All Departments</option>
                {departments.map((dept) => (
                  <option key={dept.id} value={dept.id}>{dept.name}</option>
                ))}
              </select>
            </label>

            <label className="shift-checkbox">
              <input
                type="checkbox"
                checked={form.isOvernight}
                onChange={(e) => setForm({ ...form, isOvernight: e.target.checked })}
              />
              Overnight shift (crosses midnight)
            </label>

            <label className="shift-checkbox">
              <input
                type="checkbox"
                checked={form.isActive}
                onChange={(e) => setForm({ ...form, isActive: e.target.checked })}
              />
              Active (available for scheduling)
            </label>

            <label className="shift-full">
              Description
              <textarea
                rows={3}
                maxLength={500}
                value={form.description}
                onChange={(e) => setForm({ ...form, description: e.target.value })}
                placeholder="Optional description..."
              />
            </label>
          </div>

          <div className="shift-modal-actions">
            <button type="button" className="shift-btn" onClick={onClose} disabled={saving}>
              Cancel
            </button>
            <button type="submit" className="shift-btn primary" disabled={saving}>
              {saving ? "Saving..." : template ? "Update Template" : "Create Template"}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}

export default ShiftTemplateForm;

import { Pencil, Power, Trash2 } from "lucide-react";
import ShiftStatusBadge from "./ShiftStatusBadge";
import { formatTime } from "./shiftUtils";

function ShiftTemplateTable({ templates = [], onEdit, onToggleStatus, onDelete }) {
  if (templates.length === 0) {
    return (
      <div className="shift-empty">
        <h4>No shift templates found</h4>
        <p>Create a reusable shift template to start scheduling employees.</p>
      </div>
    );
  }

  return (
    <div className="shift-table-wrap">
      <table className="shift-table">
        <thead>
          <tr>
            <th>Name</th>
            <th>Department</th>
            <th>Schedule</th>
            <th>Break</th>
            <th>Net Hours</th>
            <th>Status</th>
            <th>Actions</th>
          </tr>
        </thead>
        <tbody>
          {templates.map((tpl) => (
            <tr key={tpl.id}>
              <td>
                <strong>{tpl.name}</strong>
                {tpl.description && (
                  <div style={{ fontSize: 11, color: "#64748b" }}>{tpl.description}</div>
                )}
              </td>
              <td>{tpl.departmentName || "All Departments"}</td>
              <td>
                {formatTime(tpl.startTime)} – {formatTime(tpl.endTime)}
                {tpl.isOvernight ? " (+1d)" : ""}
              </td>
              <td>{tpl.breakDurationMinutes} min</td>
              <td>{tpl.netWorkingHours}h ({tpl.totalDurationHours}h gross)</td>
              <td>
                <ShiftStatusBadge status={tpl.isActive ? "Active" : "Inactive"} />
              </td>
              <td>
                <div className="shift-table-actions">
                  <button
                    type="button"
                    className="shift-icon-btn"
                    title="Edit template"
                    onClick={() => onEdit(tpl)}
                  >
                    <Pencil size={15} />
                  </button>
                  <button
                    type="button"
                    className="shift-icon-btn"
                    title={tpl.isActive ? "Deactivate template" : "Activate template"}
                    onClick={() => onToggleStatus(tpl)}
                  >
                    <Power size={15} />
                  </button>
                  <button
                    type="button"
                    className="shift-icon-btn danger"
                    title="Delete or deactivate template"
                    onClick={() => onDelete(tpl)}
                  >
                    <Trash2 size={15} />
                  </button>
                </div>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export default ShiftTemplateTable;

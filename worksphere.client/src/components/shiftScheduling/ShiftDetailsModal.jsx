import { AlertTriangle, Ban, Pencil, ArrowLeftRight, CalendarClock } from "lucide-react";
import ShiftStatusBadge from "./ShiftStatusBadge";
import { formatDate, formatTime, parseConflicts } from "./shiftUtils";

function ShiftDetailsModal({
  shift,
  onClose,
  canManage = false,
  onEdit,
  onCancel,
  onRequestSwap,
  onRequestChange
}) {
  if (!shift) return null;
  const conflicts = parseConflicts(shift.conflictDetails);
  const statusLower = shift.status?.toLowerCase();
  const isEditable = statusLower === "scheduled" || statusLower === "confirmed";

  return (
    <div className="shift-modal-overlay" onClick={onClose}>
      <div className="shift-modal small" onClick={(e) => e.stopPropagation()}>
        <div className="shift-modal-heading">
          <div>
            <h3>{shift.shiftTemplateName || "Scheduled Shift"}</h3>
            <p>{formatDate(shift.shiftDate)} · {shift.departmentName}</p>
          </div>
          <button type="button" onClick={onClose} aria-label="Close">×</button>
        </div>

        <div className="shift-detail-grid">
          <div>
            <span>Employee</span>
            <strong>{shift.employeeName} (#{shift.employeeId})</strong>
          </div>
          <div>
            <span>Status</span>
            <strong><ShiftStatusBadge status={shift.status} /></strong>
          </div>
          <div>
            <span>Scheduled Time</span>
            <strong>
              {formatTime(shift.scheduledStart)} – {formatTime(shift.scheduledEnd)}
              {shift.isOvernight ? " (+1d)" : ""}
            </strong>
          </div>
          <div>
            <span>Duration / Break</span>
            <strong>{shift.scheduledHours}h net · {shift.breakDurationMinutes}m break</strong>
          </div>
          <div>
            <span>Department</span>
            <strong>{shift.departmentName}</strong>
          </div>
          <div>
            <span>Overnight</span>
            <strong>{shift.isOvernight ? "Yes" : "No"}</strong>
          </div>
          {shift.notes && (
            <div className="shift-full">
              <span>Notes</span>
              <strong>{shift.notes}</strong>
            </div>
          )}
          {shift.overrideReason && (
            <div className="shift-full">
              <span>Override Reason</span>
              <strong>{shift.overrideReason}</strong>
            </div>
          )}
        </div>

        {conflicts.length > 0 && (
          <div className="shift-conflict-list">
            {conflicts.map((conflict, idx) => (
              <div
                key={`${conflict.code}-${idx}`}
                className={`shift-conflict-item ${conflict.severity?.toLowerCase() === "critical" ? "critical" : "warning"}`}
              >
                <AlertTriangle size={15} />
                <span><strong>{conflict.code}:</strong> {conflict.message}</span>
              </div>
            ))}
          </div>
        )}

        <div className="shift-modal-actions">
          {canManage && isEditable && onEdit && (
            <button type="button" className="shift-btn secondary" onClick={() => onEdit(shift)}>
              <Pencil size={15} /> Edit
            </button>
          )}
          {canManage && isEditable && onCancel && (
            <button type="button" className="shift-btn danger" onClick={() => onCancel(shift)}>
              <Ban size={15} /> Cancel Shift
            </button>
          )}
          {!canManage && isEditable && onRequestSwap && (
            <button type="button" className="shift-btn secondary" onClick={() => onRequestSwap(shift)}>
              <ArrowLeftRight size={15} /> Request Swap
            </button>
          )}
          {!canManage && isEditable && onRequestChange && (
            <button type="button" className="shift-btn secondary" onClick={() => onRequestChange(shift)}>
              <CalendarClock size={15} /> Request Change
            </button>
          )}
          <button type="button" className="shift-btn" onClick={onClose}>Close</button>
        </div>
      </div>
    </div>
  );
}

export default ShiftDetailsModal;

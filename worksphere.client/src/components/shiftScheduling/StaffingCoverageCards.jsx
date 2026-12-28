import ShiftStatusBadge from "./ShiftStatusBadge";
import { formatDate } from "./shiftUtils";

function StaffingCoverageCards({ coverage = [] }) {
  if (coverage.length === 0) {
    return (
      <div className="shift-empty">
        <h4>No staffing coverage targets configured</h4>
        <p>Add department staffing requirements to monitor understaffed or overstaffed shifts.</p>
      </div>
    );
  }

  return (
    <div className="shift-coverage-grid">
      {coverage.slice(0, 18).map((item, idx) => (
        <div key={`${item.date}-${item.departmentId}-${item.shiftTemplateId}-${idx}`} className="shift-coverage-card">
          <div style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 8 }}>
            <strong>{item.departmentName}</strong>
            <ShiftStatusBadge status={item.coverageStatus} />
          </div>
          <span style={{ fontSize: 12, color: "#64748b" }}>
            {item.shiftTemplateName} · {formatDate(item.date)}
          </span>
          <div style={{ display: "flex", gap: 14, marginTop: 4, fontSize: 13 }}>
            <span>Required: <strong>{item.requiredCount}</strong></span>
            <span>Assigned: <strong>{item.assignedCount}</strong></span>
            <span>Gap: <strong>{item.gapCount}</strong></span>
          </div>
        </div>
      ))}
    </div>
  );
}

export default StaffingCoverageCards;

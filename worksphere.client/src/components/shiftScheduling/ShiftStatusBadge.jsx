function ShiftStatusBadge({ status }) {
  if (!status) return null;
  const normalized = String(status).toLowerCase().replace(/[^a-z]/g, "");
  const label = String(status).replace(/([a-z])([A-Z])/g, "$1 $2");
  return <span className={`shift-badge ${normalized}`}>{label}</span>;
}

export default ShiftStatusBadge;

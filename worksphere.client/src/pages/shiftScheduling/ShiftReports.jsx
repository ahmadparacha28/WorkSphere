import { useCallback, useEffect, useState } from "react";
import { Download, RefreshCw } from "lucide-react";
import {
  ResponsiveContainer,
  BarChart,
  Bar,
  PieChart,
  Pie,
  Cell,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  Legend
} from "recharts";
import { shiftSchedulingService } from "../../services/shiftSchedulingService";
import { getErrorMessage, toDateInput } from "../../components/shiftScheduling/shiftUtils";

const PIE_COLORS = ["#4f46e5", "#0ea5e9", "#16a34a", "#f59e0b", "#ec4899", "#64748b"];

function ShiftReports({ departments = [], employees = [], templates = [], isAdminOrHr = true }) {
  const today = new Date();
  const monthStart = new Date(today.getFullYear(), today.getMonth(), 1);

  const [reportType, setReportType] = useState(isAdminOrHr ? "summary" : "overtime");
  const [fromDate, setFromDate] = useState(toDateInput(monthStart));
  const [toDate, setToDate] = useState(toDateInput(today));
  const [departmentId, setDepartmentId] = useState("");
  const [employeeId, setEmployeeId] = useState("");
  const [shiftTemplateId, setShiftTemplateId] = useState("");

  const [summary, setSummary] = useState(null);
  const [coverage, setCoverage] = useState(null);
  const [attendance, setAttendance] = useState(null);
  const [overtime, setOvertime] = useState(null);

  const [loading, setLoading] = useState(false);
  const [exporting, setExporting] = useState(false);
  const [error, setError] = useState("");

  const loadReport = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const common = {
        fromDate,
        toDate,
        ...(departmentId ? { departmentId } : {}),
        ...(employeeId ? { employeeId } : {})
      };

      if (reportType === "summary") {
        const res = await shiftSchedulingService.getSummaryReport({
          ...common,
          ...(shiftTemplateId ? { shiftTemplateId } : {})
        });
        setSummary(res.data);
      } else if (reportType === "coverage") {
        const res = await shiftSchedulingService.getCoverageReport({
          fromDate,
          toDate,
          ...(departmentId ? { departmentId } : {}),
          ...(shiftTemplateId ? { shiftTemplateId } : {})
        });
        setCoverage(res.data);
      } else if (reportType === "attendance") {
        const res = await shiftSchedulingService.getAttendanceReport(common);
        setAttendance(res.data);
      } else if (reportType === "overtime") {
        const res = await shiftSchedulingService.getOvertimeReport(common);
        setOvertime(res.data);
      }
    } catch (err) {
      setError(getErrorMessage(err, "Unable to load scheduling report."));
    } finally {
      setLoading(false);
    }
  }, [reportType, fromDate, toDate, departmentId, employeeId, shiftTemplateId]);

  useEffect(() => {
    loadReport();
  }, [loadReport]);

  const exportCsv = async () => {
    try {
      setExporting(true);
      setError("");
      const res = await shiftSchedulingService.exportReportCsv({
        reportType,
        fromDate,
        toDate,
        ...(departmentId ? { departmentId } : {}),
        ...(employeeId ? { employeeId } : {}),
        ...(shiftTemplateId ? { shiftTemplateId } : {})
      });
      const blob = new Blob([res.data], { type: "text/csv;charset=utf-8;" });
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      link.href = url;
      link.download = `WorkSphere_Shift_${reportType}_${fromDate}_${toDate}.csv`;
      document.body.appendChild(link);
      link.click();
      link.remove();
      URL.revokeObjectURL(url);
    } catch (err) {
      setError(getErrorMessage(err, "Unable to export CSV report."));
    } finally {
      setExporting(false);
    }
  };

  return (
    <div>
      <div className="shift-panel">
        <div className="shift-panel-heading">
          <div>
            <h3>Scheduling Reports &amp; Analytics</h3>
            <p>Server-aggregated insights with CSV export.</p>
          </div>
          <div className="shift-heading-actions">
            <button type="button" className="shift-btn sm secondary" onClick={exportCsv} disabled={exporting}>
              <Download size={15} /> {exporting ? "Exporting..." : "Export CSV"}
            </button>
            <button type="button" className="shift-btn sm" onClick={loadReport} disabled={loading}>
              <RefreshCw size={15} /> Refresh
            </button>
          </div>
        </div>

        <div className="shift-filters">
          <select value={reportType} onChange={(e) => setReportType(e.target.value)}>
            {isAdminOrHr && (
              <>
                <option value="summary">Shift Summary &amp; Distribution</option>
                <option value="coverage">Staffing Coverage</option>
                <option value="attendance">Attendance vs Scheduled</option>
              </>
            )}
            <option value="overtime">Overtime Analysis</option>
          </select>
          <input type="date" value={fromDate} onChange={(e) => setFromDate(e.target.value)} />
          <input type="date" value={toDate} onChange={(e) => setToDate(e.target.value)} />
          {departments.length > 0 && (
            <select value={departmentId} onChange={(e) => setDepartmentId(e.target.value)}>
              <option value="">All Departments</option>
              {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
          )}
          {employees.length > 0 && reportType !== "coverage" && (
            <select value={employeeId} onChange={(e) => setEmployeeId(e.target.value)}>
              <option value="">All Employees</option>
              {employees.map((e) => <option key={e.id} value={e.id}>{e.firstName} {e.lastName}</option>)}
            </select>
          )}
          {templates.length > 0 && (reportType === "summary" || reportType === "coverage") && (
            <select value={shiftTemplateId} onChange={(e) => setShiftTemplateId(e.target.value)}>
              <option value="">All Shift Types</option>
              {templates.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
            </select>
          )}
        </div>
      </div>

      {error && (
        <div className="shift-alert error">
          <span>{error}</span>
          <button type="button" onClick={() => setError("")}>×</button>
        </div>
      )}

      {loading && <div className="shift-empty">Loading report...</div>}

      {/* SUMMARY REPORT */}
      {!loading && reportType === "summary" && summary && (
        <>
          <div className="shift-stats">
            <div className="shift-stat-card">
              <span>Active Assignments</span>
              <strong>{summary.totalAssignments}</strong>
              <small>{summary.cancelledAssignments} cancelled</small>
            </div>
            <div className="shift-stat-card">
              <span>Scheduled Hours</span>
              <strong>{summary.totalScheduledHours}h</strong>
              <small>{summary.uniqueEmployees} unique employees</small>
            </div>
            <div className="shift-stat-card">
              <span>Shift Swaps</span>
              <strong>{summary.swapTotal}</strong>
              <small>{summary.swapApproved} approved · {summary.swapPending} pending</small>
            </div>
            <div className="shift-stat-card">
              <span>Conflict Overrides</span>
              <strong>{summary.overrideCount}</strong>
              <small>Audited overrides</small>
            </div>
          </div>

          <div className="shift-my-cards">
            <div className="shift-panel" style={{ padding: 16 }}>
              <h4 style={{ margin: "0 0 12px" }}>Distribution by Shift Type</h4>
              {summary.byShiftType.length === 0 ? (
                <div className="shift-empty">No shift data in range.</div>
              ) : (
                <div style={{ height: 260 }}>
                  <ResponsiveContainer width="100%" height="100%">
                    <PieChart>
                      <Pie data={summary.byShiftType} dataKey="count" nameKey="name" outerRadius={85} label>
                        {summary.byShiftType.map((_, idx) => (
                          <Cell key={idx} fill={PIE_COLORS[idx % PIE_COLORS.length]} />
                        ))}
                      </Pie>
                      <Tooltip />
                      <Legend />
                    </PieChart>
                  </ResponsiveContainer>
                </div>
              )}
            </div>

            <div className="shift-panel" style={{ padding: 16 }}>
              <h4 style={{ margin: "0 0 12px" }}>Scheduled Hours by Department</h4>
              {summary.byDepartment.length === 0 ? (
                <div className="shift-empty">No department data in range.</div>
              ) : (
                <div style={{ height: 260 }}>
                  <ResponsiveContainer width="100%" height="100%">
                    <BarChart data={summary.byDepartment}>
                      <CartesianGrid strokeDasharray="3 3" />
                      <XAxis dataKey="name" />
                      <YAxis />
                      <Tooltip />
                      <Bar dataKey="totalHours" name="Scheduled Hours" fill="#4f46e5" radius={[6, 6, 0, 0]} />
                    </BarChart>
                  </ResponsiveContainer>
                </div>
              )}
            </div>
          </div>

          {summary.monthlyTrend.length > 0 && (
            <div className="shift-panel" style={{ padding: 16 }}>
              <h4 style={{ margin: "0 0 12px" }}>Monthly Scheduled Hours Trend</h4>
              <div style={{ height: 240 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={summary.monthlyTrend.map((m) => ({
                    label: `${m.year}-${String(m.month).padStart(2, "0")}`,
                    hours: m.totalScheduledHours
                  }))}>
                    <CartesianGrid strokeDasharray="3 3" />
                    <XAxis dataKey="label" />
                    <YAxis />
                    <Tooltip />
                    <Bar dataKey="hours" name="Scheduled Hours" fill="#0ea5e9" radius={[6, 6, 0, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </div>
          )}
        </>
      )}

      {/* COVERAGE REPORT */}
      {!loading && reportType === "coverage" && coverage && (
        <>
          <div className="shift-stats">
            <div className="shift-stat-card"><span>Total Slots</span><strong>{coverage.totalSlots}</strong></div>
            <div className="shift-stat-card"><span>Fully Staffed</span><strong>{coverage.fullyStaffedCount}</strong></div>
            <div className="shift-stat-card"><span>Understaffed</span><strong>{coverage.understaffedCount}</strong><small>{coverage.totalMissingStaff} missing staff</small></div>
            <div className="shift-stat-card"><span>Overstaffed</span><strong>{coverage.overstaffedCount}</strong></div>
          </div>
          <div className="shift-panel">
            <div className="shift-table-wrap">
              {coverage.items.length === 0 ? (
                <div className="shift-empty">No staffing coverage targets match this range.</div>
              ) : (
                <table className="shift-table">
                  <thead>
                    <tr>
                      <th>Date</th><th>Department</th><th>Shift</th><th>Required</th><th>Assigned</th><th>Gap</th><th>Status</th>
                    </tr>
                  </thead>
                  <tbody>
                    {coverage.items.map((item, idx) => (
                      <tr key={idx}>
                        <td>{String(item.date).slice(0, 10)}</td>
                        <td>{item.departmentName}</td>
                        <td>{item.shiftTemplateName}</td>
                        <td>{item.requiredCount}</td>
                        <td>{item.assignedCount}</td>
                        <td>{item.gapCount}</td>
                        <td><span className={`shift-badge ${item.coverageStatus.toLowerCase()}`}>{item.coverageStatus}</span></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>
          </div>
        </>
      )}

      {/* ATTENDANCE VS SCHEDULED REPORT */}
      {!loading && reportType === "attendance" && attendance && (
        <>
          <div className="shift-stats">
            <div className="shift-stat-card"><span>Scheduled Hours</span><strong>{attendance.totalScheduledHours}h</strong></div>
            <div className="shift-stat-card"><span>Actual Hours</span><strong>{attendance.totalActualHours}h</strong><small>Variance: {attendance.totalVarianceHours}h</small></div>
            <div className="shift-stat-card"><span>On Time / Late</span><strong>{attendance.totalOnTime} / {attendance.totalLate}</strong><small>{attendance.totalEarlyDeparture} early departures</small></div>
            <div className="shift-stat-card"><span>Absent / Leave</span><strong>{attendance.totalAbsent} / {attendance.totalLeave}</strong><small>{attendance.totalOvertime} overtime shifts</small></div>
          </div>
          <div className="shift-panel">
            <div className="shift-table-wrap">
              {attendance.employees.length === 0 ? (
                <div className="shift-empty">No attendance comparison records in range.</div>
              ) : (
                <table className="shift-table">
                  <thead>
                    <tr>
                      <th>Employee</th><th>Department</th><th>Shifts</th><th>On Time</th><th>Late</th><th>Early</th><th>OT</th><th>Absent</th><th>Leave</th><th>Scheduled</th><th>Actual</th><th>Variance</th>
                    </tr>
                  </thead>
                  <tbody>
                    {attendance.employees.map((row) => (
                      <tr key={row.employeeId}>
                        <td><strong>{row.employeeName}</strong></td>
                        <td>{row.departmentName}</td>
                        <td>{row.scheduledShifts}</td>
                        <td>{row.onTimeCount}</td>
                        <td>{row.lateCount}</td>
                        <td>{row.earlyDepartureCount}</td>
                        <td>{row.overtimeCount}</td>
                        <td>{row.absentCount}</td>
                        <td>{row.leaveDays}</td>
                        <td>{row.scheduledHours}h</td>
                        <td>{row.actualHours}h</td>
                        <td>{row.varianceHours}h</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>
          </div>
        </>
      )}

      {/* OVERTIME REPORT */}
      {!loading && reportType === "overtime" && overtime && (
        <>
          <div className="shift-stats">
            <div className="shift-stat-card"><span>Total Records</span><strong>{overtime.totalRecords}</strong></div>
            <div className="shift-stat-card"><span>Approved Hours</span><strong>{overtime.totalApprovedHours}h</strong></div>
            <div className="shift-stat-card"><span>Pending Hours</span><strong>{overtime.totalPendingHours}h</strong></div>
            <div className="shift-stat-card"><span>Rejected Hours</span><strong>{overtime.totalRejectedHours}h</strong></div>
          </div>
          <div className="shift-panel" style={{ padding: 16 }}>
            <h4 style={{ margin: "0 0 12px" }}>Overtime Trend (Hours by Status)</h4>
            {overtime.monthlyTrend.length === 0 ? (
              <div className="shift-empty">No overtime trend data in range.</div>
            ) : (
              <div style={{ height: 260 }}>
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={overtime.monthlyTrend.map((m) => ({
                    label: `${m.year}-${String(m.month).padStart(2, "0")}`,
                    approved: m.approvedHours,
                    pending: m.pendingHours,
                    rejected: m.rejectedHours
                  }))}>
                    <CartesianGrid strokeDasharray="3 3" />
                    <XAxis dataKey="label" />
                    <YAxis />
                    <Tooltip />
                    <Legend />
                    <Bar dataKey="approved" name="Approved" fill="#16a34a" radius={[4, 4, 0, 0]} />
                    <Bar dataKey="pending" name="Pending" fill="#f59e0b" radius={[4, 4, 0, 0]} />
                    <Bar dataKey="rejected" name="Rejected" fill="#ef4444" radius={[4, 4, 0, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            )}
          </div>
        </>
      )}
    </div>
  );
}

export default ShiftReports;

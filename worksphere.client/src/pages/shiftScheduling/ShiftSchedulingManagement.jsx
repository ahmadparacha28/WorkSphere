import { useCallback, useEffect, useState } from "react";
import {
  LayoutDashboard,
  Layers,
  CalendarPlus,
  CalendarDays,
  ArrowLeftRight,
  CalendarClock,
  UserCheck,
  Timer,
  ShieldCheck,
  Plus,
  RefreshCw,
  Check,
  X,
  Pencil,
  Ban,
  BarChart3
} from "lucide-react";
import { useAuth } from "../../context/AuthContext";
import api from "../../services/api";
import { shiftSchedulingService } from "../../services/shiftSchedulingService";
import ShiftStatusBadge from "../../components/shiftScheduling/ShiftStatusBadge";
import ShiftTemplateForm from "../../components/shiftScheduling/ShiftTemplateForm";
import ShiftTemplateTable from "../../components/shiftScheduling/ShiftTemplateTable";
import ShiftAssignmentForm from "../../components/shiftScheduling/ShiftAssignmentForm";
import ShiftCalendar from "../../components/shiftScheduling/ShiftCalendar";
import ShiftDetailsModal from "../../components/shiftScheduling/ShiftDetailsModal";
import StaffingCoverageCards from "../../components/shiftScheduling/StaffingCoverageCards";
import ShiftReports from "./ShiftReports";
import {
  WEEKDAY_NAMES,
  formatDate,
  formatTime,
  getErrorMessage,
  getList,
  toDateInput
} from "../../components/shiftScheduling/shiftUtils";
import "./ShiftScheduling.css";

const nowDate = new Date();

function ShiftSchedulingManagement() {
  const { user } = useAuth();
  const roles = (user?.roles || []).map((r) => r.toLowerCase());
  const isAdminOrHr = roles.includes("admin") || roles.includes("hr");
  const isFinanceOnly = !isAdminOrHr && roles.includes("finance");

  const [activeTab, setActiveTab] = useState(isFinanceOnly ? "Overtime" : "Dashboard");
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [loading, setLoading] = useState(false);

  // Reference options
  const [departments, setDepartments] = useState([]);
  const [employees, setEmployees] = useState([]);
  const [templates, setTemplates] = useState([]);
  const [templateOptions, setTemplateOptions] = useState([]);

  // Templates tab
  const [tplSearch, setTplSearch] = useState("");
  const [tplDept, setTplDept] = useState("");
  const [tplActive, setTplActive] = useState("");
  const [tplModal, setTplModal] = useState(null); // null | "new" | template object
  const [tplSaving, setTplSaving] = useState(false);

  // Assignments tab
  const [assignments, setAssignments] = useState([]);
  const [assignPage, setAssignPage] = useState(1);
  const [assignTotalPages, setAssignTotalPages] = useState(1);
  const [assignDept, setAssignDept] = useState("");
  const [assignStatus, setAssignStatus] = useState("");
  const [assignSearch, setAssignSearch] = useState("");
  const [assignModal, setAssignModal] = useState(null); // null | "new" | assignment object
  const [selectedShift, setSelectedShift] = useState(null);

  // Roster tab
  const [rosterView, setRosterView] = useState("weekly");
  const [rosterAnchor, setRosterAnchor] = useState(toDateInput());
  const [rosterDept, setRosterDept] = useState("");
  const [rosterTpl, setRosterTpl] = useState("");
  const [rosterData, setRosterData] = useState(null);

  // Requests tabs
  const [swapRequests, setSwapRequests] = useState([]);
  const [changeRequests, setChangeRequests] = useState([]);
  const [reqStatusFilter, setReqStatusFilter] = useState("");
  const [decisionModal, setDecisionModal] = useState(null); // { type, action, item }
  const [decisionComment, setDecisionComment] = useState("");

  // Availability tab
  const [teamAvailability, setTeamAvailability] = useState([]);
  const [availDept, setAvailDept] = useState("");
  const [availDay, setAvailDay] = useState("");

  // Overtime tab
  const [overtimeRecords, setOvertimeRecords] = useState([]);
  const [overtimeStatusFilter, setOvertimeStatusFilter] = useState("");
  const [otMonth, setOtMonth] = useState(nowDate.getMonth() + 1);
  const [otYear, setOtYear] = useState(nowDate.getFullYear());
  const [otPayrollSummary, setOtPayrollSummary] = useState([]);
  const [otGenFrom, setOtGenFrom] = useState(toDateInput(new Date(nowDate.getFullYear(), nowDate.getMonth(), 1)));
  const [otGenTo, setOtGenTo] = useState(toDateInput());

  // Staffing tab
  const [requirements, setRequirements] = useState([]);
  const [coverageItems, setCoverageItems] = useState([]);
  const [reqFormOpen, setReqFormOpen] = useState(false);
  const [reqForm, setReqForm] = useState({
    id: null,
    departmentId: "",
    shiftTemplateId: "",
    requiredEmployeeCount: 1,
    effectiveFrom: toDateInput(),
    effectiveUntil: "",
    isActive: true
  });

  // Dashboard metrics
  const [dashboardStats, setDashboardStats] = useState({
    todayShifts: 0,
    scheduledEmployees: 0,
    pendingSwaps: 0,
    pendingChanges: 0,
    pendingOvertime: 0,
    understaffedCount: 0,
    todayCoverage: []
  });

  const loadReferenceData = useCallback(async () => {
    if (!isAdminOrHr) return;

    const [deptResult, empResult, tplResult] = await Promise.allSettled([
      api.get("/Department"),
      api.get("/Employee", { params: { page: 1, pageSize: 100 } }),
      shiftSchedulingService.getTemplates({ page: 1, pageSize: 100 })
    ]);

    const errors = [];

    if (deptResult.status === "fulfilled") {
      setDepartments(getList(deptResult.value.data));
    } else {
      console.error("Failed loading departments:", deptResult.reason);
      errors.push("departments");
    }

    if (empResult.status === "fulfilled") {
      setEmployees(getList(empResult.value.data));
    } else {
      console.error("Failed loading employees:", empResult.reason);
      errors.push("employees");
    }

    if (tplResult.status === "fulfilled") {
      const list = getList(tplResult.value.data);
      setTemplateOptions(list);
      setTemplates((prev) => (prev.length === 0 ? list : prev));
    } else {
      console.error("Failed loading shift templates:", tplResult.reason);
      errors.push("shift templates");
    }

    if (errors.length > 0) {
      setError(`Unable to load ${errors.join(", ")}. Make sure the backend is running and the AddShiftScheduling database migration has been applied.`);
    }
  }, [isAdminOrHr]);

  const loadDashboard = useCallback(async () => {
    if (!isAdminOrHr) return;
    const todayStr = toDateInput();
    const [rosterRes, swapsRes, changesRes, otRes] = await Promise.allSettled([
      shiftSchedulingService.getRoster({ view: "daily", anchorDate: todayStr }),
      shiftSchedulingService.getSwapRequests({ status: "Pending", page: 1, pageSize: 100 }),
      shiftSchedulingService.getChangeRequests({ status: "Pending", page: 1, pageSize: 100 }),
      shiftSchedulingService.getOvertimeRecords({ status: "Pending", page: 1, pageSize: 100 })
    ]);

    const todayRoster = rosterRes.status === "fulfilled" ? rosterRes.value.data : null;
    const coverage = todayRoster?.coverage || [];
    setDashboardStats({
      todayShifts: todayRoster?.totalAssignments || 0,
      scheduledEmployees: todayRoster?.uniqueEmployees || 0,
      pendingSwaps: swapsRes.status === "fulfilled" ? (swapsRes.value.data?.totalRecords || 0) : 0,
      pendingChanges: changesRes.status === "fulfilled" ? (changesRes.value.data?.totalRecords || 0) : 0,
      pendingOvertime: otRes.status === "fulfilled" ? (otRes.value.data?.totalRecords || 0) : 0,
      understaffedCount: coverage.filter((c) => c.coverageStatus === "Understaffed").length,
      todayCoverage: coverage
    });
  }, [isAdminOrHr]);

  const loadTemplates = useCallback(async () => {
    if (!isAdminOrHr) return;
    const res = await shiftSchedulingService.getTemplates({
      search: tplSearch || undefined,
      departmentId: tplDept || undefined,
      isActive: tplActive === "" ? undefined : tplActive === "true",
      page: 1,
      pageSize: 100
    });
    setTemplates(getList(res.data));
  }, [isAdminOrHr, tplSearch, tplDept, tplActive]);

  const loadAssignments = useCallback(async () => {
    if (!isAdminOrHr) return;
    const res = await shiftSchedulingService.getAssignments({
      departmentId: assignDept || undefined,
      status: assignStatus || undefined,
      search: assignSearch || undefined,
      page: assignPage,
      pageSize: 20
    });
    setAssignments(getList(res.data));
    setAssignTotalPages(res.data?.totalPages || 1);
  }, [isAdminOrHr, assignDept, assignStatus, assignSearch, assignPage]);

  const loadRoster = useCallback(async () => {
    if (!isAdminOrHr) return;
    const res = await shiftSchedulingService.getRoster({
      view: rosterView,
      anchorDate: rosterAnchor,
      departmentId: rosterDept || undefined,
      shiftTemplateId: rosterTpl || undefined
    });
    setRosterData(res.data);
  }, [isAdminOrHr, rosterView, rosterAnchor, rosterDept, rosterTpl]);

  const loadSwaps = useCallback(async () => {
    const res = await shiftSchedulingService.getSwapRequests({
      status: reqStatusFilter || undefined,
      page: 1,
      pageSize: 100
    });
    setSwapRequests(getList(res.data));
  }, [reqStatusFilter]);

  const loadChanges = useCallback(async () => {
    const res = await shiftSchedulingService.getChangeRequests({
      status: reqStatusFilter || undefined,
      page: 1,
      pageSize: 100
    });
    setChangeRequests(getList(res.data));
  }, [reqStatusFilter]);

  const loadAvailability = useCallback(async () => {
    if (!isAdminOrHr) return;
    const res = await shiftSchedulingService.getTeamAvailability({
      departmentId: availDept || undefined,
      dayOfWeek: availDay === "" ? undefined : Number(availDay)
    });
    setTeamAvailability(Array.isArray(res.data) ? res.data : []);
  }, [isAdminOrHr, availDept, availDay]);

  const loadOvertime = useCallback(async () => {
    const [recordsRes, summaryRes] = await Promise.all([
      shiftSchedulingService.getOvertimeRecords({
        status: overtimeStatusFilter || undefined,
        page: 1,
        pageSize: 100
      }),
      shiftSchedulingService.getOvertimePayrollSummary({ month: otMonth, year: otYear })
    ]);
    setOvertimeRecords(getList(recordsRes.data));
    setOtPayrollSummary(Array.isArray(summaryRes.data) ? summaryRes.data : []);
  }, [overtimeStatusFilter, otMonth, otYear]);

  const loadStaffing = useCallback(async () => {
    if (!isAdminOrHr) return;
    const start = toDateInput();
    const endDate = new Date();
    endDate.setDate(endDate.getDate() + 6);
    const [reqRes, covRes] = await Promise.all([
      shiftSchedulingService.getStaffingRequirements({}),
      shiftSchedulingService.getStaffingCoverage({ fromDate: start, toDate: toDateInput(endDate) })
    ]);
    setRequirements(Array.isArray(reqRes.data) ? reqRes.data : []);
    setCoverageItems(Array.isArray(covRes.data) ? covRes.data : []);
  }, [isAdminOrHr]);

  const refreshActiveTab = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      switch (activeTab) {
        case "Dashboard": await loadDashboard(); break;
        case "Templates": await loadTemplates(); break;
        case "Assignments": await loadAssignments(); break;
        case "Roster": await loadRoster(); break;
        case "Swaps": await loadSwaps(); break;
        case "Changes": await loadChanges(); break;
        case "Availability": await loadAvailability(); break;
        case "Overtime": await loadOvertime(); break;
        case "Staffing": await loadStaffing(); break;
        default: break;
      }
    } catch (err) {
      setError(getErrorMessage(err, "Unable to load shift scheduling data."));
    } finally {
      setLoading(false);
    }
  }, [
    activeTab, loadDashboard, loadTemplates, loadAssignments,
    loadRoster, loadSwaps, loadChanges, loadAvailability, loadOvertime, loadStaffing
  ]);

  useEffect(() => {
    loadReferenceData();
  }, [loadReferenceData]);

  useEffect(() => {
    refreshActiveTab();
  }, [refreshActiveTab]);

  // Handlers
  const saveTemplate = async (payload) => {
    try {
      setTplSaving(true);
      setError("");
      if (tplModal && tplModal !== "new") {
        await shiftSchedulingService.updateTemplate(tplModal.id, payload);
        setNotice("Shift template updated.");
      } else {
        await shiftSchedulingService.createTemplate(payload);
        setNotice("Shift template created.");
      }
      setTplModal(null);
      await Promise.all([loadTemplates(), loadReferenceData()]);
    } catch (err) {
      setError(getErrorMessage(err, "Unable to save shift template."));
    } finally {
      setTplSaving(false);
    }
  };

  const toggleTemplateStatus = async (tpl) => {
    try {
      await shiftSchedulingService.setTemplateStatus(tpl.id, !tpl.isActive);
      setNotice(`Template ${!tpl.isActive ? "activated" : "deactivated"}.`);
      await Promise.all([loadTemplates(), loadReferenceData()]);
    } catch (err) {
      setError(getErrorMessage(err, "Unable to update template status."));
    }
  };

  const deleteTemplate = async (tpl) => {
    if (!window.confirm(`Delete or deactivate "${tpl.name}"?`)) return;
    try {
      const res = await shiftSchedulingService.deleteTemplate(tpl.id);
      setNotice(res.data?.message || "Template processed.");
      await Promise.all([loadTemplates(), loadReferenceData()]);
    } catch (err) {
      setError(getErrorMessage(err, "Unable to remove template."));
    }
  };

  const cancelShift = async (shift) => {
    const reason = window.prompt("Enter cancellation reason (optional):");
    if (reason === null) return;
    try {
      await shiftSchedulingService.cancelAssignment(shift.id, reason);
      setNotice("Shift assignment cancelled.");
      setSelectedShift(null);
      await refreshActiveTab();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to cancel shift."));
    }
  };

  const submitDecision = async (e) => {
    e.preventDefault();
    if (!decisionModal) return;
    const { type, action, item } = decisionModal;
    try {
      setError("");
      if (type === "swap") {
        if (action === "approve") await shiftSchedulingService.approveSwapRequest(item.id, decisionComment);
        else await shiftSchedulingService.rejectSwapRequest(item.id, decisionComment);
      } else if (type === "change") {
        if (action === "approve") await shiftSchedulingService.approveChangeRequest(item.id, decisionComment);
        else await shiftSchedulingService.rejectChangeRequest(item.id, decisionComment);
      } else if (type === "overtime") {
        if (action === "approve") await shiftSchedulingService.approveOvertime(item.id, decisionComment);
        else await shiftSchedulingService.rejectOvertime(item.id, decisionComment);
      }
      setNotice(`Request ${action}d successfully.`);
      setDecisionModal(null);
      setDecisionComment("");
      await refreshActiveTab();
    } catch (err) {
      setError(getErrorMessage(err, `Unable to ${action} request.`));
    }
  };

  const generateOvertime = async () => {
    try {
      setError("");
      const res = await shiftSchedulingService.generateOvertimeCandidates({
        fromDate: otGenFrom,
        toDate: otGenTo
      });
      setNotice(res.data?.message || "Overtime candidates generated.");
      await loadOvertime();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to generate overtime candidates."));
    }
  };

  const saveRequirement = async (e) => {
    e.preventDefault();
    try {
      const payload = {
        departmentId: Number(reqForm.departmentId),
        shiftTemplateId: Number(reqForm.shiftTemplateId),
        requiredEmployeeCount: Number(reqForm.requiredEmployeeCount),
        effectiveFrom: reqForm.effectiveFrom,
        effectiveUntil: reqForm.effectiveUntil || null,
        isActive: reqForm.isActive
      };
      if (reqForm.id) {
        await shiftSchedulingService.updateStaffingRequirement(reqForm.id, payload);
        setNotice("Staffing requirement updated.");
      } else {
        await shiftSchedulingService.createStaffingRequirement(payload);
        setNotice("Staffing requirement created.");
      }
      setReqFormOpen(false);
      await loadStaffing();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to save staffing requirement."));
    }
  };

  const tabs = isFinanceOnly
    ? [
        { id: "Overtime", label: "Overtime Summary", icon: Timer },
        { id: "Reports", label: "Reports", icon: BarChart3 }
      ]
    : [
        { id: "Dashboard", label: "Dashboard", icon: LayoutDashboard },
        { id: "Templates", label: "Templates", icon: Layers },
        { id: "Assignments", label: "Assignments", icon: CalendarPlus },
        { id: "Roster", label: "Roster Calendar", icon: CalendarDays },
        { id: "Swaps", label: "Swap Requests", icon: ArrowLeftRight },
        { id: "Changes", label: "Change Requests", icon: CalendarClock },
        { id: "Availability", label: "Availability", icon: UserCheck },
        { id: "Overtime", label: "Overtime", icon: Timer },
        { id: "Staffing", label: "Staffing Coverage", icon: ShieldCheck },
        { id: "Reports", label: "Reports", icon: BarChart3 }
      ];

  return (
    <div className="shift-module">
      <div className="shift-heading">
        <div>
          <span className="shift-eyebrow">WORKFORCE MANAGEMENT</span>
          <h2>Shift Scheduling</h2>
          <p>Manage shift templates, employee rosters, swap requests, overtime, and staffing coverage.</p>
        </div>

        <div className="shift-heading-actions">
          {isAdminOrHr && (
            <button type="button" className="shift-btn primary" onClick={() => setAssignModal("new")}>
              <Plus size={16} /> Assign Shift
            </button>
          )}
          <button type="button" className="shift-btn" onClick={() => { loadReferenceData(); refreshActiveTab(); }} disabled={loading}>
            <RefreshCw size={15} /> Refresh
          </button>
        </div>
      </div>

      <div className="shift-tabs">
        {tabs.map((tab) => {
          const Icon = tab.icon;
          return (
            <button
              key={tab.id}
              type="button"
              className={activeTab === tab.id ? "active" : ""}
              onClick={() => { setActiveTab(tab.id); setError(""); setNotice(""); }}
            >
              <Icon size={15} /> {tab.label}
            </button>
          );
        })}
      </div>

      {error && (
        <div className="shift-alert error">
          <span>{error}</span>
          <button type="button" onClick={() => setError("")}>×</button>
        </div>
      )}
      {notice && (
        <div className="shift-alert success">
          <span>{notice}</span>
          <button type="button" onClick={() => setNotice("")}>×</button>
        </div>
      )}

      {/* DASHBOARD */}
      {activeTab === "Dashboard" && (
        <>
          <div className="shift-stats">
            <div className="shift-stat-card">
              <span>Today&apos;s Shifts</span>
              <strong>{dashboardStats.todayShifts}</strong>
              <small>{dashboardStats.scheduledEmployees} employees scheduled</small>
            </div>
            <div className="shift-stat-card">
              <span>Pending Swap Requests</span>
              <strong>{dashboardStats.pendingSwaps}</strong>
              <small>Awaiting review</small>
            </div>
            <div className="shift-stat-card">
              <span>Pending Change Requests</span>
              <strong>{dashboardStats.pendingChanges}</strong>
              <small>Schedule modifications</small>
            </div>
            <div className="shift-stat-card">
              <span>Overtime Pending</span>
              <strong>{dashboardStats.pendingOvertime}</strong>
              <small>{dashboardStats.understaffedCount} understaffed today</small>
            </div>
          </div>

          <div className="shift-panel">
            <div className="shift-panel-heading">
              <div>
                <h3>Today&apos;s Staffing Coverage</h3>
                <p>{formatDate(toDateInput())}</p>
              </div>
              <button type="button" className="shift-btn sm secondary" onClick={() => setActiveTab("Staffing")}>
                Manage Targets
              </button>
            </div>
            <StaffingCoverageCards coverage={dashboardStats.todayCoverage} />
          </div>
        </>
      )}

      {/* TEMPLATES */}
      {activeTab === "Templates" && (
        <div className="shift-panel">
          <div className="shift-panel-heading">
            <div>
              <h3>Shift Templates</h3>
              <p>Reusable morning, evening, night, and flexible shifts.</p>
            </div>
            <button type="button" className="shift-btn primary sm" onClick={() => setTplModal("new")}>
              <Plus size={15} /> New Template
            </button>
          </div>
          <div className="shift-filters">
            <input placeholder="Search templates..." value={tplSearch} onChange={(e) => setTplSearch(e.target.value)} />
            <select value={tplDept} onChange={(e) => setTplDept(e.target.value)}>
              <option value="">All Departments</option>
              {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
            <select value={tplActive} onChange={(e) => setTplActive(e.target.value)}>
              <option value="">All Statuses</option>
              <option value="true">Active</option>
              <option value="false">Inactive</option>
            </select>
            <button type="button" className="shift-btn sm" onClick={loadTemplates}>Apply</button>
          </div>
          <ShiftTemplateTable
            templates={templates}
            onEdit={(tpl) => setTplModal(tpl)}
            onToggleStatus={toggleTemplateStatus}
            onDelete={deleteTemplate}
          />
        </div>
      )}

      {/* ASSIGNMENTS */}
      {activeTab === "Assignments" && (
        <div className="shift-panel">
          <div className="shift-panel-heading">
            <div>
              <h3>Shift Assignments</h3>
              <p>Individual and recurring employee shift assignments.</p>
            </div>
            <button type="button" className="shift-btn primary sm" onClick={() => setAssignModal("new")}>
              <Plus size={15} /> Assign / Bulk Schedule
            </button>
          </div>
          <div className="shift-filters">
            <input placeholder="Search employee or shift..." value={assignSearch} onChange={(e) => setAssignSearch(e.target.value)} />
            <select value={assignDept} onChange={(e) => { setAssignDept(e.target.value); setAssignPage(1); }}>
              <option value="">All Departments</option>
              {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
            <select value={assignStatus} onChange={(e) => { setAssignStatus(e.target.value); setAssignPage(1); }}>
              <option value="">All Statuses</option>
              {["Scheduled", "Confirmed", "InProgress", "Completed", "Cancelled", "Missed"].map((s) => (
                <option key={s} value={s}>{s}</option>
              ))}
            </select>
          </div>
          <div className="shift-table-wrap">
            {assignments.length === 0 ? (
              <div className="shift-empty">No shift assignments match the current filters.</div>
            ) : (
              <table className="shift-table">
                <thead>
                  <tr>
                    <th>Employee</th>
                    <th>Department</th>
                    <th>Shift</th>
                    <th>Date</th>
                    <th>Time</th>
                    <th>Net Hours</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {assignments.map((a) => (
                    <tr key={a.id}>
                      <td><strong>{a.employeeName}</strong></td>
                      <td>{a.departmentName}</td>
                      <td>{a.shiftTemplateName || "Custom Shift"}</td>
                      <td>{formatDate(a.shiftDate)}</td>
                      <td>{formatTime(a.scheduledStart)}–{formatTime(a.scheduledEnd)}{a.isOvernight ? " +1d" : ""}</td>
                      <td>{a.scheduledHours}h</td>
                      <td><ShiftStatusBadge status={a.status} /></td>
                      <td>
                        <div className="shift-table-actions">
                          <button type="button" className="shift-icon-btn" title="Details" onClick={() => setSelectedShift(a)}>
                            <CalendarDays size={15} />
                          </button>
                          {(a.status === "Scheduled" || a.status === "Confirmed") && (
                            <>
                              <button type="button" className="shift-icon-btn" title="Edit" onClick={() => setAssignModal(a)}>
                                <Pencil size={15} />
                              </button>
                              <button type="button" className="shift-icon-btn danger" title="Cancel" onClick={() => cancelShift(a)}>
                                <Ban size={15} />
                              </button>
                            </>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>
          <div className="shift-pagination">
            <span>Page {assignPage} of {assignTotalPages}</span>
            <div className="shift-heading-actions">
              <button type="button" className="shift-btn sm" disabled={assignPage <= 1} onClick={() => setAssignPage((p) => p - 1)}>Prev</button>
              <button type="button" className="shift-btn sm" disabled={assignPage >= assignTotalPages} onClick={() => setAssignPage((p) => p + 1)}>Next</button>
            </div>
          </div>
        </div>
      )}

      {/* ROSTER CALENDAR */}
      {activeTab === "Roster" && (
        <>
          <div className="shift-panel">
            <div className="shift-filters">
              <select value={rosterDept} onChange={(e) => setRosterDept(e.target.value)}>
                <option value="">All Departments</option>
                {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
              </select>
              <select value={rosterTpl} onChange={(e) => setRosterTpl(e.target.value)}>
                <option value="">All Shift Types</option>
                {templateOptions.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
              </select>
              {rosterData && (
                <span style={{ marginLeft: "auto", fontSize: 12, color: "#64748b" }}>
                  {rosterData.totalAssignments} shifts · {rosterData.uniqueEmployees} employees · {rosterData.totalScheduledHours}h · {rosterData.conflictCount} flagged
                </span>
              )}
            </div>
          </div>
          <ShiftCalendar
            view={rosterView}
            onViewChange={setRosterView}
            anchorDate={rosterAnchor}
            onAnchorChange={setRosterAnchor}
            shifts={rosterData?.assignments || []}
            onSelectShift={setSelectedShift}
            showEmployeeName
            departmentId={rosterDept || undefined}
          />
        </>
      )}

      {/* SWAP REQUESTS */}
      {activeTab === "Swaps" && (
        <div className="shift-panel">
          <div className="shift-panel-heading">
            <div>
              <h3>Shift Swap Requests</h3>
              <p>Review and approve eligible employee shift exchanges.</p>
            </div>
            <select value={reqStatusFilter} onChange={(e) => setReqStatusFilter(e.target.value)} style={{ padding: "7px 10px", borderRadius: 8, border: "1px solid #cbd5e1" }}>
              <option value="">All Statuses</option>
              {["Pending", "Approved", "Rejected", "Cancelled"].map((s) => <option key={s} value={s}>{s}</option>)}
            </select>
          </div>
          <div className="shift-table-wrap">
            {swapRequests.length === 0 ? (
              <div className="shift-empty">No shift swap requests found.</div>
            ) : (
              <table className="shift-table">
                <thead>
                  <tr>
                    <th>Requester</th>
                    <th>Original Shift</th>
                    <th>Target Colleague</th>
                    <th>Reason</th>
                    <th>Peer</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {swapRequests.map((r) => (
                    <tr key={r.id}>
                      <td><strong>{r.requestedByEmployeeName}</strong></td>
                      <td>{formatDate(r.originalShiftDate)} · {formatTime(r.originalShiftStart)}–{formatTime(r.originalShiftEnd)}</td>
                      <td>{r.targetEmployeeName || "Open Request"}</td>
                      <td>{r.reason}</td>
                      <td>{r.targetAccepted === true ? "Accepted" : r.targetAccepted === false ? "Declined" : "Waiting"}</td>
                      <td><ShiftStatusBadge status={r.status} /></td>
                      <td>
                        {r.status === "Pending" && isAdminOrHr && (
                          <div className="shift-table-actions">
                            <button type="button" className="shift-btn sm success" onClick={() => { setDecisionModal({ type: "swap", action: "approve", item: r }); setDecisionComment(""); }}>
                              <Check size={14} /> Approve
                            </button>
                            <button type="button" className="shift-btn sm danger" onClick={() => { setDecisionModal({ type: "swap", action: "reject", item: r }); setDecisionComment(""); }}>
                              <X size={14} /> Reject
                            </button>
                          </div>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>
        </div>
      )}

      {/* CHANGE REQUESTS */}
      {activeTab === "Changes" && (
        <div className="shift-panel">
          <div className="shift-panel-heading">
            <div>
              <h3>Shift Change Requests</h3>
              <p>Review employee schedule modification requests.</p>
            </div>
            <select value={reqStatusFilter} onChange={(e) => setReqStatusFilter(e.target.value)} style={{ padding: "7px 10px", borderRadius: 8, border: "1px solid #cbd5e1" }}>
              <option value="">All Statuses</option>
              {["Pending", "Approved", "Rejected", "Cancelled"].map((s) => <option key={s} value={s}>{s}</option>)}
            </select>
          </div>
          <div className="shift-table-wrap">
            {changeRequests.length === 0 ? (
              <div className="shift-empty">No shift change requests found.</div>
            ) : (
              <table className="shift-table">
                <thead>
                  <tr>
                    <th>Employee</th>
                    <th>Current Schedule</th>
                    <th>Requested Schedule</th>
                    <th>Reason</th>
                    <th>Status</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {changeRequests.map((r) => (
                    <tr key={r.id}>
                      <td><strong>{r.employeeName}</strong></td>
                      <td>{formatDate(r.currentStart)} · {formatTime(r.currentStart)}–{formatTime(r.currentEnd)}</td>
                      <td>{formatDate(r.requestedStart)} · {formatTime(r.requestedStart)}–{formatTime(r.requestedEnd)}</td>
                      <td>{r.reason}</td>
                      <td><ShiftStatusBadge status={r.status} /></td>
                      <td>
                        {r.status === "Pending" && isAdminOrHr && (
                          <div className="shift-table-actions">
                            <button type="button" className="shift-btn sm success" onClick={() => { setDecisionModal({ type: "change", action: "approve", item: r }); setDecisionComment(""); }}>
                              <Check size={14} /> Approve
                            </button>
                            <button type="button" className="shift-btn sm danger" onClick={() => { setDecisionModal({ type: "change", action: "reject", item: r }); setDecisionComment(""); }}>
                              <X size={14} /> Reject
                            </button>
                          </div>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>
        </div>
      )}

      {/* TEAM AVAILABILITY */}
      {activeTab === "Availability" && (
        <div className="shift-panel">
          <div className="shift-panel-heading">
            <div>
              <h3>Team Availability</h3>
              <p>Declared employee working preferences and temporary unavailability.</p>
            </div>
          </div>
          <div className="shift-filters">
            <select value={availDept} onChange={(e) => setAvailDept(e.target.value)}>
              <option value="">All Departments</option>
              {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
            </select>
            <select value={availDay} onChange={(e) => setAvailDay(e.target.value)}>
              <option value="">All Days</option>
              {WEEKDAY_NAMES.map((name, idx) => <option key={name} value={idx}>{name}</option>)}
            </select>
          </div>
          <div className="shift-table-wrap">
            {teamAvailability.length === 0 ? (
              <div className="shift-empty">No employee availability records found.</div>
            ) : (
              <table className="shift-table">
                <thead>
                  <tr>
                    <th>Employee</th>
                    <th>Department</th>
                    <th>Day / Date</th>
                    <th>Window</th>
                    <th>Status</th>
                    <th>Effective</th>
                  </tr>
                </thead>
                <tbody>
                  {teamAvailability.map((a) => (
                    <tr key={a.id}>
                      <td><strong>{a.employeeName}</strong></td>
                      <td>{a.departmentName}</td>
                      <td>{a.specificDate ? formatDate(a.specificDate) : WEEKDAY_NAMES[a.dayOfWeek]}</td>
                      <td>{a.isAvailable ? (a.availableFrom && a.availableUntil ? `${formatTime(a.availableFrom)}–${formatTime(a.availableUntil)}` : "Any time") : "—"}</td>
                      <td><ShiftStatusBadge status={a.isAvailable ? "Active" : "Inactive"} /></td>
                      <td>{formatDate(a.effectiveFrom)} – {a.effectiveUntil ? formatDate(a.effectiveUntil) : "Ongoing"}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            )}
          </div>
        </div>
      )}

      {/* OVERTIME + READ-ONLY PAYROLL SUMMARY */}
      {activeTab === "Overtime" && (
        <>
          <div className="shift-panel">
            <div className="shift-panel-heading">
              <div>
                <h3>Overtime Review</h3>
                <p>Only approved overtime hours appear in the read-only payroll summary.</p>
              </div>
              {isAdminOrHr && (
                <div className="shift-heading-actions">
                  <input type="date" value={otGenFrom} onChange={(e) => setOtGenFrom(e.target.value)} style={{ padding: "6px 8px", borderRadius: 7, border: "1px solid #cbd5e1" }} />
                  <input type="date" value={otGenTo} onChange={(e) => setOtGenTo(e.target.value)} style={{ padding: "6px 8px", borderRadius: 7, border: "1px solid #cbd5e1" }} />
                  <button type="button" className="shift-btn secondary sm" onClick={generateOvertime}>
                    Scan Attendance
                  </button>
                </div>
              )}
            </div>
            <div className="shift-filters">
              <select value={overtimeStatusFilter} onChange={(e) => setOvertimeStatusFilter(e.target.value)}>
                <option value="">All Statuses</option>
                {["Pending", "Approved", "Rejected"].map((s) => <option key={s} value={s}>{s}</option>)}
              </select>
            </div>
            <div className="shift-table-wrap">
              {overtimeRecords.length === 0 ? (
                <div className="shift-empty">No overtime records found.</div>
              ) : (
                <table className="shift-table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Department</th>
                      <th>Shift Date</th>
                      <th>Regular</th>
                      <th>Overtime</th>
                      <th>Status</th>
                      <th>Reviewer</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {overtimeRecords.map((o) => (
                      <tr key={o.id}>
                        <td><strong>{o.employeeName}</strong></td>
                        <td>{o.departmentName}</td>
                        <td>{formatDate(o.shiftDate || o.createdAt)}</td>
                        <td>{o.regularHours}h</td>
                        <td><strong>{o.overtimeHours}h</strong></td>
                        <td><ShiftStatusBadge status={o.approvalStatus} /></td>
                        <td>{o.approvedByName || "—"}</td>
                        <td>
                          {o.approvalStatus === "Pending" && isAdminOrHr && (
                            <div className="shift-table-actions">
                              <button type="button" className="shift-btn sm success" onClick={() => { setDecisionModal({ type: "overtime", action: "approve", item: o }); setDecisionComment(""); }}>
                                <Check size={14} /> Approve
                              </button>
                              <button type="button" className="shift-btn sm danger" onClick={() => { setDecisionModal({ type: "overtime", action: "reject", item: o }); setDecisionComment(""); }}>
                                <X size={14} /> Reject
                              </button>
                            </div>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>
          </div>

          <div className="shift-panel">
            <div className="shift-panel-heading">
              <div>
                <h3>Approved Overtime Payroll Reference (Read-Only)</h3>
                <p>Summary of approved overtime hours — does not alter payroll calculations.</p>
              </div>
              <div className="shift-heading-actions">
                <select value={otMonth} onChange={(e) => setOtMonth(Number(e.target.value))} style={{ padding: "6px 8px", borderRadius: 7, border: "1px solid #cbd5e1" }}>
                  {Array.from({ length: 12 }, (_, i) => (
                    <option key={i + 1} value={i + 1}>
                      {new Date(2000, i, 1).toLocaleString("en-US", { month: "long" })}
                    </option>
                  ))}
                </select>
                <input type="number" value={otYear} onChange={(e) => setOtYear(Number(e.target.value))} style={{ width: 88, padding: "6px 8px", borderRadius: 7, border: "1px solid #cbd5e1" }} />
              </div>
            </div>
            <div className="shift-table-wrap">
              {otPayrollSummary.length === 0 ? (
                <div className="shift-empty">No approved overtime hours for this period.</div>
              ) : (
                <table className="shift-table">
                  <thead>
                    <tr>
                      <th>Employee</th>
                      <th>Department</th>
                      <th>Records</th>
                      <th>Regular Hours</th>
                      <th>Approved OT Hours</th>
                    </tr>
                  </thead>
                  <tbody>
                    {otPayrollSummary.map((row) => (
                      <tr key={row.employeeId}>
                        <td><strong>{row.employeeName}</strong></td>
                        <td>{row.departmentName}</td>
                        <td>{row.approvedRecordCount}</td>
                        <td>{row.totalRegularHours}h</td>
                        <td><strong>{row.totalApprovedOvertimeHours}h</strong></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>
          </div>
        </>
      )}

      {/* STAFFING COVERAGE */}
      {activeTab === "Staffing" && (
        <>
          <div className="shift-panel">
            <div className="shift-panel-heading">
              <div>
                <h3>Staffing Coverage (Next 7 Days)</h3>
                <p>Compare required headcount with assigned employees.</p>
              </div>
              <button type="button" className="shift-btn primary sm" onClick={() => {
                setReqForm({
                  id: null, departmentId: "", shiftTemplateId: "",
                  requiredEmployeeCount: 1, effectiveFrom: toDateInput(), effectiveUntil: "", isActive: true
                });
                setReqFormOpen(true);
              }}>
                <Plus size={15} /> Add Requirement
              </button>
            </div>
            <StaffingCoverageCards coverage={coverageItems} />
          </div>

          <div className="shift-panel">
            <div className="shift-panel-heading">
              <h3>Configured Staffing Requirements</h3>
            </div>
            <div className="shift-table-wrap">
              {requirements.length === 0 ? (
                <div className="shift-empty">No staffing requirements configured.</div>
              ) : (
                <table className="shift-table">
                  <thead>
                    <tr>
                      <th>Department</th>
                      <th>Shift Template</th>
                      <th>Required Staff</th>
                      <th>Effective</th>
                      <th>Status</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {requirements.map((r) => (
                      <tr key={r.id}>
                        <td><strong>{r.departmentName}</strong></td>
                        <td>{r.shiftTemplateName}</td>
                        <td>{r.requiredEmployeeCount}</td>
                        <td>{formatDate(r.effectiveFrom)} – {r.effectiveUntil ? formatDate(r.effectiveUntil) : "Ongoing"}</td>
                        <td><ShiftStatusBadge status={r.isActive ? "Active" : "Inactive"} /></td>
                        <td>
                          <button type="button" className="shift-icon-btn" onClick={() => {
                            setReqForm({
                              id: r.id,
                              departmentId: String(r.departmentId),
                              shiftTemplateId: String(r.shiftTemplateId),
                              requiredEmployeeCount: r.requiredEmployeeCount,
                              effectiveFrom: String(r.effectiveFrom).slice(0, 10),
                              effectiveUntil: r.effectiveUntil ? String(r.effectiveUntil).slice(0, 10) : "",
                              isActive: r.isActive
                            });
                            setReqFormOpen(true);
                          }}>
                            <Pencil size={15} />
                          </button>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              )}
            </div>
          </div>
        </>
      )}

      {/* REPORTS (Phase 12) */}
      {activeTab === "Reports" && (
        <ShiftReports
          departments={departments}
          employees={employees}
          templates={templateOptions}
          isAdminOrHr={isAdminOrHr}
        />
      )}

      {/* MODALS */}
      {tplModal && (
        <ShiftTemplateForm
          template={tplModal === "new" ? null : tplModal}
          departments={departments}
          saving={tplSaving}
          onSave={saveTemplate}
          onClose={() => setTplModal(null)}
        />
      )}

      {assignModal && (
        <ShiftAssignmentForm
          editingAssignment={assignModal === "new" ? null : assignModal}
          employees={employees}
          departments={departments}
          templates={templateOptions}
          onClose={() => setAssignModal(null)}
          onSaved={async (msg) => {
            setAssignModal(null);
            setNotice(msg);
            await refreshActiveTab();
          }}
        />
      )}

      {selectedShift && (
        <ShiftDetailsModal
          shift={selectedShift}
          canManage={isAdminOrHr}
          onClose={() => setSelectedShift(null)}
          onEdit={(s) => { setSelectedShift(null); setAssignModal(s); }}
          onCancel={cancelShift}
        />
      )}

      {decisionModal && (
        <div className="shift-modal-overlay" onClick={() => setDecisionModal(null)}>
          <div className="shift-modal small" onClick={(e) => e.stopPropagation()}>
            <div className="shift-modal-heading">
              <div>
                <h3>{decisionModal.action === "approve" ? "Approve" : "Reject"} Request</h3>
                <p>Add review comments for the audit trail.</p>
              </div>
              <button type="button" onClick={() => setDecisionModal(null)}>×</button>
            </div>
            <form onSubmit={submitDecision}>
              <label className="shift-field">
                {decisionModal.action === "reject" ? "Rejection Reason (required)" : "Comments (optional)"}
                <textarea
                  rows={3}
                  value={decisionComment}
                  onChange={(e) => setDecisionComment(e.target.value)}
                  required={decisionModal.action === "reject"}
                  maxLength={1000}
                />
              </label>
              <div className="shift-modal-actions">
                <button type="button" className="shift-btn" onClick={() => setDecisionModal(null)}>Cancel</button>
                <button type="submit" className={`shift-btn ${decisionModal.action === "approve" ? "primary" : "danger"}`}>
                  Confirm {decisionModal.action === "approve" ? "Approval" : "Rejection"}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {reqFormOpen && (
        <div className="shift-modal-overlay" onClick={() => setReqFormOpen(false)}>
          <div className="shift-modal small" onClick={(e) => e.stopPropagation()}>
            <div className="shift-modal-heading">
              <h3>{reqForm.id ? "Edit Staffing Requirement" : "New Staffing Requirement"}</h3>
              <button type="button" onClick={() => setReqFormOpen(false)}>×</button>
            </div>
            <form onSubmit={saveRequirement}>
              <div className="shift-form-grid">
                <label>
                  Department
                  <select value={reqForm.departmentId} onChange={(e) => setReqForm({ ...reqForm, departmentId: e.target.value })} required>
                    <option value="">Select department...</option>
                    {departments.map((d) => <option key={d.id} value={d.id}>{d.name}</option>)}
                  </select>
                </label>
                <label>
                  Shift Template
                  <select value={reqForm.shiftTemplateId} onChange={(e) => setReqForm({ ...reqForm, shiftTemplateId: e.target.value })} required>
                    <option value="">Select template...</option>
                    {templateOptions.map((t) => <option key={t.id} value={t.id}>{t.name}</option>)}
                  </select>
                </label>
                <label>
                  Required Employee Count
                  <input type="number" min={1} max={1000} value={reqForm.requiredEmployeeCount} onChange={(e) => setReqForm({ ...reqForm, requiredEmployeeCount: e.target.value })} required />
                </label>
                <label>
                  Effective From
                  <input type="date" value={reqForm.effectiveFrom} onChange={(e) => setReqForm({ ...reqForm, effectiveFrom: e.target.value })} required />
                </label>
                <label>
                  Effective Until (optional)
                  <input type="date" value={reqForm.effectiveUntil} onChange={(e) => setReqForm({ ...reqForm, effectiveUntil: e.target.value })} />
                </label>
                <label className="shift-checkbox">
                  <input type="checkbox" checked={reqForm.isActive} onChange={(e) => setReqForm({ ...reqForm, isActive: e.target.checked })} />
                  Active
                </label>
              </div>
              <div className="shift-modal-actions">
                <button type="button" className="shift-btn" onClick={() => setReqFormOpen(false)}>Cancel</button>
                <button type="submit" className="shift-btn primary">Save</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}

export default ShiftSchedulingManagement;

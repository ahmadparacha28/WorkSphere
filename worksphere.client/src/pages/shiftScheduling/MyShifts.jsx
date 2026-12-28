import { useCallback, useEffect, useState } from "react";
import {
  CalendarDays,
  ArrowLeftRight,
  CalendarClock,
  UserCheck,
  RefreshCw,
  Plus,
  Trash2,
  Check,
  X
} from "lucide-react";
import { shiftSchedulingService } from "../../services/shiftSchedulingService";
import ShiftCalendar from "../../components/shiftScheduling/ShiftCalendar";
import ShiftDetailsModal from "../../components/shiftScheduling/ShiftDetailsModal";
import ShiftStatusBadge from "../../components/shiftScheduling/ShiftStatusBadge";
import {
  WEEKDAY_NAMES,
  formatDate,
  formatTime,
  getErrorMessage,
  getList,
  toDateInput,
  toDateTimeLocal,
  toTimeSpan
} from "../../components/shiftScheduling/shiftUtils";
import "./ShiftScheduling.css";

function MyShifts({ employeeId = null }) {
  const [activeTab, setActiveTab] = useState("Schedule");
  const [view, setView] = useState("weekly");
  const [anchorDate, setAnchorDate] = useState(toDateInput());

  const [overview, setOverview] = useState(null);
  const [upcomingShifts, setUpcomingShifts] = useState([]);
  const [colleagues, setColleagues] = useState([]);
  const [swapRequests, setSwapRequests] = useState([]);
  const [changeRequests, setChangeRequests] = useState([]);
  const [availability, setAvailability] = useState([]);

  const [selectedShift, setSelectedShift] = useState(null);
  const [swapModalShift, setSwapModalShift] = useState(null);
  const [swapForm, setSwapForm] = useState({ targetEmployeeId: "", reason: "" });

  const [changeModalShift, setChangeModalShift] = useState(null);
  const [changeForm, setChangeForm] = useState({
    requestedStart: "",
    requestedEnd: "",
    requestedBreakDurationMinutes: "",
    reason: ""
  });

  const [availForm, setAvailForm] = useState({
    mode: "recurring",
    dayOfWeek: 1,
    specificDate: toDateInput(),
    availableFrom: "08:00",
    availableUntil: "17:00",
    isAvailable: true,
    effectiveFrom: toDateInput(),
    effectiveUntil: "",
    notes: ""
  });

  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  const loadSchedule = useCallback(async () => {
    const [overviewRes, upcomingRes] = await Promise.all([
      shiftSchedulingService.getMyShifts({ view, anchorDate }),
      shiftSchedulingService.getMyUpcomingShifts(30)
    ]);
    setOverview(overviewRes.data);
    setUpcomingShifts(Array.isArray(upcomingRes.data) ? upcomingRes.data : []);
  }, [view, anchorDate]);

  const loadSwaps = useCallback(async () => {
    const [swapsRes, colRes] = await Promise.all([
      shiftSchedulingService.getSwapRequests({ page: 1, pageSize: 100 }),
      shiftSchedulingService.getEligibleColleagues()
    ]);
    setSwapRequests(getList(swapsRes.data));
    setColleagues(Array.isArray(colRes.data) ? colRes.data : []);
  }, []);

  const loadChanges = useCallback(async () => {
    const res = await shiftSchedulingService.getChangeRequests({ page: 1, pageSize: 100 });
    setChangeRequests(getList(res.data));
  }, []);

  const loadAvailability = useCallback(async () => {
    const res = await shiftSchedulingService.getMyAvailability();
    setAvailability(Array.isArray(res.data) ? res.data : []);
  }, []);

  const refresh = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      if (activeTab === "Schedule") await loadSchedule();
      else if (activeTab === "Swaps") await loadSwaps();
      else if (activeTab === "Changes") await loadChanges();
      else if (activeTab === "Availability") await loadAvailability();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to load your shift information."));
    } finally {
      setLoading(false);
    }
  }, [activeTab, loadSchedule, loadSwaps, loadChanges, loadAvailability]);

  useEffect(() => {
    refresh();
  }, [refresh]);

  const openSwapModal = async (shift) => {
    setSelectedShift(null);
    setSwapModalShift(shift);
    setSwapForm({ targetEmployeeId: "", reason: "" });
    try {
      const res = await shiftSchedulingService.getEligibleColleagues();
      setColleagues(Array.isArray(res.data) ? res.data : []);
    } catch (err) {
      console.error("Failed loading colleagues:", err);
    }
  };

  const submitSwap = async (e) => {
    e.preventDefault();
    if (!swapModalShift) return;
    try {
      await shiftSchedulingService.createSwapRequest({
        originalShiftAssignmentId: swapModalShift.id,
        targetEmployeeId: swapForm.targetEmployeeId ? Number(swapForm.targetEmployeeId) : null,
        reason: swapForm.reason.trim()
      });
      setSwapModalShift(null);
      setNotice("Shift swap request submitted.");
      await loadSwaps();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to submit swap request."));
    }
  };

  const respondSwap = async (req, accepted) => {
    try {
      await shiftSchedulingService.respondToSwapRequest(req.id, { accepted });
      setNotice(accepted ? "You accepted the swap request." : "You declined the swap request.");
      await loadSwaps();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to respond to swap request."));
    }
  };

  const cancelSwap = async (req) => {
    try {
      await shiftSchedulingService.cancelSwapRequest(req.id);
      setNotice("Swap request cancelled.");
      await loadSwaps();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to cancel swap request."));
    }
  };

  const openChangeModal = (shift) => {
    setSelectedShift(null);
    setChangeModalShift(shift);
    setChangeForm({
      requestedStart: toDateTimeLocal(shift.scheduledStart),
      requestedEnd: toDateTimeLocal(shift.scheduledEnd),
      requestedBreakDurationMinutes: String(shift.breakDurationMinutes ?? 0),
      reason: ""
    });
  };

  const submitChange = async (e) => {
    e.preventDefault();
    if (!changeModalShift) return;
    try {
      await shiftSchedulingService.createChangeRequest({
        shiftAssignmentId: changeModalShift.id,
        requestedStart: changeForm.requestedStart,
        requestedEnd: changeForm.requestedEnd,
        requestedBreakDurationMinutes: changeForm.requestedBreakDurationMinutes === ""
          ? null
          : Number(changeForm.requestedBreakDurationMinutes),
        reason: changeForm.reason.trim()
      });
      setChangeModalShift(null);
      setNotice("Shift change request submitted.");
      await loadChanges();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to submit shift change request."));
    }
  };

  const cancelChange = async (req) => {
    try {
      await shiftSchedulingService.cancelChangeRequest(req.id);
      setNotice("Change request cancelled.");
      await loadChanges();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to cancel change request."));
    }
  };

  const addAvailability = async (e) => {
    e.preventDefault();
    try {
      await shiftSchedulingService.createAvailability({
        dayOfWeek: Number(availForm.dayOfWeek),
        specificDate: availForm.mode === "date" ? availForm.specificDate : null,
        availableFrom: availForm.isAvailable ? toTimeSpan(availForm.availableFrom) : null,
        availableUntil: availForm.isAvailable ? toTimeSpan(availForm.availableUntil) : null,
        isAvailable: availForm.isAvailable,
        effectiveFrom: availForm.mode === "date" ? availForm.specificDate : availForm.effectiveFrom,
        effectiveUntil: availForm.mode === "date" ? availForm.specificDate : (availForm.effectiveUntil || null),
        notes: availForm.notes.trim() || null
      });
      setNotice("Availability saved.");
      setAvailForm((prev) => ({ ...prev, notes: "" }));
      await loadAvailability();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to save availability."));
    }
  };

  const deleteAvailability = async (id) => {
    try {
      await shiftSchedulingService.deleteAvailability(id);
      setNotice("Availability removed.");
      await loadAvailability();
    } catch (err) {
      setError(getErrorMessage(err, "Unable to delete availability."));
    }
  };

  const todayShift = overview?.todayShift;
  const upcomingShift = overview?.upcomingShift;

  return (
    <div className="shift-module">
      <div className="shift-heading">
        <div>
          <span className="shift-eyebrow">EMPLOYEE WORKSPACE</span>
          <h2>My Shifts</h2>
          <p>View your schedule, request shift swaps or changes, and manage availability.</p>
        </div>
        <button type="button" className="shift-btn" onClick={refresh} disabled={loading}>
          <RefreshCw size={15} /> Refresh
        </button>
      </div>

      <div className="shift-tabs">
        <button type="button" className={activeTab === "Schedule" ? "active" : ""} onClick={() => setActiveTab("Schedule")}>
          <CalendarDays size={15} /> Schedule
        </button>
        <button type="button" className={activeTab === "Swaps" ? "active" : ""} onClick={() => setActiveTab("Swaps")}>
          <ArrowLeftRight size={15} /> Swap Requests
        </button>
        <button type="button" className={activeTab === "Changes" ? "active" : ""} onClick={() => setActiveTab("Changes")}>
          <CalendarClock size={15} /> Change Requests
        </button>
        <button type="button" className={activeTab === "Availability" ? "active" : ""} onClick={() => setActiveTab("Availability")}>
          <UserCheck size={15} /> Availability
        </button>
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

      {activeTab === "Schedule" && (
        <>
          <div className="shift-my-cards">
            <div className="shift-highlight-card">
              <span className="shift-eyebrow">TODAY&apos;S SHIFT</span>
              {todayShift ? (
                <>
                  <h3 style={{ margin: "4px 0" }}>{todayShift.shiftTemplateName || "Scheduled Shift"}</h3>
                  <strong>{formatTime(todayShift.scheduledStart)} – {formatTime(todayShift.scheduledEnd)}{todayShift.isOvernight ? " (+1d)" : ""}</strong>
                  <span style={{ fontSize: 12, color: "#64748b" }}>
                    {todayShift.departmentName} · {todayShift.breakDurationMinutes}m break · <ShiftStatusBadge status={todayShift.status} />
                  </span>
                </>
              ) : (
                <p style={{ color: "#64748b", margin: "4px 0 0" }}>No shift scheduled for today.</p>
              )}
            </div>

            <div className="shift-highlight-card" style={{ borderLeftColor: "#0ea5e9" }}>
              <span className="shift-eyebrow" style={{ color: "#0284c7" }}>NEXT UPCOMING SHIFT</span>
              {upcomingShift ? (
                <>
                  <h3 style={{ margin: "4px 0" }}>{formatDate(upcomingShift.shiftDate)} · {upcomingShift.shiftTemplateName || "Shift"}</h3>
                  <strong>{formatTime(upcomingShift.scheduledStart)} – {formatTime(upcomingShift.scheduledEnd)}{upcomingShift.isOvernight ? " (+1d)" : ""}</strong>
                  <span style={{ fontSize: 12, color: "#64748b" }}>
                    {upcomingShift.departmentName} · {upcomingShift.scheduledHours}h net
                  </span>
                </>
              ) : (
                <p style={{ color: "#64748b", margin: "4px 0 0" }}>No upcoming shifts found.</p>
              )}
            </div>
          </div>

          <ShiftCalendar
            view={view}
            onViewChange={setView}
            anchorDate={anchorDate}
            onAnchorChange={setAnchorDate}
            shifts={overview?.shifts || []}
            onSelectShift={setSelectedShift}
            showEmployeeName={false}
            allowDaily={false}
          />
        </>
      )}

      {activeTab === "Swaps" && (
        <div className="shift-panel">
          <div className="shift-panel-heading">
            <div>
              <h3>Shift Swap Requests</h3>
              <p>Open any upcoming shift on your calendar to request a swap.</p>
            </div>
            {upcomingShifts.length > 0 && (
              <button
                type="button"
                className="shift-btn primary sm"
                onClick={() => openSwapModal(upcomingShifts[0])}
              >
                <Plus size={15} /> New Swap Request
              </button>
            )}
          </div>
          <div className="shift-table-wrap">
            {swapRequests.length === 0 ? (
              <div className="shift-empty">No shift swap requests yet.</div>
            ) : (
              <table className="shift-table">
                <thead>
                  <tr>
                    <th>Requester</th>
                    <th>Shift</th>
                    <th>Target</th>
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
                      <td>{r.targetEmployeeName || "Open"}</td>
                      <td>{r.reason}</td>
                      <td>{r.targetAccepted === true ? "Accepted" : r.targetAccepted === false ? "Declined" : "Waiting"}</td>
                      <td><ShiftStatusBadge status={r.status} /></td>
                      <td>
                        {r.status === "Pending" && (
                          <div className="shift-table-actions">
                            {(!employeeId || r.requestedByEmployeeId !== employeeId) && (
                              <>
                                <button type="button" className="shift-btn sm success" title="Accept" onClick={() => respondSwap(r, true)}>
                                  <Check size={14} />
                                </button>
                                <button type="button" className="shift-btn sm danger" title="Decline" onClick={() => respondSwap(r, false)}>
                                  <X size={14} />
                                </button>
                              </>
                            )}
                            {(!employeeId || r.requestedByEmployeeId === employeeId) && (
                              <button type="button" className="shift-btn sm" onClick={() => cancelSwap(r)}>
                                Cancel
                              </button>
                            )}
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

      {activeTab === "Changes" && (
        <div className="shift-panel">
          <div className="shift-panel-heading">
            <div>
              <h3>Shift Change Requests</h3>
              <p>Request a different start or end time on an upcoming shift.</p>
            </div>
          </div>
          <div className="shift-table-wrap">
            {changeRequests.length === 0 ? (
              <div className="shift-empty">No shift change requests yet. Open a shift from your schedule to request a change.</div>
            ) : (
              <table className="shift-table">
                <thead>
                  <tr>
                    <th>Current</th>
                    <th>Requested</th>
                    <th>Reason</th>
                    <th>Status</th>
                    <th>Comments</th>
                    <th>Action</th>
                  </tr>
                </thead>
                <tbody>
                  {changeRequests.map((r) => (
                    <tr key={r.id}>
                      <td>{formatDate(r.currentStart)} · {formatTime(r.currentStart)}–{formatTime(r.currentEnd)}</td>
                      <td>{formatDate(r.requestedStart)} · {formatTime(r.requestedStart)}–{formatTime(r.requestedEnd)}</td>
                      <td>{r.reason}</td>
                      <td><ShiftStatusBadge status={r.status} /></td>
                      <td>{r.reviewComments || "—"}</td>
                      <td>
                        {r.status === "Pending" && (
                          <button type="button" className="shift-btn sm" onClick={() => cancelChange(r)}>Cancel</button>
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

      {activeTab === "Availability" && (
        <>
          <div className="shift-panel">
            <div className="shift-panel-heading">
              <h3>Declare Availability</h3>
            </div>
            <form onSubmit={addAvailability} style={{ padding: 16 }}>
              <div className="shift-form-grid">
                <label>
                  Rule Type
                  <select value={availForm.mode} onChange={(e) => setAvailForm({ ...availForm, mode: e.target.value })}>
                    <option value="recurring">Recurring Weekday</option>
                    <option value="date">Specific Date Exception</option>
                  </select>
                </label>

                {availForm.mode === "recurring" ? (
                  <label>
                    Weekday
                    <select value={availForm.dayOfWeek} onChange={(e) => setAvailForm({ ...availForm, dayOfWeek: Number(e.target.value) })}>
                      {WEEKDAY_NAMES.map((name, idx) => <option key={name} value={idx}>{name}</option>)}
                    </select>
                  </label>
                ) : (
                  <label>
                    Specific Date
                    <input type="date" value={availForm.specificDate} onChange={(e) => setAvailForm({ ...availForm, specificDate: e.target.value })} required />
                  </label>
                )}

                <label className="shift-checkbox shift-full">
                  <input type="checkbox" checked={availForm.isAvailable} onChange={(e) => setAvailForm({ ...availForm, isAvailable: e.target.checked })} />
                  Available during this day / time window
                </label>

                {availForm.isAvailable && (
                  <>
                    <label>
                      Available From
                      <input type="time" value={availForm.availableFrom} onChange={(e) => setAvailForm({ ...availForm, availableFrom: e.target.value })} />
                    </label>
                    <label>
                      Available Until
                      <input type="time" value={availForm.availableUntil} onChange={(e) => setAvailForm({ ...availForm, availableUntil: e.target.value })} />
                    </label>
                  </>
                )}

                {availForm.mode === "recurring" && (
                  <>
                    <label>
                      Effective From
                      <input type="date" value={availForm.effectiveFrom} onChange={(e) => setAvailForm({ ...availForm, effectiveFrom: e.target.value })} required />
                    </label>
                    <label>
                      Effective Until (optional)
                      <input type="date" value={availForm.effectiveUntil} onChange={(e) => setAvailForm({ ...availForm, effectiveUntil: e.target.value })} />
                    </label>
                  </>
                )}

                <label className="shift-full">
                  Notes
                  <input value={availForm.notes} onChange={(e) => setAvailForm({ ...availForm, notes: e.target.value })} maxLength={500} placeholder="Optional notes..." />
                </label>
              </div>
              <div className="shift-modal-actions">
                <button type="submit" className="shift-btn primary">Save Availability</button>
              </div>
            </form>
          </div>

          <div className="shift-panel">
            <div className="shift-panel-heading">
              <h3>My Availability Rules</h3>
            </div>
            <div className="shift-table-wrap">
              {availability.length === 0 ? (
                <div className="shift-empty">No availability rules configured yet.</div>
              ) : (
                <table className="shift-table">
                  <thead>
                    <tr>
                      <th>Day / Date</th>
                      <th>Status</th>
                      <th>Window</th>
                      <th>Effective</th>
                      <th>Notes</th>
                      <th>Action</th>
                    </tr>
                  </thead>
                  <tbody>
                    {availability.map((a) => (
                      <tr key={a.id}>
                        <td><strong>{a.specificDate ? formatDate(a.specificDate) : WEEKDAY_NAMES[a.dayOfWeek]}</strong></td>
                        <td><ShiftStatusBadge status={a.isAvailable ? "Active" : "Inactive"} /></td>
                        <td>{a.isAvailable ? (a.availableFrom && a.availableUntil ? `${formatTime(a.availableFrom)}–${formatTime(a.availableUntil)}` : "Any time") : "Unavailable"}</td>
                        <td>{formatDate(a.effectiveFrom)} – {a.effectiveUntil ? formatDate(a.effectiveUntil) : "Ongoing"}</td>
                        <td>{a.notes || "—"}</td>
                        <td>
                          <button type="button" className="shift-icon-btn danger" onClick={() => deleteAvailability(a.id)}>
                            <Trash2 size={15} />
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

      {selectedShift && (
        <ShiftDetailsModal
          shift={selectedShift}
          canManage={false}
          onClose={() => setSelectedShift(null)}
          onRequestSwap={openSwapModal}
          onRequestChange={openChangeModal}
        />
      )}

      {swapModalShift && (
        <div className="shift-modal-overlay" onClick={() => setSwapModalShift(null)}>
          <div className="shift-modal small" onClick={(e) => e.stopPropagation()}>
            <div className="shift-modal-heading">
              <div>
                <h3>Request Shift Swap</h3>
                <p>{formatDate(swapModalShift.shiftDate)} · {formatTime(swapModalShift.scheduledStart)}–{formatTime(swapModalShift.scheduledEnd)}</p>
              </div>
              <button type="button" onClick={() => setSwapModalShift(null)}>×</button>
            </div>
            <form onSubmit={submitSwap}>
              <div className="shift-form-grid">
                <label className="shift-full">
                  Colleague (leave empty for an open swap request)
                  <select value={swapForm.targetEmployeeId} onChange={(e) => setSwapForm({ ...swapForm, targetEmployeeId: e.target.value })}>
                    <option value="">Open to any eligible colleague</option>
                    {colleagues.map((c) => (
                      <option key={c.employeeId} value={c.employeeId}>
                        {c.fullName} — {c.departmentName}
                      </option>
                    ))}
                  </select>
                </label>
                <label className="shift-full">
                  Reason
                  <textarea rows={3} value={swapForm.reason} onChange={(e) => setSwapForm({ ...swapForm, reason: e.target.value })} required maxLength={1000} />
                </label>
              </div>
              <div className="shift-modal-actions">
                <button type="button" className="shift-btn" onClick={() => setSwapModalShift(null)}>Cancel</button>
                <button type="submit" className="shift-btn primary">Submit Request</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {changeModalShift && (
        <div className="shift-modal-overlay" onClick={() => setChangeModalShift(null)}>
          <div className="shift-modal small" onClick={(e) => e.stopPropagation()}>
            <div className="shift-modal-heading">
              <div>
                <h3>Request Shift Change</h3>
                <p>Current: {formatDate(changeModalShift.shiftDate)} · {formatTime(changeModalShift.scheduledStart)}–{formatTime(changeModalShift.scheduledEnd)}</p>
              </div>
              <button type="button" onClick={() => setChangeModalShift(null)}>×</button>
            </div>
            <form onSubmit={submitChange}>
              <div className="shift-form-grid">
                <label>
                  Requested Start
                  <input type="datetime-local" value={changeForm.requestedStart} onChange={(e) => setChangeForm({ ...changeForm, requestedStart: e.target.value })} required />
                </label>
                <label>
                  Requested End
                  <input type="datetime-local" value={changeForm.requestedEnd} onChange={(e) => setChangeForm({ ...changeForm, requestedEnd: e.target.value })} required />
                </label>
                <label className="shift-full">
                  Requested Break (minutes)
                  <input type="number" min={0} max={720} value={changeForm.requestedBreakDurationMinutes} onChange={(e) => setChangeForm({ ...changeForm, requestedBreakDurationMinutes: e.target.value })} />
                </label>
                <label className="shift-full">
                  Reason
                  <textarea rows={3} value={changeForm.reason} onChange={(e) => setChangeForm({ ...changeForm, reason: e.target.value })} required maxLength={1000} />
                </label>
              </div>
              <div className="shift-modal-actions">
                <button type="button" className="shift-btn" onClick={() => setChangeModalShift(null)}>Cancel</button>
                <button type="submit" className="shift-btn primary">Submit Request</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}

export default MyShifts;

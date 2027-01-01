import { useEffect, useMemo, useState } from "react";
import { ChevronLeft, ChevronRight, AlertTriangle } from "lucide-react";
import { addDays, dateKey, formatTime, getWeekStartMonday, toDateInput } from "./shiftUtils";
import { workCalendarService } from "../../services/workCalendarService";

const DAY_HEADERS = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];

function ShiftCalendar({
  view,
  onViewChange,
  anchorDate,
  onAnchorChange,
  shifts = [],
  onSelectShift,
  showEmployeeName = true,
  allowDaily = true,
  departmentId
}) {
  const [calendarDays, setCalendarDays] = useState([]);
  const [calendarError, setCalendarError] = useState("");
  const anchor = new Date(`${anchorDate}T00:00:00`);
  const todayStr = toDateInput(new Date());

  const byDate = shifts.reduce((acc, shift) => {
    const key = dateKey(shift.shiftDate);
    if (!acc[key]) acc[key] = [];
    acc[key].push(shift);
    return acc;
  }, {});

  const movePeriod = (delta) => {
    const next = new Date(anchor);
    if (view === "daily") {
      next.setDate(next.getDate() + delta);
    } else if (view === "monthly") {
      next.setMonth(next.getMonth() + delta);
    } else {
      next.setDate(next.getDate() + delta * 7);
    }
    onAnchorChange(toDateInput(next));
  };

  const periodLabel = () => {
    if (view === "daily") {
      return anchor.toLocaleDateString("en-GB", {
        weekday: "long", day: "2-digit", month: "long", year: "numeric"
      });
    }
    if (view === "monthly") {
      return anchor.toLocaleDateString("en-GB", { month: "long", year: "numeric" });
    }
    const start = getWeekStartMonday(anchor);
    const end = addDays(start, 6);
    return `${start.toLocaleDateString("en-GB", { day: "2-digit", month: "short" })} – ${end.toLocaleDateString("en-GB", { day: "2-digit", month: "short", year: "numeric" })}`;
  };

  let cells = [];
  if (view === "daily") {
    cells = [{ date: anchor, inMonth: true }];
  } else if (view === "weekly") {
    const start = getWeekStartMonday(anchor);
    cells = Array.from({ length: 7 }, (_, i) => ({
      date: addDays(start, i),
      inMonth: true
    }));
  } else {
    const first = new Date(anchor.getFullYear(), anchor.getMonth(), 1);
    const last = new Date(anchor.getFullYear(), anchor.getMonth() + 1, 0);
    const gridStart = getWeekStartMonday(first);
    const totalDays = Math.ceil(((last - gridStart) / 86400000 + 1) / 7) * 7;
    cells = Array.from({ length: totalDays }, (_, i) => {
      const d = addDays(gridStart, i);
      return { date: d, inMonth: d.getMonth() === anchor.getMonth() };
    });
  }

  const calendarFrom = cells.length ? toDateInput(cells[0].date) : anchorDate;
  const calendarTo = cells.length ? toDateInput(cells[cells.length - 1].date) : anchorDate;
  const calendarLookup = useMemo(
    () => Object.fromEntries(calendarDays.map(day => [day.date, day])),
    [calendarDays]
  );

  useEffect(() => {
    let active = true;
    workCalendarService.getCalendarDays({
      fromDate: calendarFrom,
      toDate: calendarTo,
      departmentId: departmentId || undefined
    })
      .then(response => {
        if (!active) return;
        setCalendarDays(response.data);
        setCalendarError("");
      })
      .catch(error => {
        if (active) {
          setCalendarError(error.response?.data?.message || "Calendar information could not be loaded.");
        }
      });
    return () => { active = false; };
  }, [calendarFrom, calendarTo, departmentId]);

  return (
    <div className="shift-panel">
      <div className="shift-calendar-toolbar">
        <div className="shift-calendar-nav">
          <button type="button" className="shift-icon-btn" onClick={() => movePeriod(-1)} aria-label="Previous">
            <ChevronLeft size={16} />
          </button>
          <button type="button" className="shift-btn sm" onClick={() => onAnchorChange(todayStr)}>
            Today
          </button>
          <button type="button" className="shift-icon-btn" onClick={() => movePeriod(1)} aria-label="Next">
            <ChevronRight size={16} />
          </button>
          <strong style={{ marginLeft: 8, fontSize: 15 }}>{periodLabel()}</strong>
        </div>

        <div className="shift-heading-actions">
          {allowDaily && (
            <button
              type="button"
              className={`shift-btn sm ${view === "daily" ? "secondary" : ""}`}
              onClick={() => onViewChange("daily")}
            >
              Day
            </button>
          )}
          <button
            type="button"
            className={`shift-btn sm ${view === "weekly" ? "secondary" : ""}`}
            onClick={() => onViewChange("weekly")}
          >
            Week
          </button>
          <button
            type="button"
            className={`shift-btn sm ${view === "monthly" ? "secondary" : ""}`}
            onClick={() => onViewChange("monthly")}
          >
            Month
          </button>
        </div>
      </div>

      {calendarError && <div className="shift-calendar-error" role="alert">{calendarError}</div>}

      {view === "daily" ? (
        <div style={{ padding: 16, display: "grid", gap: 8 }}>
          {calendarLookup[toDateInput(anchor)]?.isWeeklyOff && (
            <div className="shift-calendar-status weekly-off">Weekly off</div>
          )}
          {(calendarLookup[toDateInput(anchor)]?.holidays || []).map(holiday => (
            <div className="shift-calendar-status holiday" key={holiday.id}>
              {holiday.name} · {holiday.holidayType}{holiday.isHalfDay ? " · Half day" : ""}
            </div>
          ))}
          {(byDate[toDateInput(anchor)] || []).length === 0 ? (
            <div className="shift-empty">No shifts scheduled for this day.</div>
          ) : (
            (byDate[toDateInput(anchor)] || []).map((shift) => {
              const hasConflict = Boolean(shift.conflictDetails);
              const statusClass = shift.status?.toLowerCase();
              return (
                <button
                  key={shift.id}
                  type="button"
                  className={`shift-chip ${statusClass === "cancelled" ? "cancelled" : statusClass === "completed" ? "completed" : hasConflict ? "conflict" : ""}`}
                  style={{ padding: 10 }}
                  onClick={() => onSelectShift?.(shift)}
                >
                  <strong>
                    {showEmployeeName ? `${shift.employeeName} — ` : ""}
                    {shift.shiftTemplateName || "Custom Shift"}
                    {hasConflict ? " ⚠" : ""}
                  </strong>
                  <span>
                    {formatTime(shift.scheduledStart)} – {formatTime(shift.scheduledEnd)} · {shift.departmentName} · {shift.status}
                  </span>
                </button>
              );
            })
          )}
        </div>
      ) : (
        <div className="shift-calendar-grid">
          {DAY_HEADERS.map((d) => (
            <div key={d} className="shift-calendar-day-header">{d}</div>
          ))}
          {cells.map(({ date, inMonth }) => {
            const key = toDateInput(date);
            const dayShifts = byDate[key] || [];
            const calendarDay = calendarLookup[key];
            const isToday = key === todayStr;

            return (
              <div
                key={key}
                className={`shift-calendar-cell ${!inMonth ? "muted" : ""} ${isToday ? "today" : ""} ${calendarDay?.isWeeklyOff ? "calendar-weekly-off" : ""} ${calendarDay?.holidays?.length ? "calendar-holiday" : ""}`}
              >
                <div className="shift-calendar-date">
                  <span>{date.getDate()}</span>
                  {dayShifts.length > 0 && <small>{dayShifts.length}</small>}
                </div>
                {calendarDay?.isWeeklyOff && <small className="shift-calendar-day-status">Weekly off</small>}
                {calendarDay?.holidays?.slice(0, 1).map(holiday => (
                  <small className="shift-calendar-holiday" key={holiday.id}>
                    {holiday.name}{holiday.isHalfDay ? " · Half day" : ""}
                  </small>
                ))}
                {dayShifts.map((shift) => {
                  const hasConflict = Boolean(shift.conflictDetails);
                  const statusClass = shift.status?.toLowerCase();
                  return (
                    <button
                      key={shift.id}
                      type="button"
                      className={`shift-chip ${statusClass === "cancelled" ? "cancelled" : statusClass === "completed" ? "completed" : hasConflict ? "conflict" : ""}`}
                      onClick={() => onSelectShift?.(shift)}
                    >
                      <strong>
                        {hasConflict && <AlertTriangle size={10} style={{ marginRight: 3 }} />}
                        {showEmployeeName ? shift.employeeName : (shift.shiftTemplateName || "Shift")}
                      </strong>
                      <span>
                        {formatTime(shift.scheduledStart)}–{formatTime(shift.scheduledEnd)}
                        {shift.isOvernight ? " +1" : ""}
                      </span>
                    </button>
                  );
                })}
              </div>
            );
          })}
        </div>
      )}
    </div>
  );
}

export default ShiftCalendar;

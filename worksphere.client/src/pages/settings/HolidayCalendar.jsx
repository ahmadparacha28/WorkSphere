import { useCallback, useEffect, useMemo, useState } from "react";
import { ChevronLeft, ChevronRight, Plus, Search, Pencil, Trash2, X } from "lucide-react";
import { useAuth } from "../../context/AuthContext";
import api from "../../services/api";
import { workCalendarService } from "../../services/workCalendarService";
import "./HolidayCalendar.css";

const TYPES = ["Public Holiday", "Company Holiday", "Regional Holiday", "Department Holiday"];
const DAY_HEADERS = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"];
const blankHoliday = {
  id: null,
  name: "",
  description: "",
  date: "",
  holidayType: "Company Holiday",
  isHalfDay: false,
  isRecurring: false,
  departmentId: ""
};

const dateKey = date => [
  date.getFullYear(),
  String(date.getMonth() + 1).padStart(2, "0"),
  String(date.getDate()).padStart(2, "0")
].join("-");

const getMonthGrid = month => {
  const first = new Date(month.getFullYear(), month.getMonth(), 1);
  const offset = (first.getDay() + 6) % 7;
  const start = new Date(first);
  start.setDate(first.getDate() - offset);
  const end = new Date(month.getFullYear(), month.getMonth() + 1, 0);
  const total = Math.ceil((offset + end.getDate()) / 7) * 7;
  return Array.from({ length: total }, (_, index) => {
    const date = new Date(start);
    date.setDate(start.getDate() + index);
    return { date, inMonth: date.getMonth() === month.getMonth() };
  });
};

export default function HolidayCalendar() {
  const { user } = useAuth();
  const roles = (user?.roles || []).map(role => role.toLowerCase());
  const canEdit = roles.some(role => ["admin", "hr"].includes(role));
  const [month, setMonth] = useState(() => new Date(new Date().getFullYear(), new Date().getMonth(), 1));
  const monthGrid = useMemo(() => getMonthGrid(month), [month]);
  const [calendarDays, setCalendarDays] = useState([]);
  const [holidays, setHolidays] = useState([]);
  const [departments, setDepartments] = useState([]);
  const [selectedDate, setSelectedDate] = useState(() => dateKey(new Date()));
  const [search, setSearch] = useState("");
  const [typeFilter, setTypeFilter] = useState("");
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [form, setForm] = useState(blankHoliday);

  const fromDate = dateKey(monthGrid[0].date);
  const toDate = dateKey(monthGrid[monthGrid.length - 1].date);

  const loadCalendar = useCallback(async () => {
    try {
      const [calendarResponse, listResponse] = await Promise.all([
        workCalendarService.getCalendarDays({ fromDate, toDate }),
        workCalendarService.getHolidays({
          year: month.getFullYear(),
          month: month.getMonth() + 1,
          holidayType: typeFilter || undefined,
          search: search.trim() || undefined,
          page: 1,
          pageSize: 100
        })
      ]);
      setCalendarDays(calendarResponse.data);
      setHolidays(listResponse.data.data);
      setError("");
    } catch (requestError) {
      setError(requestError.response?.data?.message || "Could not load the holiday calendar.");
    } finally {
      setLoading(false);
    }
  }, [fromDate, toDate, month, typeFilter, search]);

  useEffect(() => {
    loadCalendar();
  }, [loadCalendar]);

  useEffect(() => {
    if (!canEdit) return;
    api.get("/Department")
      .then(response => setDepartments(response.data || []))
      .catch(requestError => {
        setError(requestError.response?.data?.message || "Could not load departments.");
      });
  }, [canEdit]);

  const calendarLookup = useMemo(
    () => Object.fromEntries(calendarDays.map(day => [day.date, day])),
    [calendarDays]
  );
  const selectedCalendarDay = calendarLookup[selectedDate];
  const monthLabel = month.toLocaleDateString("en-US", { month: "long", year: "numeric" });

  const openNew = date => {
    setSelectedDate(date);
    setForm({ ...blankHoliday, date });
    setError("");
    setNotice("");
  };

  const openEdit = holiday => {
    setForm({
      id: holiday.id,
      name: holiday.name,
      description: holiday.description || "",
      date: holiday.date,
      holidayType: holiday.holidayType,
      isHalfDay: holiday.isHalfDay,
      isRecurring: holiday.isRecurring,
      departmentId: holiday.departmentId ? String(holiday.departmentId) : ""
    });
    setError("");
    setNotice("");
  };

  const submitHoliday = async event => {
    event.preventDefault();
    if (!form.name.trim() || !form.date) {
      setError("Enter a holiday name and date.");
      return;
    }
    if (form.holidayType === "Department Holiday" && !form.departmentId) {
      setError("Select a department for a department holiday.");
      return;
    }

    const payload = {
      name: form.name.trim(),
      description: form.description.trim() || null,
      date: form.date,
      holidayType: form.holidayType,
      isHalfDay: form.isHalfDay,
      isRecurring: form.isRecurring,
      departmentId: form.departmentId ? Number(form.departmentId) : null
    };

    setSaving(true);
    setError("");
    setNotice("");
    try {
      if (form.id) await workCalendarService.updateHoliday(form.id, payload);
      else await workCalendarService.createHoliday(payload);
      setForm(blankHoliday);
      setNotice(form.id ? "Holiday updated." : "Holiday created.");
      await loadCalendar();
    } catch (requestError) {
      setError(requestError.response?.data?.message || "Could not save this holiday.");
    } finally {
      setSaving(false);
    }
  };

  const deleteHoliday = async holiday => {
    if (saving) return;
    if (!window.confirm(`Delete "${holiday.name}" from the holiday calendar?`)) return;
    setError("");
    setNotice("");
    setSaving(true);
    try {
      await workCalendarService.deleteHoliday(holiday.id);
      setNotice("Holiday deleted.");
      await loadCalendar();
    } catch (requestError) {
      setError(requestError.response?.data?.message || "Could not delete this holiday.");
    } finally {
      setSaving(false);
    }
  };

  const changeMonth = delta => {
    const next = new Date(month.getFullYear(), month.getMonth() + delta, 1);
    setLoading(true);
    setMonth(next);
    setSelectedDate(dateKey(next));
  };

  return (
    <div className="holiday-calendar-page">
      <header className="calendar-settings-heading">
        <div>
          <h2>Holiday Calendar</h2>
          <p>Manage organization holidays and review working days and weekly offs.</p>
        </div>
        {canEdit && (
          <button type="button" className="calendar-settings-button primary" onClick={() => openNew(selectedDate)}>
            <Plus size={16} /> Add holiday
          </button>
        )}
      </header>

      {notice && <div className="calendar-settings-alert success" role="status">{notice}</div>}
      {error && <div className="calendar-settings-alert error" role="alert">{error}</div>}

      <section className="holiday-calendar-card">
        <div className="holiday-calendar-toolbar">
          <div className="holiday-month-controls">
            <button type="button" className="holiday-icon-button" aria-label="Previous month" onClick={() => changeMonth(-1)}><ChevronLeft size={18} /></button>
            <h3>{monthLabel}</h3>
            <button type="button" className="holiday-icon-button" aria-label="Next month" onClick={() => changeMonth(1)}><ChevronRight size={18} /></button>
          </div>
          <div className="holiday-filters">
            <label className="holiday-search">
              <Search size={16} />
              <input value={search} onChange={event => { setLoading(true); setSearch(event.target.value); }} placeholder="Search holidays" aria-label="Search holidays" />
            </label>
            <select value={typeFilter} onChange={event => { setLoading(true); setTypeFilter(event.target.value); }} aria-label="Filter by holiday type">
              <option value="">All types</option>
              {TYPES.map(type => <option key={type} value={type}>{type}</option>)}
            </select>
          </div>
        </div>

        <div className="holiday-calendar-legend">
          <span><i className="legend-working" /> Working day</span>
          <span><i className="legend-weekly-off" /> Weekly off</span>
          <span><i className="legend-holiday" /> Holiday</span>
        </div>

        {loading ? (
          <div className="calendar-settings-loading">Loading calendar...</div>
        ) : (
          <div className="holiday-month-grid">
            {DAY_HEADERS.map(day => <div key={day} className="holiday-day-header">{day}</div>)}
            {monthGrid.map(({ date, inMonth }) => {
              const key = dateKey(date);
              const info = calendarLookup[key];
              const dayHolidays = info?.holidays || [];
              return (
                <button
                  type="button"
                  key={key}
                  className={`holiday-day-cell ${!inMonth ? "outside-month" : ""} ${info?.isWeeklyOff ? "weekly-off" : "working-day"} ${dayHolidays.length ? "has-holiday" : ""} ${selectedDate === key ? "selected" : ""}`}
                  onClick={() => setSelectedDate(key)}
                >
                  <span className="holiday-day-number">{date.getDate()}</span>
                  {info?.isWeeklyOff && <small className="weekly-off-label">Weekly off</small>}
                  {dayHolidays.slice(0, 2).map(holiday => (
                    <span className="holiday-calendar-pill" key={holiday.id}>
                      {holiday.name}{holiday.isHalfDay ? " · Half day" : ""}
                    </span>
                  ))}
                  {dayHolidays.length > 2 && <small>+{dayHolidays.length - 2} more</small>}
                </button>
              );
            })}
          </div>
        )}
      </section>

      <div className="holiday-calendar-details">
        <section className="holiday-calendar-card holiday-details-card">
          <h3>{new Date(`${selectedDate}T00:00:00`).toLocaleDateString("en-US", { weekday: "long", month: "long", day: "numeric", year: "numeric" })}</h3>
          {selectedCalendarDay?.holidays?.length ? (
            <div className="holiday-detail-list">
              {selectedCalendarDay.holidays.map(holiday => (
                <article className="holiday-detail-item" key={holiday.id}>
                  <div>
                    <strong>{holiday.name}</strong>
                    <span>{holiday.holidayType}{holiday.isHalfDay ? " · Half day" : " · Full day"}{holiday.isRecurring ? " · Recurring annually" : ""}</span>
                    {holiday.departmentName && <span>Department: {holiday.departmentName}</span>}
                    {holiday.description && <p>{holiday.description}</p>}
                  </div>
                  {canEdit && (
                    <div className="holiday-detail-actions">
                      <button type="button" aria-label={`Edit ${holiday.name}`} onClick={() => openEdit(holiday)}><Pencil size={15} /></button>
                      <button type="button" aria-label={`Delete ${holiday.name}`} onClick={() => deleteHoliday(holiday)}><Trash2 size={15} /></button>
                    </div>
                  )}
                </article>
              ))}
            </div>
          ) : (
            <p className="holiday-empty-day">
              {selectedCalendarDay?.isWeeklyOff ? "Weekly non-working day." : "No holiday. Regular working day."}
            </p>
          )}
          {canEdit && !selectedCalendarDay?.holidays?.length && (
            <button type="button" className="calendar-settings-button secondary" onClick={() => openNew(selectedDate)}>
              <Plus size={15} /> Add holiday on this date
            </button>
          )}
        </section>

        <section className="holiday-calendar-card holiday-list-card">
          <h3>Holidays this month <span>{holidays.length}</span></h3>
          {holidays.length === 0 ? (
            <p className="holiday-empty-day">No holidays match the selected filters.</p>
          ) : (
            <ul>
              {holidays.map(holiday => (
                <li key={holiday.id}>
                  <button type="button" onClick={() => setSelectedDate(holiday.date)}>
                    <time>{new Date(`${holiday.date}T00:00:00`).toLocaleDateString("en-US", { month: "short", day: "numeric" })}</time>
                    <span><strong>{holiday.name}</strong><small>{holiday.holidayType}{holiday.isHalfDay ? " · Half day" : ""}</small></span>
                  </button>
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>

      {canEdit && form.date && (
        <div className="holiday-modal-backdrop" role="presentation" onClick={event => { if (event.target === event.currentTarget) setForm(blankHoliday); }}>
          <form className="holiday-modal" onSubmit={submitHoliday} aria-labelledby="holiday-form-title">
            <div className="holiday-modal-heading">
              <div>
                <h3 id="holiday-form-title">{form.id ? "Edit holiday" : "Add holiday"}</h3>
                <p>Holiday dates are recorded as local calendar dates.</p>
              </div>
              <button type="button" aria-label="Close form" onClick={() => setForm(blankHoliday)}><X size={18} /></button>
            </div>
            <label className="holiday-form-field"><span>Name *</span><input value={form.name} onChange={event => setForm(current => ({ ...current, name: event.target.value }))} maxLength={150} required /></label>
            <label className="holiday-form-field"><span>Description</span><textarea value={form.description} onChange={event => setForm(current => ({ ...current, description: event.target.value }))} maxLength={1000} rows={3} /></label>
            <div className="holiday-form-grid">
              <label className="holiday-form-field"><span>Date *</span><input type="date" value={form.date} onChange={event => setForm(current => ({ ...current, date: event.target.value }))} required /></label>
              <label className="holiday-form-field"><span>Holiday type *</span><select value={form.holidayType} onChange={event => setForm(current => ({ ...current, holidayType: event.target.value, departmentId: event.target.value === "Department Holiday" ? current.departmentId : "" }))}>{TYPES.map(type => <option key={type}>{type}</option>)}</select></label>
            </div>
            {form.holidayType === "Department Holiday" && (
              <label className="holiday-form-field"><span>Department *</span><select value={form.departmentId} onChange={event => setForm(current => ({ ...current, departmentId: event.target.value }))} required><option value="">Select department</option>{departments.map(department => <option key={department.id} value={department.id}>{department.name}</option>)}</select></label>
            )}
            <div className="holiday-checkboxes">
              <label><input type="checkbox" checked={form.isHalfDay} onChange={event => setForm(current => ({ ...current, isHalfDay: event.target.checked }))} /> Half-day holiday</label>
              <label><input type="checkbox" checked={form.isRecurring} onChange={event => setForm(current => ({ ...current, isRecurring: event.target.checked }))} /> Repeat annually</label>
            </div>
            {form.isRecurring && <p className="holiday-form-note">February 29 holidays recur only in leap years.</p>}
            <div className="holiday-modal-actions">
              <button type="button" className="calendar-settings-button secondary" onClick={() => setForm(blankHoliday)} disabled={saving}>Cancel</button>
              <button type="submit" className="calendar-settings-button primary" disabled={saving}>{saving ? "Saving..." : form.id ? "Save changes" : "Create holiday"}</button>
            </div>
          </form>
        </div>
      )}
    </div>
  );
}

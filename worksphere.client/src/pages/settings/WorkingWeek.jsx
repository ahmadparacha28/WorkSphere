import { useEffect, useState } from "react";
import { RotateCcw, Save } from "lucide-react";
import { useAuth } from "../../context/AuthContext";
import { workCalendarService } from "../../services/workCalendarService";
import "./WorkCalendarSettings.css";

const DAYS = [
  { key: "Monday", short: "Mon" },
  { key: "Tuesday", short: "Tue" },
  { key: "Wednesday", short: "Wed" },
  { key: "Thursday", short: "Thu" },
  { key: "Friday", short: "Fri" },
  { key: "Saturday", short: "Sat" },
  { key: "Sunday", short: "Sun" }
];

export default function WorkingWeek() {
  const { user } = useAuth();
  const [days, setDays] = useState([]);
  const [savedDays, setSavedDays] = useState([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const canEdit = (user?.roles || []).some(role =>
    ["admin", "hr"].includes(role.toLowerCase())
  );
  const dirty = JSON.stringify(days) !== JSON.stringify(savedDays);

  useEffect(() => {
    let active = true;
    workCalendarService.getWorkWeek()
      .then(response => {
        if (!active) return;
        const workingDays = response.data.workingDays || [];
        setDays(workingDays);
        setSavedDays(workingDays);
      })
      .catch(requestError => {
        if (active) setError(requestError.response?.data?.message || "Could not load working days.");
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => { active = false; };
  }, []);

  const toggleDay = day => {
    setDays(current => current.includes(day)
      ? current.filter(item => item !== day)
      : DAYS.filter(item => current.includes(item.key) || item.key === day).map(item => item.key));
    setNotice("");
    setError("");
  };

  const save = async () => {
    if (days.length === 0) {
      setError("Select at least one working day.");
      return;
    }
    setSaving(true);
    setError("");
    setNotice("");
    try {
      const response = await workCalendarService.updateWorkWeek({ workingDays: days });
      setDays(response.data.workingDays);
      setSavedDays(response.data.workingDays);
      setNotice("Working week saved.");
    } catch (requestError) {
      setError(requestError.response?.data?.message || "Could not save working days.");
    } finally {
      setSaving(false);
    }
  };

  if (loading) return <div className="calendar-settings-loading">Loading working week...</div>;

  return (
    <div className="calendar-settings-page">
      <header className="calendar-settings-heading">
        <div>
          <h2>Working Days</h2>
          <p>Choose the organization&apos;s regular working days. Holidays can override individual dates.</p>
        </div>
        <span className="calendar-days-count">{days.length} of 7 days enabled</span>
      </header>

      {notice && <div className="calendar-settings-alert success" role="status">{notice}</div>}
      {error && <div className="calendar-settings-alert error" role="alert">{error}</div>}

      <section className="calendar-settings-card">
        <h3>Workweek</h3>
        <p className="calendar-settings-help">At least one day must remain enabled. Employees with an assigned shift may still be scheduled on an off day.</p>
        <div className="working-week-options">
          {DAYS.map(day => {
            const enabled = days.includes(day.key);
            return (
              <button
                type="button"
                key={day.key}
                className={`working-week-day ${enabled ? "enabled" : "disabled"}`}
                onClick={() => toggleDay(day.key)}
                disabled={!canEdit}
                aria-pressed={enabled}
              >
                <span>{day.short}</span>
                <strong>{day.key}</strong>
                <small>{enabled ? "Working day" : "Weekly off"}</small>
              </button>
            );
          })}
        </div>
        {canEdit && (
          <div className="calendar-settings-actions">
            <button type="button" className="calendar-settings-button secondary" onClick={() => { setDays(savedDays); setError(""); setNotice(""); }} disabled={!dirty || saving}>
              <RotateCcw size={16} /> Reset
            </button>
            <button type="button" className="calendar-settings-button primary" onClick={save} disabled={!dirty || saving}>
              <Save size={16} /> {saving ? "Saving..." : "Save working days"}
            </button>
          </div>
        )}
      </section>
    </div>
  );
}

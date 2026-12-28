export const WEEKDAYS = [
  { value: 1, label: "Mon" },
  { value: 2, label: "Tue" },
  { value: 3, label: "Wed" },
  { value: 4, label: "Thu" },
  { value: 5, label: "Fri" },
  { value: 6, label: "Sat" },
  { value: 0, label: "Sun" }
];

export const WEEKDAY_NAMES = [
  "Sunday",
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
  "Saturday"
];

export function getErrorMessage(err, fallback = "Something went wrong.") {
  const data = err?.response?.data;
  if (typeof data === "string") return data;
  if (data?.message) return data.message;
  if (data?.title) return data.title;
  if (data?.errors) return Object.values(data.errors).flat().join(" ");
  return err?.message || fallback;
}

export function toDateInput(date = new Date()) {
  const d = date instanceof Date ? date : new Date(date);
  return [
    d.getFullYear(),
    String(d.getMonth() + 1).padStart(2, "0"),
    String(d.getDate()).padStart(2, "0")
  ].join("-");
}

export function dateKey(value) {
  if (!value) return "";
  return String(value).slice(0, 10);
}

export function formatDate(value) {
  if (!value) return "—";
  const key = dateKey(value);
  return new Date(`${key}T00:00:00`).toLocaleDateString("en-GB", {
    day: "2-digit",
    month: "short",
    year: "numeric"
  });
}

export function formatTime(value) {
  if (!value) return "—";
  const str = String(value);
  // TimeSpan like "08:00:00"
  if (/^\d{2}:\d{2}(:\d{2})?$/.test(str)) {
    return str.slice(0, 5);
  }
  // ISO datetime like "2026-12-22T08:00:00"
  const idx = str.indexOf("T");
  if (idx >= 0) {
    return str.slice(idx + 1, idx + 6);
  }
  return str;
}

export function toTimeInput(value, fallback = "09:00") {
  if (!value) return fallback;
  return String(value).slice(0, 5);
}

export function toTimeSpan(timeInput) {
  if (!timeInput) return "00:00:00";
  return timeInput.length === 5 ? `${timeInput}:00` : timeInput;
}

export function getList(data) {
  if (Array.isArray(data)) return data;
  return data?.data || data?.items || [];
}

export function parseConflicts(conflictDetails) {
  if (!conflictDetails) return [];
  if (Array.isArray(conflictDetails)) return conflictDetails;
  try {
    const parsed = JSON.parse(conflictDetails);
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return [];
  }
}

export function getWeekStartMonday(date) {
  const d = new Date(date.getFullYear(), date.getMonth(), date.getDate());
  const day = d.getDay();
  const diff = (day === 0 ? -6 : 1) - day;
  d.setDate(d.getDate() + diff);
  return d;
}

export function addDays(date, days) {
  const d = new Date(date.getFullYear(), date.getMonth(), date.getDate());
  d.setDate(d.getDate() + days);
  return d;
}

export function toDateTimeLocal(value) {
  if (!value) return "";
  return String(value).slice(0, 16);
}

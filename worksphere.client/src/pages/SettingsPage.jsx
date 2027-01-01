import { useState } from "react";
import CompanyProfile from "./CompanyProfile";
import WorkingWeek from "./settings/WorkingWeek";
import HolidayCalendar from "./settings/HolidayCalendar";
import "./SettingsPage.css";

const sections = [
  { id: "company", label: "Company Profile" },
  { id: "workweek", label: "Working Days" },
  { id: "holidays", label: "Holidays" }
];

export default function SettingsPage() {
  const [section, setSection] = useState("company");

  return (
    <div className="settings-page">
      <nav className="settings-section-nav" aria-label="Settings sections">
        {sections.map(item => (
          <button
            type="button"
            key={item.id}
            className={section === item.id ? "active" : ""}
            onClick={() => setSection(item.id)}
          >
            {item.label}
          </button>
        ))}
      </nav>
      {section === "company" && <CompanyProfile />}
      {section === "workweek" && <WorkingWeek />}
      {section === "holidays" && <HolidayCalendar />}
    </div>
  );
}

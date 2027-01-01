import { useEffect, useRef, useState } from "react";
import { Building2, ImagePlus, Save, Trash2, RotateCcw } from "lucide-react";
import api from "../services/api";
import { useAuth } from "../context/AuthContext";
import { useCompany } from "../context/CompanyContext";
import "./CompanyProfile.css";

const emptyProfile = {
  companyName: "WorkSphere",
  description: "",
  officialEmail: "",
  phoneNumber: "",
  website: "",
  address: "",
  city: "",
  stateOrProvince: "",
  postalCode: "",
  country: "",
  timeZone: "UTC",
  defaultCurrency: "USD",
  dateFormat: "yyyy-MM-dd",
  timeFormat: "HH:mm"
};

const getSupportedValues = key => {
  try {
    return typeof Intl.supportedValuesOf === "function"
      ? Intl.supportedValuesOf(key)
      : [];
  } catch {
    return [];
  }
};

const timezoneOptions = [
  "UTC",
  ...getSupportedValues("timeZone").filter(timeZone => timeZone !== "UTC")
].map(timeZone => {
  let label = timeZone;
  try {
    const zoneName = new Intl.DateTimeFormat("en", {
      timeZone,
      timeZoneName: "long"
    }).formatToParts(new Date()).find(part => part.type === "timeZoneName")?.value;
    if (zoneName) label = `${zoneName} (${timeZone})`;
  } catch {
    label = timeZone;
  }
  return { value: timeZone, label };
});

const fallbackCurrencies = [
  "AUD", "CAD", "CHF", "CNY", "EUR", "GBP", "INR", "JPY",
  "PKR", "SAR", "USD", "ZAR"
];
const currencyDisplayNames = new Intl.DisplayNames(["en"], { type: "currency" });
const currencyOptions = (getSupportedValues("currency").length
  ? getSupportedValues("currency")
  : fallbackCurrencies
).map(currency => {
  let name = currency;
  try {
    name = currencyDisplayNames.of(currency) || currency;
  } catch {
    name = currency;
  }
  return { value: currency, label: `${name} (${currency})` };
});

const dateFormatOptions = [
  { value: "yyyy-MM-dd", label: "2027-01-31 (YYYY-MM-DD)" },
  { value: "MM/dd/yyyy", label: "01/31/2027 (MM/DD/YYYY)" },
  { value: "dd/MM/yyyy", label: "31/01/2027 (DD/MM/YYYY)" },
  { value: "dd.MM.yyyy", label: "31.01.2027 (DD.MM.YYYY)" },
  { value: "MMM d, yyyy", label: "Jan 31, 2027 (Month D, YYYY)" }
];

const timeFormatOptions = [
  { value: "HH:mm", label: "14:30 (24-hour)" },
  { value: "h:mm tt", label: "2:30 PM (12-hour)" }
];

function RegionalSelect({ name, label, value, options, disabled, onChange }) {
  const availableOptions = options.some(option => option.value === value)
    ? options
    : [{ value, label: `${value} (current setting)` }, ...options];

  return (
    <label className="company-field">
      <span>{label}</span>
      <select
        name={name}
        value={value}
        onChange={onChange}
        disabled={disabled}
        required
      >
        <option value="" disabled>Select {label.toLowerCase()}</option>
        {availableOptions.map(option => (
          <option key={option.value} value={option.value}>{option.label}</option>
        ))}
      </select>
    </label>
  );
}

export default function CompanyProfile() {
  const { user } = useAuth();
  const { company, loading, refreshCompany } = useCompany();
  const [form, setForm] = useState(emptyProfile);
  const [initialForm, setInitialForm] = useState(emptyProfile);
  const [saving, setSaving] = useState(false);
  const [uploading, setUploading] = useState(false);
  const [message, setMessage] = useState("");
  const [error, setError] = useState("");
  const [logoVersion, setLogoVersion] = useState(Date.now());
  const fileInputRef = useRef(null);

  const roles = (user?.roles || []).map(role => role.toLowerCase());
  const canEdit = roles.includes("admin");

  useEffect(() => {
    if (!company) return;
    const next = {
      companyName: company.companyName || "",
      description: company.description || "",
      officialEmail: company.officialEmail || "",
      phoneNumber: company.phoneNumber || "",
      website: company.website || "",
      address: company.address || "",
      city: company.city || "",
      stateOrProvince: company.stateOrProvince || "",
      postalCode: company.postalCode || "",
      country: company.country || "",
      timeZone: company.timeZone || "UTC",
      defaultCurrency: company.defaultCurrency || "USD",
      dateFormat: company.dateFormat || "yyyy-MM-dd",
      timeFormat: company.timeFormat || "HH:mm"
    };
    setForm(next);
    setInitialForm(next);
  }, [company]);

  const dirty = JSON.stringify(form) !== JSON.stringify(initialForm);

  const updateField = event => {
    const { name, value } = event.target;
    setForm(current => ({ ...current, [name]: value }));
  };

  const validate = () => {
    if (!form.companyName.trim()) return "Company name is required.";
    if (form.officialEmail && !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.officialEmail))
      return "Enter a valid official email.";
    if (form.website && !/^https?:\/\//i.test(form.website))
      return "Website must start with http:// or https://.";
    if (form.defaultCurrency && !/^[A-Za-z]{3}$/.test(form.defaultCurrency))
      return "Currency must be a three-letter code.";
    if (!form.timeZone || !form.defaultCurrency || !form.dateFormat || !form.timeFormat)
      return "Select a timezone, currency, date format, and time format.";
    return "";
  };

  const save = async event => {
    event.preventDefault();
    const validationError = validate();
    if (validationError) {
      setError(validationError);
      return;
    }

    setSaving(true);
    setMessage("");
    setError("");
    try {
      await api.put("/settings/company", form);
      await refreshCompany();
      setMessage("Company profile saved successfully.");
    } catch (requestError) {
      const data = requestError.response?.data;
      setError(data?.message || data?.title || "Could not save the company profile.");
    } finally {
      setSaving(false);
    }
  };

  const uploadLogo = async event => {
    const file = event.target.files?.[0];
    if (!file) return;
    if (!["image/png", "image/jpeg", "image/webp"].includes(file.type))
      return setError("Only PNG, JPG, JPEG, and WebP files are allowed.");
    if (file.size > 2 * 1024 * 1024)
      return setError("Logo file size cannot exceed 2 MB.");

    setUploading(true);
    setMessage("");
    setError("");
    try {
      const payload = new FormData();
      payload.append("file", file);
      await api.post("/settings/company/logo", payload, {
        headers: { "Content-Type": "multipart/form-data" }
      });
      await refreshCompany();
      setLogoVersion(Date.now());
      setMessage("Company logo updated successfully.");
    } catch (requestError) {
      setError(requestError.response?.data?.message || "Could not upload the logo.");
    } finally {
      setUploading(false);
      event.target.value = "";
    }
  };

  const removeLogo = async () => {
    setUploading(true);
    setMessage("");
    setError("");
    try {
      await api.delete("/settings/company/logo");
      await refreshCompany();
      setLogoVersion(Date.now());
      setMessage("Company logo removed successfully.");
    } catch (requestError) {
      setError(requestError.response?.data?.message || "Could not remove the logo.");
    } finally {
      setUploading(false);
    }
  };

  const reset = () => {
    setForm(initialForm);
    setMessage("");
    setError("");
  };

  if (loading) {
    return (
      <div className="company-profile-loading">
        <div className="company-spinner" />
        <span>Loading company profile...</span>
      </div>
    );
  }

  const logoUrl = company?.logoUrl
    ? `http://localhost:5172${company.logoUrl}?v=${logoVersion}`
    : null;

  return (
    <div className="company-profile-page">
      <div className="company-profile-heading">
        <div>
          <h2>Company Profile</h2>
          <p>Manage your organization&apos;s basic information and branding.</p>
        </div>
        {dirty && <span className="company-dirty">Unsaved changes</span>}
      </div>

      {message && <div className="company-alert success" role="status">{message}</div>}
      {error && <div className="company-alert error" role="alert">{error}</div>}

      <section className="company-card">
        <div className="company-card-title">
          <ImagePlus size={19} />
          <h3>Company branding</h3>
        </div>
        <div className="company-branding">
          <div className="company-logo-preview">
            {logoUrl ? (
              <img src={logoUrl} alt={`${form.companyName} logo`} />
            ) : (
              <span>{(form.companyName || "W").charAt(0).toUpperCase()}</span>
            )}
          </div>
          <div className="company-logo-actions">
            <strong>Organization logo</strong>
            <p>PNG, JPG, JPEG or WebP. Maximum 2 MB.</p>
            {canEdit && (
              <div>
                <input
                  ref={fileInputRef}
                  type="file"
                  accept=".png,.jpg,.jpeg,.webp,image/png,image/jpeg,image/webp"
                  onChange={uploadLogo}
                  hidden
                />
                <button type="button" className="company-button secondary" onClick={() => fileInputRef.current?.click()} disabled={uploading}>
                  <ImagePlus size={16} /> {company?.logoUrl ? "Replace logo" : "Upload logo"}
                </button>
                {company?.logoUrl && (
                  <button type="button" className="company-button danger" onClick={removeLogo} disabled={uploading}>
                    <Trash2 size={16} /> Remove
                  </button>
                )}
              </div>
            )}
          </div>
        </div>
      </section>

      <form onSubmit={save}>
        <section className="company-card">
          <div className="company-card-title">
            <Building2 size={19} />
            <h3>General information</h3>
          </div>
          <div className="company-form-grid">
            <label className="company-field wide">
              <span>Company name *</span>
              <input name="companyName" value={form.companyName} onChange={updateField} disabled={!canEdit} required />
            </label>
            <label className="company-field wide">
              <span>Description</span>
              <textarea name="description" value={form.description} onChange={updateField} disabled={!canEdit} rows={4} />
            </label>
            <label className="company-field">
              <span>Official email</span>
              <input name="officialEmail" type="email" value={form.officialEmail} onChange={updateField} disabled={!canEdit} />
            </label>
            <label className="company-field">
              <span>Phone number</span>
              <input name="phoneNumber" value={form.phoneNumber} onChange={updateField} disabled={!canEdit} />
            </label>
            <label className="company-field wide">
              <span>Website</span>
              <input name="website" type="url" value={form.website} onChange={updateField} disabled={!canEdit} placeholder="https://" />
            </label>
          </div>
        </section>

        <section className="company-card">
          <div className="company-card-title"><h3>Address</h3></div>
          <div className="company-form-grid">
            <label className="company-field wide"><span>Address</span><input name="address" value={form.address} onChange={updateField} disabled={!canEdit} /></label>
            <label className="company-field"><span>City</span><input name="city" value={form.city} onChange={updateField} disabled={!canEdit} /></label>
            <label className="company-field"><span>State or province</span><input name="stateOrProvince" value={form.stateOrProvince} onChange={updateField} disabled={!canEdit} /></label>
            <label className="company-field"><span>Postal code</span><input name="postalCode" value={form.postalCode} onChange={updateField} disabled={!canEdit} /></label>
            <label className="company-field"><span>Country</span><input name="country" value={form.country} onChange={updateField} disabled={!canEdit} /></label>
          </div>
        </section>

        <section className="company-card">
          <div className="company-card-title"><h3>Regional settings</h3></div>
          <div className="company-form-grid">
            <RegionalSelect
              name="timeZone"
              label="Timezone"
              value={form.timeZone}
              options={timezoneOptions}
              disabled={!canEdit}
              onChange={updateField}
            />
            <RegionalSelect
              name="defaultCurrency"
              label="Default currency"
              value={form.defaultCurrency}
              options={currencyOptions}
              disabled={!canEdit}
              onChange={updateField}
            />
            <RegionalSelect
              name="dateFormat"
              label="Date format"
              value={form.dateFormat}
              options={dateFormatOptions}
              disabled={!canEdit}
              onChange={updateField}
            />
            <RegionalSelect
              name="timeFormat"
              label="Time format"
              value={form.timeFormat}
              options={timeFormatOptions}
              disabled={!canEdit}
              onChange={updateField}
            />
          </div>
        </section>

        {canEdit && (
          <div className="company-actions">
            <button type="button" className="company-button secondary" onClick={reset} disabled={!dirty || saving}>
              <RotateCcw size={16} /> Reset
            </button>
            <button type="submit" className="company-button primary" disabled={!dirty || saving}>
              <Save size={16} /> {saving ? "Saving..." : "Save changes"}
            </button>
          </div>
        )}
      </form>
    </div>
  );
}

import { useCallback, useEffect, useState } from "react";
import {
  Bell,
  SlidersHorizontal,
  Activity,
  RefreshCw,
  Check,
  CheckCheck,
  Trash2,
  RotateCcw,
  Lock
} from "lucide-react";
import { useAuth } from "../../context/AuthContext";
import { useNotifications } from "../../context/NotificationContext";
import { maskNotificationMessage, notificationService } from "../../services/notificationService";
import "./NotificationsCenter.css";

const CATEGORIES = [
  "Leave",
  "Attendance",
  "Payroll",
  "Performance",
  "Recruitment",
  "Onboarding",
  "Expenses",
  "Shifts",
  "Security",
  "General"
];

function getError(err, fallback) {
  const data = err?.response?.data;
  if (typeof data === "string") return data;
  return data?.message || data?.title || fallback;
}

function formatDateTime(value) {
  if (!value) return "—";
  return new Date(value).toLocaleString("en-GB", {
    day: "2-digit",
    month: "short",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit"
  });
}

function NotificationsCenter() {
  const { user } = useAuth();
  const roles = (user?.roles || []).map((r) => r.toLowerCase());
  const canViewActivity = roles.some((r) => ["admin", "hr", "finance"].includes(r));

  const {
    connectionState,
    unreadCount,
    setUnreadCount,
    refreshUnreadCount,
    refreshPreferencesCache,
    browserEnabled,
    browserPermission,
    setBrowserNotificationsEnabled,
    subscribeNotifications,
    subscribeActivity
  } = useNotifications();

  const [activeTab, setActiveTab] = useState("Inbox");
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [loading, setLoading] = useState(false);

  // Inbox state
  const [notifications, setNotifications] = useState([]);
  const [selectedIds, setSelectedIds] = useState([]);
  const [readFilter, setReadFilter] = useState("");
  const [categoryFilter, setCategoryFilter] = useState("");
  const [search, setSearch] = useState("");
  const [fromDate, setFromDate] = useState("");
  const [toDate, setToDate] = useState("");
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);

  // Preferences state
  const [preferences, setPreferences] = useState([]);
  const [savingPrefs, setSavingPrefs] = useState(false);

  // Activity feed state
  const [activities, setActivities] = useState([]);
  const [actCategory, setActCategory] = useState("");
  const [actSearch, setActSearch] = useState("");
  const [actPage, setActPage] = useState(1);
  const [actTotalPages, setActTotalPages] = useState(1);

  const loadInbox = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const res = await notificationService.getNotifications({
        isRead: readFilter === "" ? undefined : readFilter === "read",
        category: categoryFilter || undefined,
        search: search || undefined,
        fromDate: fromDate || undefined,
        toDate: toDate || undefined,
        page,
        pageSize: 20
      });
      setNotifications(Array.isArray(res.data?.data) ? res.data.data : []);
      setTotalPages(res.data?.totalPages || 1);
      setSelectedIds([]);
      await refreshUnreadCount();
    } catch (err) {
      setError(getError(err, "Unable to load notifications. If this is a new deployment, apply the AddRealTimeNotifications migration."));
    } finally {
      setLoading(false);
    }
  }, [readFilter, categoryFilter, search, fromDate, toDate, page, refreshUnreadCount]);

  const loadPreferences = useCallback(async () => {
    setLoading(true);
    setError("");
    try {
      const res = await notificationService.getPreferences();
      setPreferences(Array.isArray(res.data) ? res.data : []);
    } catch (err) {
      setError(getError(err, "Unable to load notification preferences."));
    } finally {
      setLoading(false);
    }
  }, []);

  const loadActivityFeed = useCallback(async () => {
    if (!canViewActivity) return;
    setLoading(true);
    setError("");
    try {
      const res = await notificationService.getActivityFeed({
        category: actCategory || undefined,
        search: actSearch || undefined,
        page: actPage,
        pageSize: 20
      });
      setActivities(Array.isArray(res.data?.data) ? res.data.data : []);
      setActTotalPages(res.data?.totalPages || 1);
    } catch (err) {
      setError(getError(err, "Unable to load activity feed."));
    } finally {
      setLoading(false);
    }
  }, [canViewActivity, actCategory, actSearch, actPage]);

  useEffect(() => {
    if (activeTab === "Inbox") loadInbox();
    else if (activeTab === "Preferences") loadPreferences();
    else if (activeTab === "Activity") loadActivityFeed();
  }, [activeTab, loadInbox, loadPreferences, loadActivityFeed]);

  // Live updates via shared SignalR connection
  useEffect(() => {
    const unsubNotif = subscribeNotifications((incoming) => {
      if (activeTab === "Inbox" && page === 1 && readFilter !== "read") {
        setNotifications((prev) =>
          prev.some((n) => n.id === incoming.id) ? prev : [incoming, ...prev].slice(0, 20)
        );
      }
    });
    const unsubAct = subscribeActivity(() => {
      if (activeTab === "Activity" && actPage === 1) {
        loadActivityFeed();
      }
    });
    return () => {
      unsubNotif();
      unsubAct();
    };
  }, [activeTab, page, actPage, readFilter, subscribeNotifications, subscribeActivity, loadActivityFeed]);

  const toggleSelect = (id) => {
    setSelectedIds((prev) =>
      prev.includes(id) ? prev.filter((item) => item !== id) : [...prev, id]
    );
  };

  const markRead = async (id) => {
    try {
      await notificationService.markAsRead(id);
      setNotifications((prev) => prev.map((n) => (n.id === id ? { ...n, isRead: true } : n)));
      setUnreadCount((prev) => Math.max(0, prev - 1));
    } catch (err) {
      setError(getError(err, "Unable to mark notification as read."));
    }
  };

  const markSelectedRead = async () => {
    if (selectedIds.length === 0) return;
    try {
      const res = await notificationService.markSelectedAsRead(selectedIds);
      setNotice(res.data?.message || "Selected notifications marked as read.");
      await loadInbox();
    } catch (err) {
      setError(getError(err, "Unable to update selected notifications."));
    }
  };

  const markAllRead = async () => {
    try {
      await notificationService.markAllAsRead();
      setNotice("All notifications marked as read.");
      await loadInbox();
    } catch (err) {
      setError(getError(err, "Unable to mark all as read."));
    }
  };

  const removeNotification = async (id) => {
    try {
      await notificationService.deleteNotification(id);
      setNotice("Notification deleted.");
      await loadInbox();
    } catch (err) {
      setError(getError(err, "Unable to delete notification."));
    }
  };

  const togglePref = (category, field) => {
    setPreferences((prev) =>
      prev.map((p) => {
        if (p.category !== category) return p;
        if (field === "inAppEnabled" && p.isMandatory) return p;
        return { ...p, [field]: !p[field] };
      })
    );
  };

  const savePreferences = async () => {
    try {
      setSavingPrefs(true);
      setError("");
      const res = await notificationService.updatePreferences(
        preferences.map((p) => ({
          category: p.category,
          inAppEnabled: p.isMandatory ? true : p.inAppEnabled,
          browserEnabled: p.browserEnabled
        }))
      );
      setPreferences(Array.isArray(res.data) ? res.data : []);
      await refreshPreferencesCache();
      setNotice("Notification preferences saved.");
    } catch (err) {
      setError(getError(err, "Unable to save preferences."));
    } finally {
      setSavingPrefs(false);
    }
  };

  const resetPreferences = async () => {
    try {
      setSavingPrefs(true);
      setError("");
      const res = await notificationService.resetPreferences();
      setPreferences(Array.isArray(res.data) ? res.data : []);
      await refreshPreferencesCache();
      setNotice("Notification preferences restored to defaults.");
    } catch (err) {
      setError(getError(err, "Unable to reset preferences."));
    } finally {
      setSavingPrefs(false);
    }
  };

  const handleBrowserToggle = async () => {
    const result = await setBrowserNotificationsEnabled(!browserEnabled);
    if (result.permission === "denied") {
      setError("Browser notifications are blocked in your browser settings.");
    } else if (result.permission === "unsupported") {
      setError("This browser does not support desktop notifications.");
    } else if (result.enabled) {
      setNotice("Browser notifications enabled for active sessions.");
    }
  };

  return (
    <div className="notif-center">
      <div className="notif-heading">
        <div>
          <span className="notif-eyebrow">REAL-TIME COMMUNICATION</span>
          <h2>Notification Center</h2>
          <p>Live SignalR notifications, preferences, and workforce activity.</p>
        </div>

        <span className={`notif-conn-pill ${connectionState}`}>
          <span className="notif-conn-dot" />
          Live: {connectionState}
        </span>
      </div>

      <div className="notif-tabs">
        <button type="button" className={activeTab === "Inbox" ? "active" : ""} onClick={() => setActiveTab("Inbox")}>
          <Bell size={15} /> Inbox ({unreadCount} unread)
        </button>
        <button type="button" className={activeTab === "Preferences" ? "active" : ""} onClick={() => setActiveTab("Preferences")}>
          <SlidersHorizontal size={15} /> Preferences
        </button>
        {canViewActivity && (
          <button type="button" className={activeTab === "Activity" ? "active" : ""} onClick={() => setActiveTab("Activity")}>
            <Activity size={15} /> Activity Feed
          </button>
        )}
      </div>

      {error && (
        <div className="notif-alert error">
          <span>{error}</span>
          <button type="button" onClick={() => setError("")}>×</button>
        </div>
      )}
      {notice && (
        <div className="notif-alert success">
          <span>{notice}</span>
          <button type="button" onClick={() => setNotice("")}>×</button>
        </div>
      )}

      {/* INBOX */}
      {activeTab === "Inbox" && (
        <div className="notif-panel">
          <div className="notif-panel-heading">
            <div>
              <h3>Notifications</h3>
              <p>Persisted alerts recover automatically after reconnection.</p>
            </div>
            <div style={{ display: "flex", gap: 8, flexWrap: "wrap" }}>
              {selectedIds.length > 0 && (
                <button type="button" className="notif-btn sm secondary" onClick={markSelectedRead}>
                  <Check size={14} /> Mark Selected ({selectedIds.length})
                </button>
              )}
              <button type="button" className="notif-btn sm secondary" onClick={markAllRead} disabled={unreadCount === 0}>
                <CheckCheck size={14} /> Mark All Read
              </button>
              <button type="button" className="notif-btn sm" onClick={loadInbox} disabled={loading}>
                <RefreshCw size={14} /> Refresh
              </button>
            </div>
          </div>

          <div className="notif-filters">
            <input
              placeholder="Search title or message..."
              value={search}
              onChange={(e) => { setSearch(e.target.value); setPage(1); }}
            />
            <select value={readFilter} onChange={(e) => { setReadFilter(e.target.value); setPage(1); }}>
              <option value="">All</option>
              <option value="unread">Unread</option>
              <option value="read">Read</option>
            </select>
            <select value={categoryFilter} onChange={(e) => { setCategoryFilter(e.target.value); setPage(1); }}>
              <option value="">All Categories</option>
              {CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
            </select>
            <input type="date" value={fromDate} onChange={(e) => { setFromDate(e.target.value); setPage(1); }} />
            <input type="date" value={toDate} onChange={(e) => { setToDate(e.target.value); setPage(1); }} />
          </div>

          {loading ? (
            <div className="notif-empty">Loading notifications...</div>
          ) : notifications.length === 0 ? (
            <div className="notif-empty">No notifications match your filters.</div>
          ) : (
            notifications.map((n) => (
              <div key={n.id} className={`notif-row ${n.isRead ? "read" : "unread"}`}>
                <input
                  type="checkbox"
                  checked={selectedIds.includes(n.id)}
                  onChange={() => toggleSelect(n.id)}
                  aria-label={`Select notification ${n.id}`}
                />
                <div className="notif-row-content">
                  <div className="notif-row-meta">
                    <strong>{n.title}</strong>
                    <span className="notif-cat-badge">{n.category}</span>
                    <span className={`notif-pri-badge ${String(n.priority || "normal").toLowerCase()}`}>
                      {n.priority}
                    </span>
                  </div>
                  <p>{maskNotificationMessage(n)}</p>
                  <small>{formatDateTime(n.createdAt)}{n.isRead && n.readAt ? ` · Read ${formatDateTime(n.readAt)}` : ""}</small>
                </div>
                <div className="notif-row-actions">
                  {!n.isRead && (
                    <button type="button" className="notif-btn sm" title="Mark read" onClick={() => markRead(n.id)}>
                      <Check size={14} />
                    </button>
                  )}
                  <button type="button" className="notif-btn sm danger" title="Delete" onClick={() => removeNotification(n.id)}>
                    <Trash2 size={14} />
                  </button>
                </div>
              </div>
            ))
          )}

          <div className="notif-pagination">
            <span>Page {page} of {totalPages}</span>
            <div style={{ display: "flex", gap: 6 }}>
              <button type="button" className="notif-btn sm" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>Prev</button>
              <button type="button" className="notif-btn sm" disabled={page >= totalPages} onClick={() => setPage((p) => p + 1)}>Next</button>
            </div>
          </div>
        </div>
      )}

      {/* PREFERENCES */}
      {activeTab === "Preferences" && (
        <>
          <div className="notif-alert info">
            <span>
              Real-time alerts use SignalR while WorkSphere is open. Closed-browser Web Push is not configured in this deployment; all missed alerts remain stored in your Inbox.
            </span>
          </div>

          <div className="notif-panel">
            <div className="notif-browser-box">
              <div>
                <strong>Desktop Browser Notifications</strong>
                <p style={{ margin: "3px 0 0", fontSize: 12, color: "#64748b" }}>
                  Permission status: <strong>{browserPermission}</strong>. Sensitive payroll details are masked.
                </p>
              </div>
              <button
                type="button"
                className={`notif-btn ${browserEnabled ? "danger" : "primary"}`}
                onClick={handleBrowserToggle}
                disabled={browserPermission === "unsupported"}
              >
                {browserEnabled ? "Disable Browser Alerts" : "Enable Browser Alerts"}
              </button>
            </div>
          </div>

          <div className="notif-panel">
            <div className="notif-panel-heading">
              <div>
                <h3>Category Preferences</h3>
                <p>Security-critical notifications remain enabled automatically.</p>
              </div>
              <div style={{ display: "flex", gap: 8 }}>
                <button type="button" className="notif-btn sm" onClick={resetPreferences} disabled={savingPrefs}>
                  <RotateCcw size={14} /> Reset Defaults
                </button>
                <button type="button" className="notif-btn sm primary" onClick={savePreferences} disabled={savingPrefs}>
                  {savingPrefs ? "Saving..." : "Save Preferences"}
                </button>
              </div>
            </div>

            <div style={{ overflowX: "auto" }}>
              <table className="notif-pref-table">
                <thead>
                  <tr>
                    <th>Category</th>
                    <th>In-App</th>
                    <th>Browser Popup</th>
                    <th>Policy</th>
                  </tr>
                </thead>
                <tbody>
                  {preferences.map((pref) => (
                    <tr key={pref.category}>
                      <td><strong>{pref.category}</strong></td>
                      <td>
                        <input
                          type="checkbox"
                          checked={pref.isMandatory ? true : pref.inAppEnabled}
                          disabled={pref.isMandatory}
                          onChange={() => togglePref(pref.category, "inAppEnabled")}
                        />
                      </td>
                      <td>
                        <input
                          type="checkbox"
                          checked={pref.browserEnabled}
                          onChange={() => togglePref(pref.category, "browserEnabled")}
                        />
                      </td>
                      <td>
                        {pref.isMandatory ? (
                          <span style={{ display: "inline-flex", alignItems: "center", gap: 4, fontSize: 12, color: "#64748b" }}>
                            <Lock size={12} /> Mandatory
                          </span>
                        ) : (
                          <span style={{ fontSize: 12, color: "#64748b" }}>Optional</span>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      )}

      {/* ACTIVITY FEED */}
      {activeTab === "Activity" && canViewActivity && (
        <div className="notif-panel">
          <div className="notif-panel-heading">
            <div>
              <h3>Workforce Activity Feed</h3>
              <p>Live chronological events sourced from WorkSphere audit logs.</p>
            </div>
            <button type="button" className="notif-btn sm" onClick={loadActivityFeed} disabled={loading}>
              <RefreshCw size={14} /> Refresh
            </button>
          </div>
          <div className="notif-filters">
            <input
              placeholder="Search activity..."
              value={actSearch}
              onChange={(e) => { setActSearch(e.target.value); setActPage(1); }}
            />
            <select value={actCategory} onChange={(e) => { setActCategory(e.target.value); setActPage(1); }}>
              <option value="">All Categories</option>
              {CATEGORIES.filter((c) => c !== "Security").map((c) => <option key={c} value={c}>{c}</option>)}
            </select>
          </div>

          {loading ? (
            <div className="notif-empty">Loading activity feed...</div>
          ) : activities.length === 0 ? (
            <div className="notif-empty">No activity entries found.</div>
          ) : (
            activities.map((item) => (
              <div key={item.id} className="notif-row">
                <div className="notif-row-content">
                  <div className="notif-row-meta">
                    <strong>{item.description}</strong>
                    <span className="notif-cat-badge">{item.category}</span>
                  </div>
                  <small>
                    {item.actorName || "System"}{item.actorRole ? ` (${item.actorRole})` : ""} · {item.action} · {formatDateTime(item.createdAt)}
                  </small>
                </div>
              </div>
            ))
          )}

          <div className="notif-pagination">
            <span>Page {actPage} of {actTotalPages}</span>
            <div style={{ display: "flex", gap: 6 }}>
              <button type="button" className="notif-btn sm" disabled={actPage <= 1} onClick={() => setActPage((p) => p - 1)}>Prev</button>
              <button type="button" className="notif-btn sm" disabled={actPage >= actTotalPages} onClick={() => setActPage((p) => p + 1)}>Next</button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}

export default NotificationsCenter;

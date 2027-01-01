import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useRef,
  useState
} from "react";
import * as signalR from "@microsoft/signalr";
import { useAuth } from "./AuthContext";
import { maskNotificationMessage, notificationService } from "../services/notificationService";

const NotificationContext = createContext(null);

const HUB_URL = "http://localhost:5172/hubs/notifications";
const BROWSER_PREF_KEY = "worksphere_browser_notifications_enabled";

export function NotificationProvider({ children }) {
  const { user } = useAuth();
  const [connectionState, setConnectionState] = useState("disconnected");
  const [unreadCount, setUnreadCount] = useState(0);
  const [latestNotification, setLatestNotification] = useState(null);
  const [toasts, setToasts] = useState([]);
  const [browserEnabled, setBrowserEnabledState] = useState(() => {
    try {
      return localStorage.getItem(BROWSER_PREF_KEY) === "true";
    } catch {
      return false;
    }
  });
  const [browserPermission, setBrowserPermission] = useState(() => {
    if (typeof window !== "undefined" && "Notification" in window) {
      return window.Notification.permission;
    }
    return "unsupported";
  });

  const connectionRef = useRef(null);
  const dashboardListenersRef = useRef(new Set());
  const activityListenersRef = useRef(new Set());
  const notificationListenersRef = useRef(new Set());
  const prefMapRef = useRef({});
  const browserEnabledRef = useRef(browserEnabled);

  useEffect(() => {
    browserEnabledRef.current = browserEnabled;
  }, [browserEnabled]);

  const dismissToast = useCallback((toastId) => {
    setToasts((prev) => prev.filter((t) => t.id !== toastId));
  }, []);

  const pushToast = useCallback((item) => {
    const id = `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
    const toast = { id, ...item };
    setToasts((prev) => [toast, ...prev].slice(0, 4));
    setTimeout(() => {
      setToasts((prev) => prev.filter((t) => t.id !== id));
    }, 5000);
  }, []);

  const refreshUnreadCount = useCallback(async () => {
    if (!localStorage.getItem("worksphere_token")) return;
    try {
      const res = await notificationService.getUnreadCount();
      setUnreadCount(Number(res.data?.unreadCount ?? 0));
    } catch {
      // Keep previous count if request fails transiently
    }
  }, []);

  const refreshPreferencesCache = useCallback(async () => {
    if (!localStorage.getItem("worksphere_token")) return;
    try {
      const res = await notificationService.getPreferences();
      const map = {};
      if (Array.isArray(res.data)) {
        res.data.forEach((p) => {
          map[p.category?.toLowerCase()] = p;
        });
      }
      prefMapRef.current = map;
    } catch {
      // Fallback defaults allow notifications
    }
  }, []);

  const setBrowserNotificationsEnabled = useCallback(async (enabled) => {
    if (typeof window === "undefined" || !("Notification" in window)) {
      setBrowserPermission("unsupported");
      setBrowserEnabledState(false);
      return { enabled: false, permission: "unsupported" };
    }

    if (!enabled) {
      setBrowserEnabledState(false);
      try {
        localStorage.setItem(BROWSER_PREF_KEY, "false");
      } catch { /* ignore */ }
      return { enabled: false, permission: window.Notification.permission };
    }

    // Request permission ONLY on explicit user toggle action
    let permission = window.Notification.permission;
    if (permission === "default") {
      permission = await window.Notification.requestPermission();
    }
    setBrowserPermission(permission);

    const granted = permission === "granted";
    setBrowserEnabledState(granted);
    try {
      localStorage.setItem(BROWSER_PREF_KEY, granted ? "true" : "false");
    } catch { /* ignore */ }

    return { enabled: granted, permission };
  }, []);

  const showBrowserNotification = useCallback((notification) => {
    if (
      !browserEnabledRef.current ||
      typeof window === "undefined" ||
      !("Notification" in window) ||
      window.Notification.permission !== "granted"
    ) {
      return;
    }

    const catKey = notification.category?.toLowerCase();
    const pref = prefMapRef.current[catKey];
    if (pref && pref.browserEnabled === false) {
      return;
    }

    try {
      new window.Notification(notification.title || "WorkSphere", {
        body: maskNotificationMessage(notification, { maskSecurity: true }),
        tag: `ws-notif-${notification.id}`
      });
    } catch {
      // Ignore environments restricting Notification constructor
    }
  }, []);

  const subscribeDashboard = useCallback((listener) => {
    dashboardListenersRef.current.add(listener);
    return () => dashboardListenersRef.current.delete(listener);
  }, []);

  const subscribeActivity = useCallback((listener) => {
    activityListenersRef.current.add(listener);
    return () => activityListenersRef.current.delete(listener);
  }, []);

  const subscribeNotifications = useCallback((listener) => {
    notificationListenersRef.current.add(listener);
    return () => notificationListenersRef.current.delete(listener);
  }, []);

  useEffect(() => {
    const token = localStorage.getItem("worksphere_token");
    if (!user || !token) {
      setConnectionState("disconnected");
      setUnreadCount(0);
      setLatestNotification(null);
      if (connectionRef.current) {
        const existing = connectionRef.current;
        connectionRef.current = null;
        existing.stop().catch(() => {});
      }
      return undefined;
    }

    let cancelled = false;
    refreshUnreadCount();
    refreshPreferencesCache();

    const connection = new signalR.HubConnectionBuilder()
      .withUrl(HUB_URL, {
        accessTokenFactory: () => localStorage.getItem("worksphere_token") || ""
      })
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    connection.on("ReceiveNotification", (notification) => {
      if (cancelled) return;
      setLatestNotification(notification);
      pushToast({
        title: notification.title,
        message: maskNotificationMessage(notification),
        category: notification.category || "General",
        priority: notification.priority || "Normal"
      });
      showBrowserNotification(notification);
      notificationListenersRef.current.forEach((fn) => fn(notification));
    });

    connection.on("UnreadCountUpdated", (payload) => {
      if (cancelled) return;
      if (typeof payload?.unreadCount === "number") {
        setUnreadCount(payload.unreadCount);
      } else {
        refreshUnreadCount();
      }
    });

    connection.on("DashboardUpdated", (payload) => {
      if (cancelled) return;
      dashboardListenersRef.current.forEach((fn) => fn(payload));
    });

    connection.on("ActivityUpdated", (payload) => {
      if (cancelled) return;
      activityListenersRef.current.forEach((fn) => fn(payload));
    });

    connection.onreconnecting(() => {
      if (!cancelled) setConnectionState("reconnecting");
    });

    connection.onreconnected(() => {
      if (!cancelled) {
        setConnectionState("connected");
        // Recover any notifications missed during disconnect
        refreshUnreadCount();
      }
    });

    connection.onclose(() => {
      if (!cancelled) setConnectionState("disconnected");
    });

    connectionRef.current = connection;
    setConnectionState("connecting");

    connection
      .start()
      .then(() => {
        if (!cancelled) setConnectionState("connected");
      })
      .catch(() => {
        if (!cancelled) setConnectionState("disconnected");
      });

    return () => {
      cancelled = true;
      connection.off("ReceiveNotification");
      connection.off("UnreadCountUpdated");
      connection.off("DashboardUpdated");
      connection.off("ActivityUpdated");
      if (connectionRef.current === connection) {
        connectionRef.current = null;
      }
      connection.stop().catch(() => {});
    };
  }, [
    user,
    pushToast,
    refreshUnreadCount,
    refreshPreferencesCache,
    showBrowserNotification
  ]);

  return (
    <NotificationContext.Provider
      value={{
        connectionState,
        unreadCount,
        setUnreadCount,
        latestNotification,
        refreshUnreadCount,
        refreshPreferencesCache,
        browserEnabled,
        browserPermission,
        setBrowserNotificationsEnabled,
        subscribeDashboard,
        subscribeActivity,
        subscribeNotifications,
        toasts,
        dismissToast
      }}
    >
      {children}
      {toasts.length > 0 && (
        <div className="ws-toast-stack" role="status" aria-live="polite">
          {toasts.map((toast) => (
            <div
              key={toast.id}
              className={`ws-toast ${String(toast.priority || "normal").toLowerCase()}`}
            >
              <div className="ws-toast-body">
                <strong>{toast.title}</strong>
                <span>{toast.message}</span>
              </div>
              <button
                type="button"
                aria-label="Dismiss notification"
                onClick={() => dismissToast(toast.id)}
              >
                ×
              </button>
            </div>
          ))}
        </div>
      )}
    </NotificationContext.Provider>
  );
}

export function useNotifications() {
  return useContext(NotificationContext);
}

import { useCallback, useEffect, useState } from "react";
import {
  Bell,
  Check,
  CheckCheck,
  Trash2,
  X,
  RefreshCw,
  ArrowRight
} from "lucide-react";

import { maskNotificationMessage, notificationService } from "../services/notificationService";
import { useNotifications } from "../context/NotificationContext";
import "./NotificationBell.css";

function formatRelativeTime(value) {
  if (!value) return "";
  const diffSeconds = Math.floor((Date.now() - new Date(value).getTime()) / 1000);
  if (diffSeconds < 60) return "Just now";
  const mins = Math.floor(diffSeconds / 60);
  if (mins < 60) return `${mins}m ago`;
  const hours = Math.floor(mins / 60);
  if (hours < 24) return `${hours}h ago`;
  const days = Math.floor(hours / 24);
  if (days < 7) return `${days}d ago`;
  return new Date(value).toLocaleDateString("en-GB", {
    day: "2-digit",
    month: "short"
  });
}

function NotificationBell({ onViewAll }) {
  const {
    connectionState,
    unreadCount,
    setUnreadCount,
    refreshUnreadCount,
    subscribeNotifications
  } = useNotifications();

  const [open, setOpen] = useState(false);
  const [notifications, setNotifications] = useState([]);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  const loadNotifications = useCallback(async () => {
    try {
      setLoading(true);
      setError("");

      const response = await notificationService.getNotifications({
        page: 1,
        pageSize: 12
      });
      const list = Array.isArray(response.data)
        ? response.data
        : response.data?.data || [];
      setNotifications(list);
      await refreshUnreadCount();
    } catch (err) {
      console.error("Unable to load notifications:", err);
      setError("Unable to load notifications.");
    } finally {
      setLoading(false);
    }
  }, [refreshUnreadCount]);

  useEffect(() => {
    const unsubscribe = subscribeNotifications((incoming) => {
      setNotifications((prev) => {
        if (prev.some((n) => n.id === incoming.id)) return prev;
        return [incoming, ...prev].slice(0, 12);
      });
    });
    return unsubscribe;
  }, [subscribeNotifications]);

  const toggleDropdown = () => {
    const nextState = !open;
    setOpen(nextState);
    if (nextState) {
      loadNotifications();
    }
  };

  const markAsRead = async (id) => {
    try {
      await notificationService.markAsRead(id);
      setNotifications((previous) =>
        previous.map((item) =>
          item.id === id ? { ...item, isRead: true } : item
        )
      );
      setUnreadCount((previous) => Math.max(0, previous - 1));
    } catch {
      setError("Unable to update notification.");
    }
  };

  const markAllAsRead = async () => {
    try {
      await notificationService.markAllAsRead();
      setNotifications((previous) =>
        previous.map((item) => ({ ...item, isRead: true }))
      );
      setUnreadCount(0);
    } catch {
      setError("Unable to update notifications.");
    }
  };

  const deleteNotification = async (id) => {
    const notification = notifications.find((item) => item.id === id);
    try {
      await notificationService.deleteNotification(id);
      setNotifications((previous) => previous.filter((item) => item.id !== id));
      if (notification && !notification.isRead) {
        setUnreadCount((previous) => Math.max(0, previous - 1));
      }
    } catch {
      setError("Unable to delete notification.");
    }
  };

  return (
    <div className="notification-wrapper">
      <button
        type="button"
        className="notification-trigger"
        onClick={toggleDropdown}
        aria-label={`Notifications (${unreadCount} unread, ${connectionState})`}
        aria-expanded={open}
        title={`Live status: ${connectionState}`}
      >
        <Bell size={20} />

        {unreadCount > 0 && (
          <span className="notification-badge">
            {unreadCount > 99 ? "99+" : unreadCount}
          </span>
        )}
        <span
          className={`notif-live-dot ${connectionState}`}
          aria-hidden="true"
        />
      </button>

      {open && (
        <>
          <div
            className="notification-backdrop"
            onClick={() => setOpen(false)}
          />

          <div className="notification-dropdown">
            <div className="notification-heading">
              <div>
                <h3>Notifications</h3>
                <span>
                  {unreadCount} unread · {connectionState}
                </span>
              </div>

              <button
                type="button"
                className="notification-close"
                onClick={() => setOpen(false)}
                aria-label="Close notifications"
              >
                <X size={18} />
              </button>
            </div>

            {unreadCount > 0 && (
              <button
                type="button"
                className="notification-read-all"
                onClick={markAllAsRead}
              >
                <CheckCheck size={15} />
                Mark all as read
              </button>
            )}

            {error && (
              <div className="notification-error">
                {error}
                <button type="button" onClick={() => setError("")}>×</button>
              </div>
            )}

            <div className="notification-list">
              {loading ? (
                <div className="notification-empty">
                  <RefreshCw size={20} />
                  <p>Loading notifications...</p>
                </div>
              ) : notifications.length === 0 ? (
                <div className="notification-empty">
                  <Bell size={28} />
                  <p>No notifications yet.</p>
                </div>
              ) : (
                notifications.map((item) => (
                  <div
                    key={item.id}
                    className={`notification-item ${item.isRead ? "read" : "unread"}`}
                  >
                    <div className="notification-item-content">
                      <div className="notification-item-title">
                        <strong>{item.title}</strong>
                        {!item.isRead && <span className="notification-unread-dot" />}
                      </div>

                      <div className="notification-item-badges">
                        {item.category && (
                          <span className="notification-mini-cat">{item.category}</span>
                        )}
                        {item.priority && item.priority !== "Normal" && (
                          <span className={`notification-mini-pri ${item.priority.toLowerCase()}`}>
                            {item.priority}
                          </span>
                        )}
                      </div>

                      <p>{maskNotificationMessage(item)}</p>

                      <span className="notification-date">
                        {formatRelativeTime(item.createdAt)}
                      </span>
                    </div>

                    <div className="notification-item-actions">
                      {!item.isRead && (
                        <button
                          type="button"
                          title="Mark as read"
                          onClick={() => markAsRead(item.id)}
                        >
                          <Check size={16} />
                        </button>
                      )}

                      <button
                        type="button"
                        title="Delete notification"
                        onClick={() => deleteNotification(item.id)}
                      >
                        <Trash2 size={16} />
                      </button>
                    </div>
                  </div>
                ))
              )}
            </div>

            <div className="notification-footer-bar">
              <button
                type="button"
                className="notification-refresh"
                onClick={loadNotifications}
                disabled={loading}
              >
                <RefreshCw size={14} />
                Refresh
              </button>

              {onViewAll && (
                <button
                  type="button"
                  className="notification-view-all"
                  onClick={() => {
                    setOpen(false);
                    onViewAll();
                  }}
                >
                  View all <ArrowRight size={14} />
                </button>
              )}
            </div>
          </div>
        </>
      )}
    </div>
  );
}

export default NotificationBell;

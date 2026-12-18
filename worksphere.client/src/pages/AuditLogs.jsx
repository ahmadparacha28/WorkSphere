import { useEffect, useState } from "react";
import { ChevronLeft, ChevronRight, Eye, Search, X } from "lucide-react";
import api from "../services/api";
import "./AuditLogs.css";

const pageSize = 10;

function toStartOfDay(date) {
  return date ? `${date}T00:00:00Z` : undefined;
}

function toEndOfDay(date) {
  return date ? `${date}T23:59:59.999Z` : undefined;
}

function formatDate(value) {
  if (!value) return "—";

  return new Date(value).toLocaleString(undefined, {
    dateStyle: "medium",
    timeStyle: "short"
  });
}

function parseValues(value) {
  if (!value) return null;

  try {
    return JSON.parse(value);
  } catch {
    return value;
  }
}

function AuditValues({ title, value }) {
  const parsed = parseValues(value);

  return (
    <section className="audit-detail-values">
      <h3>{title}</h3>
      {parsed && typeof parsed === "object" ? (
        <dl>
          {Object.entries(parsed).map(([key, item]) => (
            <div key={key}>
              <dt>{key}</dt>
              <dd>{item == null || item === "" ? "—" : String(item)}</dd>
            </div>
          ))}
        </dl>
      ) : (
        <p>{parsed || "No values recorded."}</p>
      )}
    </section>
  );
}

function AuditLogs() {
  const [filters, setFilters] = useState({
    search: "",
    userId: "",
    action: "",
    entityName: "",
    fromDate: "",
    toDate: "",
    sort: "newest"
  });
  const [options, setOptions] = useState({
    users: [],
    actions: [],
    entities: []
  });
  const [logs, setLogs] = useState([]);
  const [selectedLog, setSelectedLog] = useState(null);
  const [page, setPage] = useState(1);
  const [totalRecords, setTotalRecords] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");

  useEffect(() => {
    let active = true;

    api.get("/AuditLogs", {
      params: {
        search: filters.search.trim() || undefined,
        userId: filters.userId || undefined,
        action: filters.action || undefined,
        entityName: filters.entityName || undefined,
        fromDate: toStartOfDay(filters.fromDate),
        toDate: toEndOfDay(filters.toDate),
        sort: filters.sort,
        page,
        pageSize
      }
    })
      .then(response => {
        if (!active) return;

        setLogs(response.data.data || []);
        setTotalRecords(response.data.totalRecords || 0);
        setTotalPages(Math.max(response.data.totalPages || 1, 1));
        setError("");
      })
      .catch(requestError => {
        if (!active) return;

        console.error("Audit log loading error:", requestError);
        setLogs([]);
        setError(
          requestError.response?.data?.title ||
          requestError.response?.data ||
          "Unable to load audit logs."
        );
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [filters, page]);

  useEffect(() => {
    let active = true;

    api.get("/AuditLogs/filters")
      .then(response => {
        if (active) {
          setOptions({
            users: response.data.users || [],
            actions: response.data.actions || [],
            entities: response.data.entities || []
          });
        }
      })
      .catch(requestError => {
        console.error("Audit filter loading error:", requestError);
      });

    return () => {
      active = false;
    };
  }, []);

  const updateFilter = (name, value) => {
    setLoading(true);
    setError("");
    setPage(1);
    setFilters(current => ({ ...current, [name]: value }));
  };

  const updatePage = value => {
    setLoading(true);
    setError("");
    setPage(value);
  };

  const getRange = () => {
    if (!logs.length) return "Showing 0 of 0 audit events";

    const first = (page - 1) * pageSize + 1;
    const last = first + logs.length - 1;
    return `Showing ${first}–${last} of ${totalRecords} audit events`;
  };

  return (
    <div className="audit-page">
      <div className="audit-heading">
        <div>
          <h2>Audit Logs</h2>
          <p>Review administrative and workforce activity.</p>
        </div>
        <label className="audit-sort">
          <span>Order</span>
          <select
            value={filters.sort}
            onChange={event => updateFilter("sort", event.target.value)}
          >
            <option value="newest">Newest first</option>
            <option value="oldest">Oldest first</option>
          </select>
        </label>
      </div>

      <div className="audit-toolbar">
        <label className="audit-search">
          <Search size={17} />
          <input
            type="search"
            placeholder="Search users, actions, entities..."
            value={filters.search}
            onChange={event => updateFilter("search", event.target.value)}
          />
        </label>

        <select
          aria-label="Filter by user"
          value={filters.userId}
          onChange={event => updateFilter("userId", event.target.value)}
        >
          <option value="">All users</option>
          {options.users.map(user => (
            <option key={`${user.userId}-${user.userName}`} value={user.userId}>
              {user.userName}
            </option>
          ))}
        </select>

        <select
          aria-label="Filter by action"
          value={filters.action}
          onChange={event => updateFilter("action", event.target.value)}
        >
          <option value="">All actions</option>
          {options.actions.map(action => (
            <option key={action} value={action}>{action}</option>
          ))}
        </select>

        <select
          aria-label="Filter by entity"
          value={filters.entityName}
          onChange={event => updateFilter("entityName", event.target.value)}
        >
          <option value="">All entities</option>
          {options.entities.map(entity => (
            <option key={entity} value={entity}>{entity}</option>
          ))}
        </select>

        <label className="audit-date-filter">
          <span>From</span>
          <input
            aria-label="Start date"
            type="date"
            value={filters.fromDate}
            max={filters.toDate || undefined}
            onChange={event => updateFilter("fromDate", event.target.value)}
          />
        </label>

        <label className="audit-date-filter">
          <span>To</span>
          <input
            aria-label="End date"
            type="date"
            value={filters.toDate}
            min={filters.fromDate || undefined}
            onChange={event => updateFilter("toDate", event.target.value)}
          />
        </label>
      </div>

      {error && <div className="audit-error">{String(error)}</div>}

      <div className="audit-table-card">
        {loading ? (
          <div className="audit-empty">Loading audit logs...</div>
        ) : logs.length === 0 ? (
          <div className="audit-empty">No audit events match these filters.</div>
        ) : (
          <div className="audit-table-scroll">
            <table className="audit-table">
              <thead>
                <tr>
                  <th>Date</th>
                  <th>User</th>
                  <th>Role</th>
                  <th>Action</th>
                  <th>Entity</th>
                  <th>Description</th>
                  <th><span className="visually-hidden">Details</span></th>
                </tr>
              </thead>
              <tbody>
                {logs.map(log => (
                  <tr key={log.id}>
                    <td>{formatDate(log.createdAt)}</td>
                    <td>{log.userName || "System"}</td>
                    <td>{log.userRole || "—"}</td>
                    <td>
                      <span className={`audit-action ${log.action.toLowerCase()}`}>
                        {log.action}
                      </span>
                    </td>
                    <td>
                      <strong>{log.entityName}</strong>
                      {log.entityId && <small>#{log.entityId}</small>}
                    </td>
                    <td className="audit-description">{log.description}</td>
                    <td>
                      <button
                        type="button"
                        className="audit-details-button"
                        aria-label={`View details for ${log.entityName} ${log.action}`}
                        onClick={() => setSelectedLog(log)}
                      >
                        <Eye size={17} />
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}

        <div className="audit-pagination">
          <span>{getRange()}</span>
          <div>
            <button
              type="button"
              disabled={page <= 1 || loading}
              onClick={() => updatePage(current => current - 1)}
            >
              <ChevronLeft size={17} /> Previous
            </button>
            <span>Page {page} of {totalPages}</span>
            <button
              type="button"
              disabled={page >= totalPages || loading}
              onClick={() => updatePage(current => current + 1)}
            >
              Next <ChevronRight size={17} />
            </button>
          </div>
        </div>
      </div>

      {selectedLog && (
        <div
          className="audit-modal-overlay"
          onClick={() => setSelectedLog(null)}
        >
          <section
            className="audit-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="audit-detail-title"
            onClick={event => event.stopPropagation()}
          >
            <header>
              <div>
                <h2 id="audit-detail-title">Audit event details</h2>
                <p>{selectedLog.description}</p>
              </div>
              <button
                type="button"
                aria-label="Close details"
                onClick={() => setSelectedLog(null)}
              >
                <X size={20} />
              </button>
            </header>

            <dl className="audit-detail-meta">
              <div><dt>Date</dt><dd>{formatDate(selectedLog.createdAt)}</dd></div>
              <div><dt>User</dt><dd>{selectedLog.userName || "System"}</dd></div>
              <div><dt>Role</dt><dd>{selectedLog.userRole || "—"}</dd></div>
              <div><dt>Action</dt><dd>{selectedLog.action}</dd></div>
              <div><dt>Entity</dt><dd>{selectedLog.entityName} {selectedLog.entityId ? `#${selectedLog.entityId}` : ""}</dd></div>
              <div><dt>IP address</dt><dd>{selectedLog.ipAddress || "—"}</dd></div>
            </dl>

            <div className="audit-detail-columns">
              <AuditValues title="Previous values" value={selectedLog.oldValues} />
              <AuditValues title="New values" value={selectedLog.newValues} />
            </div>
          </section>
        </div>
      )}
    </div>
  );
}

export default AuditLogs;

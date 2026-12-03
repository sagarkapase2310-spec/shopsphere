import { useEffect, useState } from 'react';
import { getHangfireAccess, getNotifications, resendNotification } from '../../api/notificationApi';
import type { NotificationItem } from '../../api/notificationApi';
import type { PagedResult } from '../../types/catalog';
import { formatDate } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';
import SuccessMessage from '../../components/SuccessMessage';
import Pagination from '../../components/Pagination';

// Admin: every email the system tried to send, with status and errors.
function AdminNotificationsPage() {
  const [result, setResult] = useState<PagedResult<NotificationItem> | null>(null);
  const [error, setError] = useState('');
  const [message, setMessage] = useState('');

  const [status, setStatus] = useState('');
  const [page, setPage] = useState(1);
  const [reloadCounter, setReloadCounter] = useState(0);
  const [openId, setOpenId] = useState<number | null>(null); // which email body is shown

  useEffect(() => {
    getNotifications(status, page)
      .then((data) => setResult(data))
      .catch((err) => setError(getErrorMessage(err)));
  }, [status, page, reloadCounter]);

  async function handleResend(id: number) {
    setError('');
    setMessage('');
    try {
      await resendNotification(id);
      setMessage('Email put in the queue again. Refresh in a few seconds.');
      setReloadCounter(reloadCounter + 1);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  async function openJobDashboard() {
    setError('');
    try {
      // 1. Ask the API for a short "dashboard" cookie (we are an admin).
      await getHangfireAccess();
      // 2. Open the Hangfire dashboard of the API in a new tab.
      window.open(`${import.meta.env.VITE_API_BASE_URL}/hangfire`, '_blank');
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  function statusBadge(value: string) {
    if (value === 'Sent') return <span className="badge badge-green">Sent</span>;
    if (value === 'Failed') return <span className="badge badge-red">Failed</span>;
    return <span className="badge badge-yellow">{value}</span>;
  }

  return (
    <div>
      <div className="page-header">
        <h1>Notifications</h1>
        <Button variant="secondary" onClick={openJobDashboard}>Open job dashboard (Hangfire)</Button>
      </div>
      <p className="hint">
        Emails are sent in the background. A failed email is retried 3 times (after 10s, 30s and 60s).
      </p>

      {error && <ErrorMessage message={error} />}
      {message && <SuccessMessage message={message} />}

      <div className="filters">
        <select className="input" value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
          <option value="">All</option>
          <option value="Pending">Pending</option>
          <option value="Sent">Sent</option>
          <option value="Failed">Failed</option>
        </select>
        <Button variant="secondary" onClick={() => setReloadCounter(reloadCounter + 1)}>Refresh</Button>
      </div>

      {!result ? (
        <Loader text="Loading notifications..." />
      ) : (
        <>
          <table className="table">
            <thead>
              <tr>
                <th>Date</th>
                <th>Type</th>
                <th>To</th>
                <th>Subject</th>
                <th>Status</th>
                <th>Tries</th>
                <th></th>
              </tr>
            </thead>
            <tbody>
              {result.items.map((n) => (
                <tr key={n.id}>
                  <td>{formatDate(n.createdAt)}</td>
                  <td>{n.type}</td>
                  <td>{n.toEmail}</td>
                  <td>
                    <button className="link-button" onClick={() => setOpenId(openId === n.id ? null : n.id)}>
                      {n.subject}
                    </button>
                    {openId === n.id && <div className="hint email-body">{n.body}</div>}
                    {n.lastError && <div className="field-error">{n.lastError}</div>}
                  </td>
                  <td>{statusBadge(n.status)}</td>
                  <td>{n.attempts}</td>
                  <td>
                    {n.status === 'Failed' && (
                      <button className="link-button" onClick={() => handleResend(n.id)}>Resend</button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>

          {result.items.length === 0 && <p>No notifications.</p>}

          <Pagination page={result.page} totalPages={result.totalPages} onPageChange={setPage} />
        </>
      )}
    </div>
  );
}

export default AdminNotificationsPage;

import { useState } from 'react';
import type { FormEvent } from 'react';
import { downloadReportCsv, getReport } from '../../api/reportApi';
import type { ReportResult } from '../../types/report';
import { formatDate, formatPrice } from '../../utils/format';
import { getErrorMessage } from '../../utils/getErrorMessage';
import Button from '../../components/Button';
import Loader from '../../components/Loader';
import ErrorMessage from '../../components/ErrorMessage';

const REPORTS = [
  { value: 'sales', label: 'Sales report' },
  { value: 'products', label: 'Product performance' },
  { value: 'customers', label: 'Customer purchases' },
  { value: 'inventory', label: 'Inventory (today)' },
  { value: 'order-status', label: 'Orders by status' },
];

// Date as "yyyy-mm-dd" (the format of <input type="date">)
function toInputDate(date: Date): string {
  return date.toISOString().substring(0, 10);
}

// Admin: choose a report + date range, see it as a table, export it as CSV.
function AdminReportsPage() {
  const [reportType, setReportType] = useState('sales');

  // Default dates: the last 30 days. (Worked out once, when the page opens.)
  const [from, setFrom] = useState(() => toInputDate(new Date(Date.now() - 29 * 24 * 60 * 60 * 1000)));
  const [to, setTo] = useState(() => toInputDate(new Date()));
  const [groupBy, setGroupBy] = useState('day');

  const [report, setReport] = useState<ReportResult | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState('');

  async function handleRun(event: FormEvent) {
    event.preventDefault();
    setError('');
    setLoading(true);
    try {
      const data = await getReport(reportType, from, to, groupBy);
      setReport(data);
    } catch (err) {
      setError(getErrorMessage(err));
      setReport(null);
    } finally {
      setLoading(false);
    }
  }

  async function handleExport() {
    setError('');
    try {
      await downloadReportCsv(reportType, from, to, groupBy);
    } catch (err) {
      setError(getErrorMessage(err));
    }
  }

  // Show each value in the right format, using the column type from the API.
  function formatCell(value: string | number | null, type: string) {
    if (value === null) return '';
    if (type === 'money') return formatPrice(Number(value));
    if (type === 'date') return formatDate(String(value));
    return String(value);
  }

  // Sum of a money/number column (shown in the last row). Not for "Share %" or averages.
  function columnTotal(index: number, name: string, type: string) {
    if (!report || (type !== 'money' && type !== 'number')) return '';
    if (name.startsWith('Average') || name.includes('%') || name === 'Price' || name === 'Low stock limit') return '';
    const total = report.rows.reduce((sum, row) => sum + Number(row[index] ?? 0), 0);
    return type === 'money' ? formatPrice(total) : String(total);
  }

  return (
    <div>
      <h1>Reports</h1>

      <form className="filters" onSubmit={handleRun}>
        <select className="input" value={reportType} onChange={(e) => { setReportType(e.target.value); setReport(null); }}>
          {REPORTS.map((r) => (
            <option key={r.value} value={r.value}>{r.label}</option>
          ))}
        </select>

        {/* The inventory report is "today", so it has no dates. */}
        {reportType !== 'inventory' && (
          <>
            <label className="date-label">From <input className="input" type="date" value={from} onChange={(e) => setFrom(e.target.value)} required /></label>
            <label className="date-label">To <input className="input" type="date" value={to} onChange={(e) => setTo(e.target.value)} required /></label>
          </>
        )}

        {reportType === 'sales' && (
          <select className="input" value={groupBy} onChange={(e) => setGroupBy(e.target.value)}>
            <option value="day">By day</option>
            <option value="month">By month</option>
          </select>
        )}

        <Button type="submit">Show report</Button>
        <Button type="button" variant="secondary" onClick={handleExport}>Export CSV (Excel)</Button>
      </form>

      {error && <ErrorMessage message={error} />}
      {loading && <Loader text="Building report..." />}

      {report && !loading && (
        <>
          <h3>{report.title}</h3>

          {report.rows.length === 0 ? (
            <p>No data for these dates.</p>
          ) : (
            <table className="table">
              <thead>
                <tr>
                  {report.columns.map((c) => (
                    <th key={c.name} className={c.type === 'money' || c.type === 'number' ? 'align-right' : ''}>{c.name}</th>
                  ))}
                </tr>
              </thead>
              <tbody>
                {report.rows.map((row, rowIndex) => (
                  <tr key={rowIndex}>
                    {row.map((value, colIndex) => {
                      const column = report.columns[colIndex];
                      const isNumber = column.type === 'money' || column.type === 'number';
                      return (
                        <td key={colIndex} className={isNumber ? 'align-right' : ''}>
                          {formatCell(value, column.type)}
                        </td>
                      );
                    })}
                  </tr>
                ))}

                {/* Totals row */}
                <tr className="total-row">
                  {report.columns.map((c, index) => (
                    <td key={c.name} className="align-right">
                      {index === 0 ? 'Total' : columnTotal(index, c.name, c.type)}
                    </td>
                  ))}
                </tr>
              </tbody>
            </table>
          )}

          <p className="hint">Dates are in UTC. Sales count Confirmed, Processing, Shipped and Delivered orders.</p>
        </>
      )}
    </div>
  );
}

export default AdminReportsPage;

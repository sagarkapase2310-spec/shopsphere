import { useState } from 'react';
import type { MonthlySales } from '../../types/report';
import { formatPrice } from '../../utils/format';

const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

// A simple bar chart made with plain HTML + CSS (no chart library).
// One bar per month. The bar height = revenue of that month / biggest month.
// Hover a month to see its numbers. "Show as table" shows the same data as a table.
function MonthlySalesChart({ months }: { months: MonthlySales[] }) {
  const [showTable, setShowTable] = useState(false);

  // The biggest month is 100% height. (Use 1 if all are 0, so we never divide by 0.)
  const maxRevenue = Math.max(1, ...months.map((m) => m.revenue));

  return (
    <div className="card chart-card">
      <div className="page-header">
        <h3>Monthly sales (last 12 months)</h3>
        <button className="link-button" onClick={() => setShowTable(!showTable)}>
          {showTable ? 'Show as chart' : 'Show as table'}
        </button>
      </div>

      {showTable ? (
        <table className="table">
          <thead>
            <tr><th>Month</th><th>Orders</th><th>Revenue</th></tr>
          </thead>
          <tbody>
            {months.map((m) => (
              <tr key={`${m.year}-${m.month}`}>
                <td>{MONTH_NAMES[m.month - 1]} {m.year}</td>
                <td>{m.orders}</td>
                <td>{formatPrice(m.revenue)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      ) : (
        <div className="bar-chart">
          {/* One quiet line + label at the top for the biggest value */}
          <div className="bar-chart-max">{formatPrice(maxRevenue === 1 ? 0 : maxRevenue)}</div>

          <div className="bar-chart-plot">
            {months.map((m) => {
              const heightPercent = (m.revenue / maxRevenue) * 100;
              const label = `${MONTH_NAMES[m.month - 1]} ${m.year}`;

              return (
                // The whole column is the hover area (bigger than the bar, easier to hit).
                <div key={`${m.year}-${m.month}`} className="bar-column"
                  aria-label={`${label}: ${formatPrice(m.revenue)}, ${m.orders} orders`}>
                  <div className="bar" style={{ height: `${heightPercent}%` }} />
                  <div className="chart-tooltip">
                    <strong>{label}</strong><br />
                    {formatPrice(m.revenue)}<br />
                    {m.orders} order(s)
                  </div>
                </div>
              );
            })}
          </div>

          <div className="bar-chart-labels">
            {months.map((m) => (
              <span key={`${m.year}-${m.month}`}>{MONTH_NAMES[m.month - 1]}</span>
            ))}
          </div>
        </div>
      )}
    </div>
  );
}

export default MonthlySalesChart;

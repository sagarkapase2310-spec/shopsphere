// A coloured label for an order status.
function StatusBadge({ status }: { status: string }) {
  let colorClass = 'badge-gray';

  if (status === 'Pending' || status === 'ReturnRequested') {
    colorClass = 'badge-yellow';
  } else if (status === 'Confirmed' || status === 'Processing' || status === 'Shipped') {
    colorClass = 'badge-blue';
  } else if (status === 'Delivered' || status === 'Refunded') {
    colorClass = 'badge-green';
  } else if (status === 'Cancelled' || status === 'PaymentFailed' || status === 'Returned') {
    colorClass = 'badge-red';
  }

  return <span className={`badge ${colorClass}`}>{status}</span>;
}

export default StatusBadge;

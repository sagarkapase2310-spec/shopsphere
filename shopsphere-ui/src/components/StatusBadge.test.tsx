import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import StatusBadge from './StatusBadge';

describe('StatusBadge', () => {
  // it.each = the same test with different values
  it.each([
    ['Pending', 'badge-yellow'],
    ['Shipped', 'badge-blue'],
    ['Delivered', 'badge-green'],
    ['Cancelled', 'badge-red'],
  ])('shows "%s" with the class %s', (status, expectedClass) => {
    render(<StatusBadge status={status} />);

    const badge = screen.getByText(status);
    expect(badge).toHaveClass('badge', expectedClass);
  });
});

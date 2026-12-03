// Runs before every test file.
import '@testing-library/jest-dom/vitest'; // adds matchers like expect(element).toBeInTheDocument()
import { afterEach } from 'vitest';
import { cleanup } from '@testing-library/react';

// Remove what the last test put on the (fake) page, so every test starts clean.
afterEach(() => {
  cleanup();
});

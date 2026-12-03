import type { Category } from '../types/catalog';

// 32999 -> "₹32,999"
const priceFormatter = new Intl.NumberFormat('en-IN', {
  style: 'currency',
  currency: 'INR',
  maximumFractionDigits: 2,
});

export function formatPrice(price: number): string {
  return priceFormatter.format(price);
}

// The API gives "/uploads/products/abc.jpg". The browser needs the full address of the API.
export function getImageUrl(imageUrl: string | null): string | null {
  if (!imageUrl) {
    return null;
  }
  return `${import.meta.env.VITE_API_BASE_URL}${imageUrl}`;
}

// Turns the category tree into a flat list for a <select>:
//   Electronics
//   — Mobiles
//   — Laptops
export function flattenCategories(categories: Category[]): { id: number; label: string }[] {
  const options: { id: number; label: string }[] = [];

  for (const parent of categories) {
    options.push({ id: parent.id, label: parent.name });

    for (const child of parent.subCategories) {
      options.push({ id: child.id, label: `— ${child.name}` });
    }
  }

  return options;
}

// "2026-12-02T10:30:00Z" -> "2 Dec 2026, 4:00 pm" (in the user's time zone)
export function formatDate(value: string): string {
  // The API sends UTC dates. If there is no "Z" at the end, add it so the browser knows it is UTC.
  const text = value.endsWith('Z') ? value : `${value}Z`;
  return new Date(text).toLocaleString('en-IN', {
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    hour: 'numeric',
    minute: '2-digit',
  });
}

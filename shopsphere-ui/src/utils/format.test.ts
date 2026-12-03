import { describe, expect, it } from 'vitest';
import { flattenCategories, formatPrice, getImageUrl } from './format';
import type { Category } from '../types/catalog';

describe('formatPrice', () => {
  it('shows rupees with Indian number grouping', () => {
    expect(formatPrice(32999)).toBe('₹32,999.00');
    expect(formatPrice(150000)).toBe('₹1,50,000.00'); // lakh grouping
  });
});

describe('getImageUrl', () => {
  it('adds the API address in front of the image path', () => {
    expect(getImageUrl('/uploads/products/a.jpg')).toBe('http://api.test/uploads/products/a.jpg');
  });

  it('returns null when there is no image', () => {
    expect(getImageUrl(null)).toBeNull();
  });
});

describe('flattenCategories', () => {
  it('puts subcategories under their parent with a dash', () => {
    const categories: Category[] = [
      {
        id: 1, name: 'Electronics', description: null, isActive: true, parentCategoryId: null,
        subCategories: [
          { id: 2, name: 'Mobiles', description: null, isActive: true, parentCategoryId: 1, subCategories: [] },
        ],
      },
      { id: 3, name: 'Fashion', description: null, isActive: true, parentCategoryId: null, subCategories: [] },
    ];

    expect(flattenCategories(categories)).toEqual([
      { id: 1, label: 'Electronics' },
      { id: 2, label: '— Mobiles' },
      { id: 3, label: 'Fashion' },
    ]);
  });
});

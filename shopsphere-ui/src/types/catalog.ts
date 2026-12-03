// Same shapes as the backend DTOs in ShopSphere.Application/DTOs/Catalog

export interface Category {
  id: number;
  name: string;
  description: string | null;
  isActive: boolean;
  parentCategoryId: number | null;
  subCategories: Category[];
}

export interface CategoryRequest {
  name: string;
  description: string | null;
  isActive: boolean;
  parentCategoryId: number | null;
}

export interface ProductListItem {
  id: number;
  name: string;
  sku: string;
  price: number;
  stockQuantity: number;
  isActive: boolean;
  categoryId: number;
  categoryName: string;
  mainImageUrl: string | null;
}

export interface ProductImage {
  id: number;
  imageUrl: string;
  isMain: boolean;
}

export interface ProductDetails {
  id: number;
  name: string;
  description: string | null;
  sku: string;
  price: number;
  stockQuantity: number;
  isActive: boolean;
  categoryId: number;
  categoryName: string;
  lowStockThreshold: number;
  rowVersion: string;
  images: ProductImage[];
  createdAt: string;
  updatedAt: string | null;
}

export interface ProductRequest {
  name: string;
  description: string | null;
  sku: string;
  price: number;
  stockQuantity: number;
  isActive: boolean;
  categoryId: number;
  rowVersion?: string; // only for update (optimistic concurrency)
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

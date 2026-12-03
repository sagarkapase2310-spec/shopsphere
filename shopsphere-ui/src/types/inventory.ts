// Same shapes as the backend DTOs in ShopSphere.Application/DTOs/Inventory

export interface InventoryItem {
  productId: number;
  productName: string;
  sku: string;
  isActive: boolean;
  price: number;
  stockQuantity: number;
  lowStockThreshold: number;
  stockStatus: string; // "OK", "Low" or "Out"
}

export interface InventoryTransaction {
  id: number;
  type: string;
  quantityChange: number;
  stockAfter: number;
  orderId: number | null;
  note: string | null;
  changedByUserId: number;
  createdAt: string;
}

export interface InventoryReport {
  totalProducts: number;
  totalUnits: number;
  totalStockValue: number;
  lowStockCount: number;
  outOfStockCount: number;
}

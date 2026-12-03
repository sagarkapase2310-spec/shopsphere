// Same shapes as the backend DTOs in ShopSphere.Application/DTOs/Reports

export interface BestSeller {
  productId: number;
  productName: string;
  quantitySold: number;
  revenue: number;
}

export interface LowStockProduct {
  productId: number;
  productName: string;
  sku: string;
  stockQuantity: number;
  lowStockThreshold: number;
}

export interface MonthlySales {
  year: number;
  month: number; // 1 - 12
  orders: number;
  revenue: number;
}

export interface Dashboard {
  totalRevenue: number;
  totalOrders: number;
  pendingOrders: number;
  deliveredOrders: number;
  cancelledOrders: number;
  totalCustomers: number;
  bestSellers: BestSeller[];
  lowStockProducts: LowStockProduct[];
  monthlySales: MonthlySales[];
}

export interface ReportColumn {
  name: string;
  type: string; // "text", "number", "money", "date"
}

export interface ReportResult {
  title: string;
  columns: ReportColumn[];
  rows: (string | number | null)[][];
}

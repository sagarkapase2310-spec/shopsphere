// Same shapes as the backend DTOs in ShopSphere.Application/DTOs/Orders

export interface Address {
  id: number;
  fullName: string;
  phone: string;
  line1: string;
  line2: string | null;
  city: string;
  state: string;
  postalCode: string;
  country: string;
  isDefault: boolean;
}

export interface AddressRequest {
  fullName: string;
  phone: string;
  line1: string;
  line2: string | null;
  city: string;
  state: string;
  postalCode: string;
  isDefault: boolean;
}

export interface OrderListItem {
  id: number;
  orderNumber: string;
  status: string;
  total: number;
  itemCount: number;
  customerName: string;
  customerEmail: string;
  createdAt: string;
}

export interface OrderItem {
  productId: number;
  productName: string;
  sku: string;
  unitPrice: number;
  quantity: number;
  lineTotal: number;
}

export interface OrderHistory {
  status: string;
  note: string | null;
  changedAt: string;
}

export interface OrderDetails {
  id: number;
  orderNumber: string;
  status: string;
  // Microservices: "Waiting" (Catalog is reserving the stock), "Reserved" or "Failed"
  stockStatus: string;
  createdAt: string;
  customerName: string;
  customerEmail: string;
  subtotal: number;
  discount: number;
  shippingFee: number;
  total: number;
  shippingName: string;
  shippingPhone: string;
  shippingAddress: string;
  billingName: string;
  billingPhone: string;
  billingAddress: string;
  items: OrderItem[];
  history: OrderHistory[];
  canCancel: boolean;
  allowedNextStatuses: string[];
}

// All statuses (for the admin filter dropdown)
export const ORDER_STATUSES = [
  'Pending',
  'Confirmed',
  'Processing',
  'Shipped',
  'Delivered',
  'Cancelled',
  'PaymentFailed',
  'ReturnRequested',
  'Returned',
  'Refunded',
];

// Same shapes as the backend CartDto / CartItemDto

export interface CartItem {
  itemId: number;
  productId: number;
  productName: string;
  sku: string;
  imageUrl: string | null;
  unitPrice: number;
  quantity: number;
  lineTotal: number;
  availableStock: number;
  isAvailable: boolean;
  message: string | null;
}

export interface Cart {
  items: CartItem[];
  totalQuantity: number;
  subtotal: number;
  discount: number;
  shippingFee: number;
  total: number;
  hasProblems: boolean;
}

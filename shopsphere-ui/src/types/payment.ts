// Same shape as the backend PaymentDto
export interface Payment {
  id: number;
  orderId: number;
  method: string; // "CashOnDelivery" or "Online"
  status: string; // "Pending", "Succeeded", "Failed", "Refunded"
  amount: number;
  gatewayOrderId: string | null;
  gatewayPaymentId: string | null;
  gatewayRefundId: string | null;
  failureReason: string | null;
  createdAt: string;
  paidAt: string | null;
  refundedAt: string | null;
}

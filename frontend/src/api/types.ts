export type PaymentMethod = 'Cash' | 'Card' | 'Transfer' | 'Mixed';
export type SinglePaymentMethod = 'Cash' | 'Card' | 'Transfer';
export type SaleStatus = 'Completed' | 'Cancelled';
export type CashRegisterStatus = 'Open' | 'Closed';
export type CashMovementType = 'CashIn' | 'CashOut';
export type InventoryMovementType =
  | 'InitialSeed'
  | 'Restock'
  | 'SaleDeduction'
  | 'SaleCancellationRestock'
  | 'Adjustment';

export interface StoreDto {
  id: string;
  code: string;
  name: string;
  folioPrefix: string;
  nextFolioNumber: number;
  address: string;
  phone: string;
  isActive: boolean;
  createdAt: string;
}

export interface CategoryDto {
  id: string;
  name: string;
  isActive: boolean;
  createdAt: string;
}

export interface CreateCategoryRequest {
  name: string;
}

export interface ProductDto {
  id: string;
  sku: string;
  name: string;
  description: string | null;
  categoryId: string;
  category: string;
  costPrice: number;
  salePrice: number;
  isActive: boolean;
  stockOnHand: number | null;
  reorderPoint: number | null;
  createdAt: string;
  updatedAt: string;
}

export interface CreateProductRequest {
  name: string;
  description?: string | null;
  categoryId: string;
  costPrice: number;
  salePrice: number;
  reorderPoint?: number;
  initialStockByStore?: Record<string, number>;
}

export interface UpdateProductRequest {
  name: string;
  categoryId?: string;
  description?: string | null;
  costPrice?: number;
  salePrice?: number;
  isActive?: boolean;
}

export interface StoreInventoryDto {
  id: string;
  storeId: string;
  storeName: string;
  productId: string;
  sku: string;
  productName: string;
  categoryId: string;
  category: string;
  costPrice: number;
  salePrice: number;
  quantityOnHand: number;
  reorderPoint: number;
  isLowStock: boolean;
  updatedAt: string;
}

export interface RestockInventoryRequest {
  storeId: string;
  productId: string;
  quantity: number;
  notes?: string;
  performedBy?: string;
}

export interface AdjustInventoryRequest {
  storeId: string;
  productId: string;
  newQuantity: number;
  notes?: string;
  performedBy?: string;
}

export interface InventoryLedgerDto {
  id: string;
  storeId: string;
  storeName: string;
  productId: string;
  sku: string;
  productName: string;
  movementType: InventoryMovementType;
  quantityDelta: number;
  balanceBefore: number;
  balanceAfter: number;
  referenceType: string;
  referenceId: string | null;
  referenceFolio: string | null;
  notes: string | null;
  createdBy: string;
  createdAt: string;
}

export interface SaleItemDto {
  id: string;
  productId: string;
  sku: string;
  productName: string;
  quantity: number;
  unitPrice: number;
  unitCost: number;
  lineTotal: number;
  lineProfit: number;
}

export interface SalePaymentDto {
  id: string;
  method: PaymentMethod;
  amount: number;
  tenderedAmount: number;
  reference: string | null;
}

export interface SaleDto {
  id: string;
  storeId: string;
  storeName: string;
  storeCode: string;
  folio: string;
  status: SaleStatus;
  paymentMethod: PaymentMethod;
  subtotal: number;
  taxAmount: number;
  totalAmount: number;
  totalCost: number;
  netProfit: number;
  amountPaid: number;
  changeAmount: number;
  cashierName: string;
  notes: string | null;
  cancellationReason: string | null;
  cashRegisterSessionId: string | null;
  createdAt: string;
  cancelledAt: string | null;
  items: SaleItemDto[];
  payments: SalePaymentDto[];
}

export interface CreateSaleRequest {
  storeId: string;
  paymentMethod: PaymentMethod;
  items: Array<{ productId: string; quantity: number }>;
  payments: Array<{
    method: SinglePaymentMethod;
    amount: number;
    tenderedAmount?: number;
    reference?: string;
  }>;
  cashierName?: string;
  notes?: string;
}

export interface CancelSaleRequest {
  reason?: string;
  cancelledBy?: string;
}

export interface CashMovementDto {
  id: string;
  cashRegisterSessionId: string;
  storeId: string;
  type: CashMovementType;
  amount: number;
  reason: string;
  createdBy: string;
  createdAt: string;
}

export interface CashRegisterSessionDto {
  id: string;
  storeId: string;
  storeName: string;
  openedBy: string;
  closedBy: string | null;
  status: CashRegisterStatus;
  openingBalance: number;
  cashSalesTotal: number;
  cardSalesTotal: number;
  transferSalesTotal: number;
  manualCashInTotal: number;
  manualCashOutTotal: number;
  expectedCash: number;
  actualCountedCash: number | null;
  difference: number | null;
  closingNotes: string | null;
  completedSalesCount: number;
  openedAt: string;
  closedAt: string | null;
  movements: CashMovementDto[];
}

export interface CurrentCashRegisterResponse {
  hasOpenSession: boolean;
  session: CashRegisterSessionDto | null;
}

export interface PaymentBreakdownDto {
  method: PaymentMethod;
  totalAmount: number;
  paymentCount: number;
  percentageOfGrossSales: number;
}

export interface TicketModeBreakdownDto {
  paymentMethod: PaymentMethod;
  ticketCount: number;
  totalAmount: number;
}

export interface TopProductDto {
  productId: string;
  sku: string;
  productName: string;
  category: string;
  unitsSold: number;
  grossRevenue: number;
  totalCost: number;
  netProfit: number;
  marginPercent: number;
}

export interface StoreAnalyticsSummaryDto {
  storeId: string;
  storeCode: string;
  storeName: string;
  grossSales: number;
  totalCost: number;
  netProfit: number;
  profitMarginPercent: number;
  completedTicketsCount: number;
  cancelledTicketsCount: number;
  averageTicket: number;
}

export interface AnalyticsSummaryDto {
  storeId: string | null;
  scopeLabel: string;
  grossSales: number;
  totalCost: number;
  netProfit: number;
  profitMarginPercent: number;
  completedTicketsCount: number;
  cancelledTicketsCount: number;
  cancelledAmount: number;
  averageTicket: number;
  paymentBreakdown: PaymentBreakdownDto[];
  ticketModeBreakdown: TicketModeBreakdownDto[];
  topProducts: TopProductDto[];
  storeComparison: StoreAnalyticsSummaryDto[];
}

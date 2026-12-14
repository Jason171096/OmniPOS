import { apiFetch } from './client';
import type {
  AdjustInventoryRequest,
  InventoryLedgerDto,
  RestockInventoryRequest,
  StoreInventoryDto,
} from './types';

export const inventoryApi = {
  listByStore: (params: {
    storeId: string;
    search?: string;
    categoryId?: string;
    lowStockOnly?: boolean;
  }) => {
    const qs = new URLSearchParams({ storeId: params.storeId });
    const search = params.search?.trim();
    if (search) qs.set('search', search);
    const categoryId = params.categoryId?.trim();
    if (categoryId) qs.set('categoryId', categoryId);
    if (typeof params.lowStockOnly === 'boolean') {
      qs.set('lowStockOnly', String(params.lowStockOnly));
    }
    return apiFetch<StoreInventoryDto[]>(`/api/inventory?${qs.toString()}`);
  },
  restock: (payload: RestockInventoryRequest) =>
    apiFetch<StoreInventoryDto>('/api/inventory/restock', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  adjust: (payload: AdjustInventoryRequest) =>
    apiFetch<StoreInventoryDto>('/api/inventory/adjust', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  ledger: (params: { storeId: string; productId?: string; limit?: number }) => {
    const qs = new URLSearchParams({ storeId: params.storeId });
    const productId = params.productId?.trim();
    if (productId) qs.set('productId', productId);
    if (typeof params.limit === 'number' && Number.isFinite(params.limit)) {
      qs.set('limit', String(params.limit));
    }
    return apiFetch<InventoryLedgerDto[]>(`/api/inventory/ledger?${qs.toString()}`);
  },
};

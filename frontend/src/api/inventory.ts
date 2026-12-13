import { apiFetch } from './client';
import type {
  AdjustInventoryRequest,
  InventoryLedgerDto,
  RestockInventoryRequest,
  StoreInventoryDto,
} from './types';

export const inventoryApi = {
  listByStore: (params: { storeId: string; search?: string; lowStockOnly?: boolean }) => {
    const qs = new URLSearchParams({ storeId: params.storeId });
    if (params.search) qs.set('search', params.search);
    if (params.lowStockOnly) qs.set('lowStockOnly', 'true');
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
    if (params.productId) qs.set('productId', params.productId);
    if (params.limit) qs.set('limit', String(params.limit));
    return apiFetch<InventoryLedgerDto[]>(`/api/inventory/ledger?${qs.toString()}`);
  },
};

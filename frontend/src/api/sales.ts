import { apiFetch } from './client';
import type { CancelSaleRequest, CreateSaleRequest, SaleDto, SaleStatus } from './types';

export const salesApi = {
  list: (params: { storeId?: string; status?: SaleStatus; search?: string; limit?: number }) => {
    const qs = new URLSearchParams();
    if (params.storeId) qs.set('storeId', params.storeId);
    if (params.status) qs.set('status', params.status);
    if (params.search) qs.set('search', params.search);
    if (params.limit) qs.set('limit', String(params.limit));
    const query = qs.toString();
    return apiFetch<SaleDto[]>(`/api/sales${query ? `?${query}` : ''}`);
  },
  getById: (id: string) => apiFetch<SaleDto>(`/api/sales/${id}`),
  create: (payload: CreateSaleRequest) =>
    apiFetch<SaleDto>('/api/sales', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  cancel: (id: string, payload?: CancelSaleRequest) =>
    apiFetch<SaleDto>(`/api/sales/${id}/cancel`, {
      method: 'POST',
      body: JSON.stringify(payload ?? {}),
    }),
};

import { apiFetch } from './client';
import type { CreateProductRequest, ProductDto } from './types';

export const productsApi = {
  list: (params: { storeId?: string; search?: string; category?: string }) => {
    const qs = new URLSearchParams();
    if (params.storeId) qs.set('storeId', params.storeId);
    if (params.search) qs.set('search', params.search);
    if (params.category) qs.set('category', params.category);
    const query = qs.toString();
    return apiFetch<ProductDto[]>(`/api/products${query ? `?${query}` : ''}`);
  },
  create: (payload: CreateProductRequest) =>
    apiFetch<ProductDto>('/api/products', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
};

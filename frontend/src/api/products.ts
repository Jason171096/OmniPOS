import { apiFetch } from './client';
import type { CreateProductRequest, ProductDto, UpdateProductRequest } from './types';

export const productsApi = {
  list: (params: {
    storeId?: string;
    search?: string;
    category?: string;
    categoryId?: string;
    includeInactive?: boolean;
  }) => {
    const qs = new URLSearchParams();
    if (params.storeId?.trim()) qs.set('storeId', params.storeId.trim());
    if (params.search?.trim()) qs.set('search', params.search.trim());
    if (params.category?.trim()) qs.set('category', params.category.trim());
    if (params.categoryId?.trim()) qs.set('categoryId', params.categoryId.trim());
    if (typeof params.includeInactive === 'boolean') {
      qs.set('includeInactive', String(params.includeInactive));
    }
    const query = qs.toString();
    return apiFetch<ProductDto[]>(`/api/products${query ? `?${query}` : ''}`);
  },
  create: (payload: CreateProductRequest) =>
    apiFetch<ProductDto>('/api/products', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  update: (id: string, payload: UpdateProductRequest) =>
    apiFetch<ProductDto>(`/api/products/${id}`, {
      method: 'PUT',
      body: JSON.stringify(payload),
    }),
  remove: (id: string) =>
    apiFetch<void>(`/api/products/${id}`, {
      method: 'DELETE',
    }),
};

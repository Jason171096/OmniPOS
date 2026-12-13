import { apiFetch } from './client';
import type { StoreDto } from './types';

export const storesApi = {
  list: () => apiFetch<StoreDto[]>('/api/stores'),
  getById: (id: string) => apiFetch<StoreDto>(`/api/stores/${id}`),
};

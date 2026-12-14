import { apiFetch } from './client';
import type { CategoryDto, CreateCategoryRequest } from './types';

export const categoriesApi = {
  list: () => apiFetch<CategoryDto[]>('/api/categories'),
  create: (payload: CreateCategoryRequest) =>
    apiFetch<CategoryDto>('/api/categories', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
};

import { apiFetch } from './client';
import type { AnalyticsSummaryDto } from './types';

export const analyticsApi = {
  summary: (params: { storeId?: string | null; from?: string; to?: string }) => {
    const qs = new URLSearchParams();
    if (params.storeId) qs.set('storeId', params.storeId);
    if (params.from) qs.set('from', params.from);
    if (params.to) qs.set('to', params.to);
    const query = qs.toString();
    return apiFetch<AnalyticsSummaryDto>(`/api/analytics/summary${query ? `?${query}` : ''}`);
  },
};

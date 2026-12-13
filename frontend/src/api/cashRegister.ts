import { apiFetch } from './client';
import type {
  CashMovementType,
  CashRegisterSessionDto,
  CurrentCashRegisterResponse,
} from './types';

export const cashRegisterApi = {
  getCurrent: (storeId: string) =>
    apiFetch<CurrentCashRegisterResponse>(`/api/cash-registers/current?storeId=${storeId}`),
  history: (storeId: string, limit = 25) =>
    apiFetch<CashRegisterSessionDto[]>(`/api/cash-registers?storeId=${storeId}&limit=${limit}`),
  open: (payload: { storeId: string; openingBalance: number; openedBy?: string }) =>
    apiFetch<CashRegisterSessionDto>('/api/cash-registers/open', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  addMovement: (
    sessionId: string,
    payload: { type: CashMovementType; amount: number; reason: string; createdBy?: string }
  ) =>
    apiFetch<CashRegisterSessionDto>(`/api/cash-registers/${sessionId}/movements`, {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  close: (
    sessionId: string,
    payload: { actualCountedCash: number; closedBy?: string; closingNotes?: string }
  ) =>
    apiFetch<CashRegisterSessionDto>(`/api/cash-registers/${sessionId}/close`, {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
};

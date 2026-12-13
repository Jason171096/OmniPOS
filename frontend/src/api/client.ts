const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.replace(/\/$/, '') ?? '';

export interface ProblemPayload {
  title?: string;
  detail?: string;
  status?: number;
  errorCode?: string;
  sku?: string;
  productId?: string;
  productName?: string;
  storeId?: string;
  availableQuantity?: number;
  requestedQuantity?: number;
}

export class ApiError extends Error {
  public readonly status: number;
  public readonly errorCode: string;
  public readonly sku?: string;
  public readonly availableQuantity?: number;
  public readonly requestedQuantity?: number;

  constructor(status: number, payload: ProblemPayload, fallbackMessage: string) {
    super(payload.detail ?? payload.title ?? fallbackMessage);
    this.name = 'ApiError';
    this.status = status;
    this.errorCode = payload.errorCode ?? `HTTP_${status}`;
    this.sku = payload.sku;
    this.availableQuantity = payload.availableQuantity;
    this.requestedQuantity = payload.requestedQuantity;
  }
}

export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const url = `${API_BASE_URL}${path}`;
  const response = await fetch(url, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...(init?.headers ?? {}),
    },
  });

  if (!response.ok) {
    let payload: ProblemPayload = {};
    try {
      payload = (await response.json()) as ProblemPayload;
    } catch {
      payload = {};
    }
    throw new ApiError(
      response.status,
      payload,
      `Error ${response.status} al comunicarse con el servidor.`
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function formatCurrency(value: number): string {
  return new Intl.NumberFormat('es-MX', {
    style: 'currency',
    currency: 'MXN',
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(value);
}

export function formatDateTime(iso: string | null | undefined): string {
  if (!iso) return '—';
  return new Intl.DateTimeFormat('es-MX', {
    dateStyle: 'short',
    timeStyle: 'short',
  }).format(new Date(iso));
}

export function translatePaymentMethod(method: string): string {
  switch (method) {
    case 'Cash':
      return 'Efectivo';
    case 'Card':
      return 'Tarjeta';
    case 'Transfer':
      return 'Transferencia';
    case 'Mixed':
      return 'Pago Mixto';
    default:
      return method;
  }
}

export function translateMovementType(type: string): string {
  switch (type) {
    case 'InitialSeed':
      return 'Carga Inicial';
    case 'Restock':
      return 'Reabastecimiento';
    case 'SaleDeduction':
      return 'Venta POS';
    case 'SaleCancellationRestock':
      return 'Reintegro Cancelación';
    case 'Adjustment':
      return 'Ajuste Manual';
    default:
      return type;
  }
}

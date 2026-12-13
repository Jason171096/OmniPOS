import { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import {
  AlertTriangle,
  ArrowDownRight,
  ArrowUpRight,
  Ban,
  ClipboardList,
  Receipt,
  Share2,
} from 'lucide-react';
import {
  ApiError,
  formatCurrency,
  formatDateTime,
  translateMovementType,
  translatePaymentMethod,
} from '../api/client';
import { inventoryApi } from '../api/inventory';
import { salesApi } from '../api/sales';
import type { SaleDto, SaleStatus } from '../api/types';
import { Modal } from '../components/common/Modal';
import { useToast } from '../components/common/Toast';
import { useStore } from '../context/StoreContext';

export function KardexHistoryPage() {
  const { activeStore, activeStoreId, isLoadingStores, isT1, searchQuery } = useStore();
  const queryClient = useQueryClient();
  const { notify } = useToast();

  const [section, setSection] = useState<'sales' | 'ledger'>('sales');
  const [statusFilter, setStatusFilter] = useState<'ALL' | SaleStatus>('ALL');
  const [saleToCancel, setSaleToCancel] = useState<SaleDto | null>(null);
  const [cancelReason, setCancelReason] = useState('');

  const { data: sales = [], isLoading: isLoadingSales } = useQuery({
    queryKey: ['sales', activeStoreId, statusFilter, searchQuery],
    queryFn: () =>
      salesApi.list({
        storeId: activeStoreId!,
        status: statusFilter === 'ALL' ? undefined : statusFilter,
        search: searchQuery.trim() || undefined,
        limit: 100,
      }),
    enabled: !isLoadingStores && Boolean(activeStoreId),
  });

  const { data: ledger = [], isLoading: isLoadingLedger } = useQuery({
    queryKey: ['inventory-ledger', activeStoreId],
    queryFn: () => inventoryApi.ledger({ storeId: activeStoreId!, limit: 150 }),
    enabled: !isLoadingStores && Boolean(activeStoreId),
  });

  const filteredLedger = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    if (!q) return ledger;
    return ledger.filter(
      (entry) =>
        entry.productName.toLowerCase().includes(q) ||
        entry.sku.toLowerCase().includes(q) ||
        (entry.referenceFolio ?? '').toLowerCase().includes(q) ||
        (entry.notes ?? '').toLowerCase().includes(q) ||
        entry.createdBy.toLowerCase().includes(q)
    );
  }, [ledger, searchQuery]);

  const cancelMutation = useMutation({
    mutationFn: ({ id, reason }: { id: string; reason: string }) =>
      salesApi.cancel(id, { reason, cancelledBy: 'Operador Móvil' }),
    onSuccess: async (updated) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['sales'] }),
        queryClient.invalidateQueries({ queryKey: ['products'] }),
        queryClient.invalidateQueries({ queryKey: ['inventory'] }),
        queryClient.invalidateQueries({ queryKey: ['inventory-ledger'] }),
        queryClient.invalidateQueries({ queryKey: ['cash-register-current'] }),
      ]);
      notify({
        variant: 'warning',
        title: `Folio ${updated.folio} cancelado · Stock reintegrado`,
        message: `Las unidades regresaron al inventario de ${updated.storeName}.`,
      });
      setSaleToCancel(null);
      setCancelReason('');
    },
    onError: (err: unknown) => {
      notify({
        variant: 'error',
        title: 'No se pudo cancelar el movimiento',
        message: err instanceof ApiError ? err.message : 'Error inesperado',
      });
    },
  });

  const handleShare = async (sale: SaleDto) => {
    const itemsLines = sale.items
      .map((i) => `• ${i.quantity}x ${i.productName} (${formatCurrency(i.lineTotal)})`)
      .join('\n');

    const text = [
      `OmniPOS · ${sale.storeName}`,
      `Folio: ${sale.folio} (${sale.status === 'Completed' ? 'Completada' : 'Cancelada'})`,
      `Fecha: ${formatDateTime(sale.createdAt)}`,
      '',
      itemsLines,
      '',
      `Total: ${formatCurrency(sale.totalAmount)}`,
    ].join('\n');

    if (typeof navigator !== 'undefined' && typeof navigator.share === 'function') {
      try {
        await navigator.share({ title: `OmniPOS ${sale.folio}`, text });
        return;
      } catch (err) {
        if (err instanceof Error && err.name === 'AbortError') return;
      }
    }

    if (typeof navigator !== 'undefined' && navigator.clipboard) {
      try {
        await navigator.clipboard.writeText(text);
        notify({
          variant: 'info',
          title: 'Resumen copiado al portapapeles',
        });
      } catch {
        // sin acción adicional
      }
    }
  };

  if (!activeStore || !activeStoreId) return null;

  return (
    <div className="space-y-4">
      {/* Selector segmentado Ventas vs Kardex */}
      <div className="flex flex-col gap-3 rounded-2xl border border-slate-200 bg-white p-3.5 shadow-sm sm:flex-row sm:items-center sm:justify-between">
        <div className="grid grid-cols-2 rounded-xl border border-slate-200 bg-slate-100 p-1">
          <button
            type="button"
            onClick={() => setSection('sales')}
            className={`min-h-[42px] rounded-lg px-3 text-xs font-bold transition touch-manipulation sm:px-4 ${
              section === 'sales'
                ? isT1
                  ? 'bg-indigo-600 text-white shadow-sm'
                  : 'bg-emerald-600 text-white shadow-sm'
                : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Salidas / Ventas ({sales.length})
          </button>
          <button
            type="button"
            onClick={() => setSection('ledger')}
            className={`min-h-[42px] rounded-lg px-3 text-xs font-bold transition touch-manipulation sm:px-4 ${
              section === 'ledger'
                ? isT1
                  ? 'bg-indigo-600 text-white shadow-sm'
                  : 'bg-emerald-600 text-white shadow-sm'
                : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            Kardex ({filteredLedger.length})
          </button>
        </div>

        {section === 'sales' && (
          <div className="no-scrollbar flex gap-1.5 overflow-x-auto">
            {(
              [
                { id: 'ALL', label: 'Todas' },
                { id: 'Completed', label: 'Completadas' },
                { id: 'Cancelled', label: 'Canceladas' },
              ] as const
            ).map((opt) => (
              <button
                key={opt.id}
                type="button"
                onClick={() => setStatusFilter(opt.id)}
                className={`min-h-[38px] shrink-0 rounded-full px-3.5 text-xs font-bold transition touch-manipulation ${
                  statusFilter === opt.id
                    ? 'bg-slate-900 text-white'
                    : 'border border-slate-200 bg-slate-50 text-slate-600'
                }`}
              >
                {opt.label}
              </button>
            ))}
          </div>
        )}
      </div>

      {section === 'sales' ? (
        isLoadingSales ? (
          <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
            {Array.from({ length: 4 }).map((_, i) => (
              <div
                key={i}
                className="h-44 animate-pulse rounded-2xl border border-slate-200 bg-white p-4"
              />
            ))}
          </div>
        ) : sales.length === 0 ? (
          <div className="rounded-2xl border border-dashed border-slate-300 bg-white p-10 text-center">
            <Receipt className="mx-auto mb-2 h-9 w-9 text-slate-300" />
            <p className="text-sm font-bold text-slate-600">
              Sin ventas registradas en {activeStore.name}
            </p>
          </div>
        ) : (
          <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
            {sales.map((sale) => {
              const isCompleted = sale.status === 'Completed';
              return (
                <article
                  key={sale.id}
                  className="flex flex-col justify-between gap-3 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm"
                >
                  <div>
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <span className="font-mono text-sm font-extrabold text-slate-900">
                          {sale.folio}
                        </span>
                        <p className="text-[11px] text-slate-400">
                          {formatDateTime(sale.createdAt)} · {sale.cashierName}
                        </p>
                      </div>
                      <span
                        className={`rounded-full px-2.5 py-1 text-[11px] font-bold ${
                          isCompleted
                            ? 'bg-emerald-100 text-emerald-800'
                            : 'bg-rose-100 text-rose-700'
                        }`}
                      >
                        {isCompleted ? 'Completada' : 'Cancelada'}
                      </span>
                    </div>

                    <div className="mt-3 space-y-1 border-t border-slate-100 pt-2.5 text-xs text-slate-600">
                      {sale.items.map((item) => (
                        <div key={item.id} className="flex justify-between gap-2">
                          <span className="truncate">
                            {item.quantity}x {item.productName}
                          </span>
                          <span className="shrink-0 font-semibold text-slate-800">
                            {formatCurrency(item.lineTotal)}
                          </span>
                        </div>
                      ))}
                    </div>
                  </div>

                  <div className="space-y-3 border-t border-slate-100 pt-3">
                    <div className="flex items-center justify-between">
                      <span className="rounded-lg bg-slate-100 px-2.5 py-1 text-xs font-bold text-slate-700">
                        {translatePaymentMethod(sale.paymentMethod)}
                      </span>
                      <span
                        className={`text-lg font-extrabold ${
                          isCompleted ? 'text-slate-900' : 'text-slate-400 line-through'
                        }`}
                      >
                        {formatCurrency(sale.totalAmount)}
                      </span>
                    </div>

                    <div className="flex gap-2">
                      <button
                        type="button"
                        onClick={() => void handleShare(sale)}
                        className="flex min-h-12 flex-1 items-center justify-center gap-1.5 rounded-xl border border-slate-200 bg-slate-50 px-3 text-xs font-bold text-slate-700 transition hover:bg-slate-100 touch-manipulation"
                      >
                        <Share2 className="h-4 w-4" />
                        <span>Compartir</span>
                      </button>

                      {isCompleted && (
                        <button
                          type="button"
                          onClick={() => {
                            setSaleToCancel(sale);
                            setCancelReason('');
                          }}
                          className="flex min-h-12 flex-1 items-center justify-center gap-1.5 rounded-xl border border-rose-200 bg-rose-50 px-3 text-xs font-bold text-rose-700 transition hover:bg-rose-100 touch-manipulation"
                        >
                          <Ban className="h-4 w-4" />
                          <span>Cancelar</span>
                        </button>
                      )}
                    </div>
                  </div>
                </article>
              );
            })}
          </div>
        )
      ) : isLoadingLedger ? (
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
          {Array.from({ length: 6 }).map((_, i) => (
            <div
              key={i}
              className="h-36 animate-pulse rounded-2xl border border-slate-200 bg-white p-4"
            />
          ))}
        </div>
      ) : filteredLedger.length === 0 ? (
        <div className="rounded-2xl border border-dashed border-slate-300 bg-white p-10 text-center">
          <ClipboardList className="mx-auto mb-2 h-9 w-9 text-slate-300" />
          <p className="text-sm font-bold text-slate-600">
            Sin movimientos de Kardex en {activeStore.name}
          </p>
        </div>
      ) : (
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
          {filteredLedger.map((entry) => {
            const isPositive = entry.quantityDelta > 0;
            return (
              <article
                key={entry.id}
                className="flex flex-col justify-between gap-2.5 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm"
              >
                <div className="flex items-start justify-between gap-2">
                  <span
                    className={`rounded-full px-2.5 py-1 text-[11px] font-bold ${
                      entry.movementType === 'SaleCancellationRestock'
                        ? 'bg-indigo-100 text-indigo-800'
                        : isPositive
                          ? 'bg-emerald-100 text-emerald-800'
                          : 'bg-rose-100 text-rose-800'
                    }`}
                  >
                    {translateMovementType(entry.movementType)}
                  </span>

                  <span
                    className={`inline-flex items-center font-mono text-base font-extrabold ${
                      isPositive ? 'text-emerald-600' : 'text-rose-600'
                    }`}
                  >
                    {isPositive ? (
                      <ArrowUpRight className="h-4 w-4" />
                    ) : (
                      <ArrowDownRight className="h-4 w-4" />
                    )}
                    {isPositive ? `+${entry.quantityDelta}` : entry.quantityDelta}
                  </span>
                </div>

                <div>
                  <span className="font-mono text-[11px] font-bold text-slate-400">
                    {entry.sku}
                  </span>
                  <h3 className="text-sm font-bold text-slate-900">{entry.productName}</h3>
                </div>

                <div className="flex items-center justify-between rounded-xl bg-slate-50 px-3 py-2 text-xs">
                  <span className="font-medium text-slate-500">Saldo en sucursal:</span>
                  <span className="font-mono font-bold text-slate-800">
                    {entry.balanceBefore} →{' '}
                    <strong className="text-slate-950">{entry.balanceAfter} uds</strong>
                  </span>
                </div>

                <div className="flex flex-wrap items-center justify-between gap-1 text-[11px] text-slate-500">
                  <span className="truncate">
                    {entry.referenceFolio && (
                      <strong className="mr-1 font-mono text-slate-700">
                        [{entry.referenceFolio}]
                      </strong>
                    )}
                    {entry.notes ?? 'Sin notas'}
                  </span>
                  <span className="shrink-0 text-slate-400">
                    {formatDateTime(entry.createdAt)}
                  </span>
                </div>
              </article>
            );
          })}
        </div>
      )}

      {/* Modal Confirmación Cancelación y Reintegro de Stock */}
      <Modal
        open={Boolean(saleToCancel)}
        onClose={() => setSaleToCancel(null)}
        maxWidthClass="max-w-sm"
        zIndexClass="z-50"
        headerStyle="none"
      >
        {saleToCancel && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              cancelMutation.mutate({
                id: saleToCancel.id,
                reason: cancelReason.trim() || 'Devolución registrada en móvil',
              });
            }}
            className="space-y-4 p-6"
          >
            <div className="flex items-start gap-3">
              <div className="flex h-11 w-11 shrink-0 items-center justify-center rounded-full bg-rose-100 text-rose-600">
                <AlertTriangle className="h-6 w-6" />
              </div>
              <div>
                <h3 className="text-base font-bold text-slate-900">
                  Cancelar Folio {saleToCancel.folio}
                </h3>
                <p className="mt-1 text-xs text-slate-500">
                  Se anulará el movimiento por {formatCurrency(saleToCancel.totalAmount)} y las
                  unidades se reintegrarán al inventario de {saleToCancel.storeName}.
                </p>
              </div>
            </div>

            <div>
              <label className="mb-1 block text-xs font-bold text-slate-600">
                Motivo (opcional)
              </label>
              <input
                type="text"
                value={cancelReason}
                onChange={(e) => setCancelReason(e.target.value)}
                placeholder="Ej. Error de captura / devolución"
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3.5 py-2 text-base sm:text-xs"
              />
            </div>

            <div className="flex gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => setSaleToCancel(null)}
                className="min-h-12 flex-1 rounded-xl border border-slate-300 text-xs font-semibold text-slate-700 hover:bg-slate-50"
              >
                Volver
              </button>
              <button
                type="submit"
                disabled={cancelMutation.isPending}
                className="min-h-12 flex-1 rounded-xl bg-rose-600 text-xs font-bold text-white shadow-sm hover:bg-rose-700 disabled:opacity-50"
              >
                {cancelMutation.isPending ? 'Procesando...' : 'Confirmar Reintegro'}
              </button>
            </div>
          </form>
        )}
      </Modal>
    </div>
  );
}

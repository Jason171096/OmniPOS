import React, { useEffect, useMemo, useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle } from 'lucide-react';
import { ApiError, formatCurrency } from '../../api/client';
import { salesApi } from '../../api/sales';
import type { PaymentMethod, SaleDto, SinglePaymentMethod } from '../../api/types';
import type { CartItem } from '../../context/StoreContext';
import { Modal } from '../common/Modal';
import { useToast } from '../common/Toast';

interface CheckoutModalProps {
  open: boolean;
  onClose: () => void;
  storeId: string;
  storeName: string;
  isT1: boolean;
  defaultCashier: string;
  cart: CartItem[];
  onSaleCompleted: (sale: SaleDto) => void;
}

export const CheckoutModal: React.FC<CheckoutModalProps> = ({
  open,
  onClose,
  storeId,
  storeName,
  isT1,
  defaultCashier,
  cart,
  onSaleCompleted,
}) => {
  const queryClient = useQueryClient();
  const { notify } = useToast();

  const totalAmount = useMemo(
    () =>
      Number(cart.reduce((sum, item) => sum + item.product.salePrice * item.quantity, 0).toFixed(2)),
    [cart]
  );

  const [paymentMethod, setPaymentMethod] = useState<PaymentMethod>('Cash');
  const [cashReceived, setCashReceived] = useState<string>('');
  const [mixedCashAmount, setMixedCashAmount] = useState<string>('');
  const [mixedElectronicMethod, setMixedElectronicMethod] =
    useState<Exclude<SinglePaymentMethod, 'Cash'>>('Card');
  const [electronicReference, setElectronicReference] = useState<string>('');
  const [cashierName, setCashierName] = useState<string>(defaultCashier);
  const [conflictError, setConflictError] = useState<ApiError | null>(null);

  useEffect(() => {
    if (open) {
      setPaymentMethod('Cash');
      setCashReceived(totalAmount > 0 ? String(Math.ceil(totalAmount)) : '');
      setMixedCashAmount(totalAmount > 0 ? (totalAmount / 2).toFixed(2) : '');
      setMixedElectronicMethod('Card');
      setElectronicReference('');
      setCashierName(defaultCashier);
      setConflictError(null);
    }
  }, [open, totalAmount, defaultCashier]);

  const cashReceivedNum = Number.parseFloat(cashReceived) || 0;
  const cashChange = Math.max(0, Number((cashReceivedNum - totalAmount).toFixed(2)));

  const mixedCashNum = useMemo(() => {
    const raw = Number.parseFloat(mixedCashAmount) || 0;
    return Math.min(totalAmount, Math.max(0, Number(raw.toFixed(2))));
  }, [mixedCashAmount, totalAmount]);

  const mixedElectronicPart = Math.max(0, Number((totalAmount - mixedCashNum).toFixed(2)));

  const mutation = useMutation({
    mutationFn: salesApi.create,
    onSuccess: async (createdSale) => {
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['stores'] }),
        queryClient.invalidateQueries({ queryKey: ['products'] }),
        queryClient.invalidateQueries({ queryKey: ['inventory'] }),
        queryClient.invalidateQueries({ queryKey: ['inventory-ledger'] }),
        queryClient.invalidateQueries({ queryKey: ['sales'] }),
        queryClient.invalidateQueries({ queryKey: ['cash-register-current'] }),
      ]);
      notify({
        variant: 'success',
        title: 'Movimiento registrado · Inventario actualizado',
        message: `Folio ${createdSale.folio} · ${formatCurrency(createdSale.totalAmount)}`,
      });
      onSaleCompleted(createdSale);
    },
    onError: async (error: unknown) => {
      if (error instanceof ApiError) {
        setConflictError(error);
        if (error.status === 409) {
          await Promise.all([
            queryClient.invalidateQueries({ queryKey: ['products'] }),
            queryClient.invalidateQueries({ queryKey: ['inventory'] }),
          ]);
          notify({
            variant: 'error',
            title: 'Stock insuficiente / Conflicto (409)',
            message: error.message,
          });
        } else {
          notify({
            variant: 'error',
            title: 'No se pudo registrar la salida',
            message: error.message,
          });
        }
      } else {
        notify({
          variant: 'error',
          title: 'Error al registrar la operación',
          message: error instanceof Error ? error.message : 'Error inesperado',
        });
      }
    },
  });

  const handleConfirm = () => {
    setConflictError(null);
    if (cart.length === 0 || mutation.isPending) return;

    const items = cart.map((c) => ({
      productId: c.product.id,
      quantity: c.quantity,
    }));

    const resolvedCashier = cashierName.trim() || defaultCashier || 'Operador';

    if (paymentMethod === 'Cash') {
      if (cashReceivedNum < totalAmount - 0.01) {
        notify({
          variant: 'error',
          title: 'El monto recibido en efectivo es menor al total.',
        });
        return;
      }
      mutation.mutate({
        storeId,
        paymentMethod: 'Cash',
        items,
        payments: [
          {
            method: 'Cash',
            amount: totalAmount,
            tenderedAmount: Math.max(totalAmount, cashReceivedNum),
          },
        ],
        cashierName: resolvedCashier,
      });
      return;
    }

    if (paymentMethod === 'Card' || paymentMethod === 'Transfer') {
      mutation.mutate({
        storeId,
        paymentMethod,
        items,
        payments: [
          {
            method: paymentMethod,
            amount: totalAmount,
            tenderedAmount: totalAmount,
            reference: electronicReference.trim() || undefined,
          },
        ],
        cashierName: resolvedCashier,
      });
      return;
    }

    const rawMixedCash = Number.parseFloat(mixedCashAmount) || 0;
    if (rawMixedCash <= 0 || rawMixedCash >= totalAmount) {
      notify({
        variant: 'warning',
        title: 'En pago mixto, el efectivo debe ser mayor a $0 y menor al total.',
      });
      return;
    }

    mutation.mutate({
      storeId,
      paymentMethod: 'Mixed',
      items,
      payments: [
        {
          method: 'Cash',
          amount: rawMixedCash,
          tenderedAmount: rawMixedCash,
        },
        {
          method: mixedElectronicMethod,
          amount: Number((totalAmount - rawMixedCash).toFixed(2)),
          tenderedAmount: Number((totalAmount - rawMixedCash).toFixed(2)),
          reference: electronicReference.trim() || undefined,
        },
      ],
      cashierName: resolvedCashier,
    });
  };

  return (
    <Modal
      open={open}
      onClose={onClose}
      title="Confirmar Salida / Cobro"
      subtitle={`${storeName} · ${cart.length} partida(s)`}
      maxWidthClass="max-w-md"
    >
      <div className="space-y-4 p-5">
        {conflictError && (
          <div className="rounded-xl border border-rose-300 bg-rose-50 p-3.5 text-rose-900">
            <div className="flex items-start gap-2.5">
              <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0 text-rose-600" />
              <div className="text-xs">
                <p className="font-bold">
                  {conflictError.status === 409
                    ? 'Stock insuficiente / Concurrencia (HTTP 409)'
                    : 'No se pudo completar el registro'}
                </p>
                <p className="mt-1">{conflictError.message}</p>
                {conflictError.sku && (
                  <p className="mt-1 font-mono font-bold text-rose-800">
                    SKU: {conflictError.sku}
                    {typeof conflictError.availableQuantity === 'number'
                      ? ` · Disponible actual: ${conflictError.availableQuantity} uds`
                      : ''}
                  </p>
                )}
              </div>
            </div>
          </div>
        )}

        <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 text-center">
          <span className="text-xs font-bold uppercase tracking-wider text-slate-400">
            Total de Operación
          </span>
          <p className="mt-1 text-3xl font-extrabold text-slate-900">
            {formatCurrency(totalAmount)}
          </p>
        </div>

        {/* Selector de Método de Pago */}
        <div>
          <label className="mb-2 block text-xs font-bold uppercase text-slate-600">
            Forma de Pago
          </label>
          <div className="grid grid-cols-2 gap-2">
            {(
              [
                { id: 'Cash', label: 'Efectivo' },
                { id: 'Card', label: 'Tarjeta' },
                { id: 'Transfer', label: 'Transferencia' },
                { id: 'Mixed', label: 'Pago Mixto' },
              ] as const
            ).map((opt) => {
              const active = paymentMethod === opt.id;
              return (
                <button
                  key={opt.id}
                  type="button"
                  onClick={() => setPaymentMethod(opt.id)}
                  className={
                    active
                      ? `min-h-12 rounded-xl border-2 px-3 text-xs font-bold transition touch-manipulation ${
                          isT1
                            ? 'border-indigo-600 bg-indigo-50 text-indigo-700'
                            : 'border-emerald-600 bg-emerald-50 text-emerald-700'
                        }`
                      : 'min-h-12 rounded-xl border border-slate-200 bg-white px-3 text-xs font-bold text-slate-600 transition hover:bg-slate-50 touch-manipulation'
                  }
                >
                  {opt.label}
                </button>
              );
            })}
          </div>
        </div>

        {paymentMethod === 'Cash' && (
          <div className="space-y-3">
            <div>
              <label className="mb-1 block text-xs font-semibold text-slate-700">
                Monto Recibido en Efectivo ($)
              </label>
              <input
                type="number"
                inputMode="decimal"
                step="0.5"
                min="0"
                value={cashReceived}
                onChange={(e) => setCashReceived(e.target.value)}
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3.5 py-2 text-lg font-bold focus:outline-none focus:ring-2 focus:ring-indigo-500"
              />
            </div>
            <div
              className={`flex items-center justify-between rounded-xl border p-3 ${
                cashReceivedNum < totalAmount - 0.01
                  ? 'border-rose-200 bg-rose-50'
                  : 'border-emerald-200 bg-emerald-50'
              }`}
            >
              <span
                className={`text-xs font-bold ${
                  cashReceivedNum < totalAmount - 0.01 ? 'text-rose-800' : 'text-emerald-800'
                }`}
              >
                {cashReceivedNum < totalAmount - 0.01 ? 'Falta cubrir:' : 'Cambio:'}
              </span>
              <span
                className={`text-lg font-extrabold ${
                  cashReceivedNum < totalAmount - 0.01 ? 'text-rose-700' : 'text-emerald-700'
                }`}
              >
                {cashReceivedNum < totalAmount - 0.01
                  ? formatCurrency(totalAmount - cashReceivedNum)
                  : formatCurrency(cashChange)}
              </span>
            </div>
          </div>
        )}

        {paymentMethod === 'Mixed' && (
          <div className="space-y-3">
            <div>
              <label className="mb-1 block text-xs font-semibold text-slate-700">
                Parte en Efectivo ($)
              </label>
              <input
                type="number"
                inputMode="decimal"
                min="0"
                step="0.5"
                value={mixedCashAmount}
                onChange={(e) => setMixedCashAmount(e.target.value)}
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3.5 py-2 text-base font-bold focus:outline-none focus:ring-2 focus:ring-indigo-500"
              />
            </div>
            <div className="flex items-center justify-between rounded-xl border border-indigo-200 bg-indigo-50 p-3">
              <div className="flex items-center gap-2">
                <span className="text-xs font-bold text-indigo-800">Restante en</span>
                <select
                  value={mixedElectronicMethod}
                  onChange={(e) =>
                    setMixedElectronicMethod(e.target.value as Exclude<SinglePaymentMethod, 'Cash'>)
                  }
                  className="rounded-lg border border-indigo-200 bg-white px-2 py-1 text-xs font-bold text-indigo-700"
                >
                  <option value="Card">Tarjeta</option>
                  <option value="Transfer">Transferencia</option>
                </select>
              </div>
              <span className="text-base font-extrabold text-indigo-700">
                {formatCurrency(mixedElectronicPart)}
              </span>
            </div>
            <input
              type="text"
              value={electronicReference}
              onChange={(e) => setElectronicReference(e.target.value)}
              placeholder="Referencia electrónica (opcional)"
              className="min-h-11 w-full rounded-xl border border-slate-200 px-3 py-2 text-base sm:text-xs"
            />
          </div>
        )}

        {(paymentMethod === 'Card' || paymentMethod === 'Transfer') && (
          <div className="space-y-2.5">
            <div className="rounded-xl border border-sky-200 bg-sky-50 p-3 text-xs text-sky-800">
              Se registrará el cobro exacto por{' '}
              {paymentMethod === 'Card' ? 'tarjeta bancaria' : 'transferencia electrónica'}.
            </div>
            <input
              type="text"
              value={electronicReference}
              onChange={(e) => setElectronicReference(e.target.value)}
              placeholder={
                paymentMethod === 'Card'
                  ? 'Referencia / Terminación (opcional)'
                  : 'Referencia SPEI (opcional)'
              }
              className="min-h-11 w-full rounded-xl border border-slate-200 px-3 py-2 text-base sm:text-xs"
            />
          </div>
        )}

        <div>
          <label className="mb-1 block text-[11px] font-bold uppercase text-slate-400">
            Responsable
          </label>
          <input
            type="text"
            value={cashierName}
            onChange={(e) => setCashierName(e.target.value)}
            className="min-h-11 w-full rounded-xl border border-slate-200 px-3 py-2 text-base font-semibold text-slate-700 sm:text-xs"
          />
        </div>

        <div className="flex gap-2.5 pt-2">
          <button
            type="button"
            onClick={onClose}
            className="min-h-12 flex-1 rounded-xl border border-slate-300 text-sm font-semibold text-slate-700 transition hover:bg-slate-50"
          >
            Cancelar
          </button>
          <button
            type="button"
            disabled={mutation.isPending || cart.length === 0}
            onClick={handleConfirm}
            className="min-h-12 flex-1 rounded-xl bg-emerald-600 text-sm font-bold text-white shadow-md transition hover:bg-emerald-700 disabled:opacity-50"
          >
            {mutation.isPending ? 'Registrando...' : 'Confirmar Salida'}
          </button>
        </div>
      </div>
    </Modal>
  );
};

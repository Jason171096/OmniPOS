import React from 'react';
import { PackagePlus, SlidersHorizontal } from 'lucide-react';
import { formatCurrency } from '../../api/client';
import type { StoreInventoryDto } from '../../api/types';

interface StockCardProps {
  item: StoreInventoryDto;
  isT1: boolean;
  onRestock: (item: StoreInventoryDto) => void;
  onAdjust: (item: StoreInventoryDto) => void;
}

export const StockCard: React.FC<StockCardProps> = ({
  item,
  isT1,
  onRestock,
  onAdjust,
}) => {
  const isOut = item.quantityOnHand <= 0;
  const isLow = !isOut && item.isLowStock;

  const badge = isOut
    ? { label: 'Agotado', classes: 'bg-rose-100 text-rose-700' }
    : isLow
      ? { label: 'Stock bajo', classes: 'bg-amber-100 text-amber-800' }
      : { label: 'Disponible', classes: 'bg-emerald-100 text-emerald-700' };

  return (
    <article className="flex flex-col justify-between gap-3.5 rounded-2xl border border-slate-200 bg-white p-4 shadow-sm transition active:scale-[0.99]">
      {/* Cabecera: SKU, categoría y badge de estado */}
      <div>
        <div className="mb-2 flex items-center justify-between gap-2">
          <div className="flex min-w-0 items-center gap-2">
            <span className="font-mono text-xs font-bold text-slate-400">{item.sku}</span>
            <span className="truncate rounded-md bg-slate-100 px-2 py-0.5 text-[11px] font-semibold text-slate-600">
              {item.category}
            </span>
          </div>
          <span className={`shrink-0 rounded-full px-2.5 py-1 text-xs font-bold ${badge.classes}`}>
            {badge.label}
          </span>
        </div>

        <h3 className="line-clamp-2 text-base font-bold leading-snug text-slate-900">
          {item.productName}
        </h3>
      </div>

      {/* Precio y existencia actual */}
      <div className="flex items-end justify-between border-t border-slate-100 pt-3">
        <div>
          <span className="block text-[11px] font-medium text-slate-400">
            Costo: {formatCurrency(item.costPrice)}
          </span>
          <span className="text-lg font-extrabold text-slate-900">
            {formatCurrency(item.salePrice)}
          </span>
        </div>

        <div className="text-right">
          <span className="block text-[11px] font-semibold uppercase tracking-wider text-slate-400">
            Existencia
          </span>
          <div className="flex items-baseline justify-end gap-1">
            <span
              className={`text-2xl font-extrabold ${
                isOut ? 'text-rose-600' : isLow ? 'text-amber-700' : 'text-slate-900'
              }`}
            >
              {item.quantityOnHand}
            </span>
            <span className="text-xs font-bold text-slate-500">uds</span>
          </div>
        </div>
      </div>

      {/* Botones táctiles >= 48px (min-h-12) */}
      <div className="grid grid-cols-2 gap-2.5">
        <button
          type="button"
          onClick={() => onRestock(item)}
          className={`flex min-h-12 items-center justify-center gap-1.5 rounded-xl px-3 text-xs font-bold text-white shadow-sm transition touch-manipulation sm:text-sm ${
            isT1
              ? 'bg-indigo-600 hover:bg-indigo-700 active:bg-indigo-800'
              : 'bg-emerald-600 hover:bg-emerald-700 active:bg-emerald-800'
          }`}
        >
          <PackagePlus className="h-4 w-4 shrink-0" />
          <span>Reabastecer (+)</span>
        </button>

        <button
          type="button"
          onClick={() => onAdjust(item)}
          className="flex min-h-12 items-center justify-center gap-1.5 rounded-xl border border-slate-200 bg-slate-50 px-3 text-xs font-bold text-slate-700 transition hover:bg-slate-100 active:bg-slate-200 touch-manipulation sm:text-sm"
        >
          <SlidersHorizontal className="h-4 w-4 shrink-0" />
          <span>Ajustar stock</span>
        </button>
      </div>
    </article>
  );
};

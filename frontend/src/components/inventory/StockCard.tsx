import React from 'react';
import { PackagePlus, Pencil, SlidersHorizontal, Trash2 } from 'lucide-react';
import type { StoreInventoryDto } from '../../api/types';
import { PRODUCT_CARD_TOKENS, ProductCard, type StockTone } from '../common/ProductCard';

interface StockCardProps {
  item: StoreInventoryDto;
  isT1: boolean;
  onRestock: (item: StoreInventoryDto) => void;
  onAdjust: (item: StoreInventoryDto) => void;
  onEdit: (item: StoreInventoryDto) => void;
  onDelete: (item: StoreInventoryDto) => void;
}

export const StockCard: React.FC<StockCardProps> = ({
  item,
  isT1,
  onRestock,
  onAdjust,
  onEdit,
  onDelete,
}) => {
  const isOut = item.quantityOnHand <= 0;
  const isLow = !isOut && item.isLowStock;
  const stockTone: StockTone = isOut ? 'out' : isLow ? 'low' : 'ok';

  const badge = isOut
    ? { label: 'Agotado', classes: 'bg-rose-100 text-rose-700' }
    : isLow
      ? { label: 'Stock bajo', classes: 'bg-amber-100 text-amber-800' }
      : { label: 'Disponible', classes: 'bg-emerald-100 text-emerald-700' };

  return (
    <ProductCard
      sku={item.sku}
      category={item.category}
      name={item.productName}
      costPrice={item.costPrice}
      salePrice={item.salePrice}
      quantityOnHand={item.quantityOnHand}
      stockTone={stockTone}
      interactiveScale
      statusBadge={
        <span className={`${PRODUCT_CARD_TOKENS.statusBadge} ${badge.classes}`}>
          {badge.label}
        </span>
      }
      actions={
        <div className="space-y-2">
          <div className="grid grid-cols-2 gap-2.5">
            <button
              type="button"
              onClick={() => onRestock(item)}
              className={`flex h-12 items-center justify-center gap-1.5 rounded-xl px-3 text-xs font-semibold text-white shadow-sm transition-colors touch-manipulation sm:text-sm ${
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
              className="flex h-12 items-center justify-center gap-1.5 rounded-xl border border-slate-200 bg-slate-50 px-3 text-xs font-semibold text-slate-700 transition-colors hover:bg-slate-100 active:bg-slate-200 touch-manipulation sm:text-sm"
            >
              <SlidersHorizontal className="h-4 w-4 shrink-0" />
              <span>Ajustar stock</span>
            </button>
          </div>

          <div className="grid grid-cols-2 gap-2.5 border-t border-slate-100 pt-2">
            <button
              type="button"
              onClick={() => onEdit(item)}
              aria-label={`Editar ${item.productName}`}
              className="flex h-12 items-center justify-center gap-1.5 rounded-xl border border-slate-100 bg-slate-50/70 px-3 text-xs font-semibold text-slate-600 transition-colors hover:border-slate-200 hover:bg-slate-100 hover:text-slate-900 active:bg-slate-200 touch-manipulation"
            >
              <Pencil className="h-3.5 w-3.5 shrink-0" />
              <span>Editar</span>
            </button>

            <button
              type="button"
              onClick={() => onDelete(item)}
              aria-label={`Eliminar ${item.productName}`}
              className="flex h-12 items-center justify-center gap-1.5 rounded-xl border border-slate-100 bg-slate-50/70 px-3 text-xs font-semibold text-slate-500 transition-colors hover:border-rose-200 hover:bg-rose-50 hover:text-rose-700 active:bg-rose-100 touch-manipulation"
            >
              <Trash2 className="h-3.5 w-3.5 shrink-0" />
              <span>Eliminar</span>
            </button>
          </div>
        </div>
      }
    />
  );
};

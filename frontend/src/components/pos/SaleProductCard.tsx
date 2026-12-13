import React from 'react';
import { Minus, Plus } from 'lucide-react';
import type { ProductDto } from '../../api/types';
import { PRODUCT_CARD_TOKENS, ProductCard, type StockTone } from '../common/ProductCard';

interface SaleProductCardProps {
  product: ProductDto;
  inCartQty: number;
  isT1: boolean;
  onAdd: (product: ProductDto) => void;
  onStepQty: (product: ProductDto, currentQty: number, delta: number) => void;
}

export const SaleProductCard: React.FC<SaleProductCardProps> = ({
  product,
  inCartQty,
  isT1,
  onAdd,
  onStepQty,
}) => {
  const stock = product.stockOnHand ?? 0;
  const reorder = product.reorderPoint ?? 5;
  const remaining = stock - inCartQty;
  const outOfStock = remaining <= 0;

  const isOut = stock <= 0;
  const isLow = !isOut && stock <= reorder;
  const stockTone: StockTone = isOut ? 'out' : isLow ? 'low' : 'ok';

  const badge = isOut
    ? { label: 'Agotado', classes: 'bg-rose-100 text-rose-700' }
    : isLow
      ? { label: `Stock bajo: ${stock}`, classes: 'bg-amber-100 text-amber-800' }
      : { label: `Disp: ${stock}`, classes: 'bg-slate-100 text-slate-700' };

  return (
    <ProductCard
      sku={product.sku}
      category={product.category}
      name={product.name}
      costPrice={product.costPrice}
      salePrice={product.salePrice}
      quantityOnHand={stock}
      stockTone={stockTone}
      muted={isOut}
      statusBadge={
        <span className={`${PRODUCT_CARD_TOKENS.statusBadge} ${badge.classes}`}>
          {badge.label}
        </span>
      }
      actions={
        inCartQty > 0 ? (
          <div className="flex h-12 w-full items-center justify-between gap-2 rounded-xl border border-slate-200 bg-slate-50 px-1.5">
            <button
              type="button"
              onClick={() => onStepQty(product, inCartQty, -1)}
              className="flex h-9 w-11 items-center justify-center rounded-lg bg-white text-slate-700 shadow-sm transition hover:bg-slate-100 active:bg-slate-200 touch-manipulation"
              aria-label="Restar unidad"
            >
              <Minus className="h-4 w-4" />
            </button>
            <span className="text-sm font-bold text-slate-900">
              {inCartQty} en carrito
            </span>
            <button
              type="button"
              disabled={outOfStock}
              onClick={() => onStepQty(product, inCartQty, 1)}
              className={`flex h-9 w-11 items-center justify-center rounded-lg text-white shadow-sm transition disabled:cursor-not-allowed disabled:bg-slate-200 disabled:text-slate-400 touch-manipulation ${
                isT1
                  ? 'bg-indigo-600 hover:bg-indigo-700 active:bg-indigo-800'
                  : 'bg-emerald-600 hover:bg-emerald-700 active:bg-emerald-800'
              }`}
              aria-label="Sumar unidad"
            >
              <Plus className="h-4 w-4" />
            </button>
          </div>
        ) : (
          <button
            type="button"
            disabled={outOfStock}
            onClick={() => onAdd(product)}
            className={`flex h-12 w-full items-center justify-center gap-2 rounded-xl font-semibold transition-colors touch-manipulation ${
              outOfStock
                ? 'cursor-not-allowed bg-slate-100 text-slate-400'
                : isT1
                  ? 'bg-indigo-600 text-white shadow-sm hover:bg-indigo-700 active:bg-indigo-800'
                  : 'bg-emerald-600 text-white shadow-sm hover:bg-emerald-700 active:bg-emerald-800'
            }`}
          >
            <Plus className="h-4 w-4 shrink-0" />
            <span>{isOut ? 'Agotado' : 'Agregar al carrito'}</span>
          </button>
        )
      }
    />
  );
};

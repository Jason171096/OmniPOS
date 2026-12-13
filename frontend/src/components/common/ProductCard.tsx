import React from 'react';
import { formatCurrency } from '../../api/client';

export const PRODUCT_CARD_TOKENS = {
  container:
    'flex flex-col justify-between gap-3.5 rounded-2xl border border-slate-100 bg-white p-5 shadow-sm transition',
  sku: 'shrink-0 font-sans text-xs font-semibold text-slate-400',
  categoryBadge:
    'truncate rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-medium text-slate-600',
  statusBadge: 'shrink-0 rounded-full px-2.5 py-1 text-xs font-semibold',
  title: 'mt-2.5 mb-3 block line-clamp-2 text-lg font-bold leading-snug tracking-tight text-slate-900',
  costLabel: 'block text-xs font-medium text-slate-400',
  price: 'text-2xl font-extrabold tracking-tight text-slate-900',
  stockLabel: 'block text-[10px] font-bold uppercase tracking-wider text-slate-400',
  stockCount: 'text-xl font-extrabold',
  stockUnit: 'text-xs font-medium text-slate-500',
  categoryChipBase:
    'min-h-[44px] shrink-0 rounded-full px-5 py-2.5 text-sm transition touch-manipulation',
  categoryChipInactive:
    'border border-slate-200 bg-white font-medium text-slate-600 hover:bg-slate-50',
} as const;

export function getCategoryChipClassName(active: boolean, isT1: boolean): string {
  if (!active) {
    return `${PRODUCT_CARD_TOKENS.categoryChipBase} ${PRODUCT_CARD_TOKENS.categoryChipInactive}`;
  }
  const activeTone = isT1 ? 'bg-indigo-600 text-white shadow-sm' : 'bg-emerald-600 text-white shadow-sm';
  return `${PRODUCT_CARD_TOKENS.categoryChipBase} font-semibold ${activeTone}`;
}

export type StockTone = 'out' | 'low' | 'ok';

interface ProductCardProps {
  sku: string;
  category: string;
  name: string;
  costPrice: number;
  salePrice: number;
  quantityOnHand: number;
  stockTone: StockTone;
  statusBadge: React.ReactNode;
  actions: React.ReactNode;
  muted?: boolean;
  interactiveScale?: boolean;
}

const STOCK_TONE_CLASSES: Record<StockTone, string> = {
  out: 'text-rose-600',
  low: 'text-amber-700',
  ok: 'text-slate-800',
};

/**
 * Tarjeta base compartida entre Inventario y Salidas/Ventas para garantizar
 * la misma jerarquía tipográfica, espaciado y estructura visual.
 */
export const ProductCard: React.FC<ProductCardProps> = ({
  sku,
  category,
  name,
  costPrice,
  salePrice,
  quantityOnHand,
  stockTone,
  statusBadge,
  actions,
  muted = false,
  interactiveScale = false,
}) => {
  return (
    <article
      className={`${PRODUCT_CARD_TOKENS.container} ${
        interactiveScale ? 'active:scale-[0.99]' : ''
      } ${muted ? 'opacity-65' : ''}`}
    >
      {/* Cabecera: SKU, categoría, badge de estado y título */}
      <div>
        <div className="flex items-center justify-between gap-2">
          <div className="flex min-w-0 items-center gap-2">
            <span className={PRODUCT_CARD_TOKENS.sku}>{sku}</span>
            <span className={PRODUCT_CARD_TOKENS.categoryBadge}>{category}</span>
          </div>
          {statusBadge}
        </div>

        <h3 className={PRODUCT_CARD_TOKENS.title}>{name}</h3>
      </div>

      {/* Costo, precio de venta y existencia actual */}
      <div className="flex items-end justify-between gap-2 border-t border-slate-100 pt-3">
        <div className="min-w-0">
          <span className={PRODUCT_CARD_TOKENS.costLabel}>
            Costo: {formatCurrency(costPrice)}
          </span>
          <span className={PRODUCT_CARD_TOKENS.price}>{formatCurrency(salePrice)}</span>
        </div>

        <div className="shrink-0 text-right">
          <span className={PRODUCT_CARD_TOKENS.stockLabel}>Existencia</span>
          <div className="flex items-baseline justify-end gap-1">
            <span className={`${PRODUCT_CARD_TOKENS.stockCount} ${STOCK_TONE_CLASSES[stockTone]}`}>
              {quantityOnHand}
            </span>
            <span className={PRODUCT_CARD_TOKENS.stockUnit}>uds</span>
          </div>
        </div>
      </div>

      {/* Fila de acciones táctiles (>= 48px) */}
      <div>{actions}</div>
    </article>
  );
};

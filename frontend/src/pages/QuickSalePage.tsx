import { useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  CheckCircle2,
  ChevronDown,
  ChevronUp,
  Minus,
  Plus,
  Share2,
  ShoppingBag,
  Trash2,
  X,
} from 'lucide-react';
import { formatCurrency, formatDateTime, translatePaymentMethod } from '../api/client';
import { productsApi } from '../api/products';
import type { ProductDto, SaleDto } from '../api/types';
import { useToast } from '../components/common/Toast';
import { CheckoutModal } from '../components/pos/CheckoutModal';
import { useStore } from '../context/StoreContext';

export function QuickSalePage() {
  const {
    activeStore,
    activeStoreId,
    isLoadingStores,
    isT1,
    searchQuery,
    cart,
    addToCart,
    updateCartQuantity,
    removeFromCart,
    clearCart,
  } = useStore();
  const { notify } = useToast();

  const [selectedCategory, setSelectedCategory] = useState<string>('ALL');
  const [sheetExpanded, setSheetExpanded] = useState<boolean>(false);
  const [checkoutOpen, setCheckoutOpen] = useState<boolean>(false);
  const [lastCompletedSale, setLastCompletedSale] = useState<SaleDto | null>(null);

  const { data: products = [], isLoading } = useQuery({
    queryKey: ['products', activeStoreId],
    queryFn: () => productsApi.list({ storeId: activeStoreId! }),
    enabled: !isLoadingStores && Boolean(activeStoreId),
  });

  const categories = useMemo(() => {
    const unique = Array.from(new Set(products.map((p) => p.category))).sort();
    return ['ALL', ...unique];
  }, [products]);

  const filteredProducts = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    return products.filter((p) => {
      if (selectedCategory !== 'ALL' && p.category !== selectedCategory) return false;
      if (!q) return true;
      return (
        p.name.toLowerCase().includes(q) ||
        p.sku.toLowerCase().includes(q) ||
        p.category.toLowerCase().includes(q)
      );
    });
  }, [products, selectedCategory, searchQuery]);

  const cartStats = useMemo(() => {
    const units = cart.reduce((sum, item) => sum + item.quantity, 0);
    const total = cart.reduce((sum, item) => sum + item.product.salePrice * item.quantity, 0);
    return { units, total };
  }, [cart]);

  const handleAdd = (product: ProductDto) => {
    const stock = product.stockOnHand ?? 0;
    const inCart = cart.find((c) => c.product.id === product.id)?.quantity ?? 0;
    if (inCart + 1 > stock) {
      notify({
        variant: 'warning',
        title: `Stock insuficiente en ${activeStore?.name ?? 'sucursal'} (máx. ${stock} uds).`,
      });
      return;
    }
    addToCart(product, 1);
  };

  const handleStepQty = (product: ProductDto, currentQty: number, delta: number) => {
    const live = products.find((p) => p.id === product.id) ?? product;
    const available = live.stockOnHand ?? 0;
    const nextQty = currentQty + delta;
    if (delta > 0 && nextQty > available) {
      notify({
        variant: 'warning',
        title: `Máximo ${available} uds disponibles en ${activeStore?.name ?? 'sucursal'}.`,
      });
      return;
    }
    updateCartQuantity(product.id, nextQty);
  };

  const handleShareSale = async (sale: SaleDto) => {
    const itemsLines = sale.items
      .map((i) => `• ${i.quantity}x ${i.productName} (${formatCurrency(i.lineTotal)})`)
      .join('\n');

    const text = [
      `OmniPOS · ${sale.storeName}`,
      `Folio: ${sale.folio}`,
      `Fecha: ${formatDateTime(sale.createdAt)}`,
      `Pago: ${translatePaymentMethod(sale.paymentMethod)}`,
      '',
      itemsLines,
      '',
      `Total: ${formatCurrency(sale.totalAmount)}`,
    ].join('\n');

    if (typeof navigator !== 'undefined' && typeof navigator.share === 'function') {
      try {
        await navigator.share({
          title: `Resumen OmniPOS ${sale.folio}`,
          text,
        });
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
          message: `Folio ${sale.folio} listo para pegar y compartir.`,
        });
        return;
      } catch {
        // continúa al aviso estándar
      }
    }

    notify({
      variant: 'info',
      title: 'Compartir no disponible en este navegador',
    });
  };

  if (!activeStore || !activeStoreId) return null;

  const defaultOperator = isT1 ? 'Ana Martínez' : 'Carlos Mendoza';
  const nextFolio = `${activeStore.folioPrefix}${String(activeStore.nextFolioNumber).padStart(6, '0')}`;

  return (
    <div className={`space-y-4 ${cart.length > 0 ? 'pb-24 md:pb-0' : ''}`}>
      {/* Banner post-operación con Web Share API (sin impresora ni ticket térmico) */}
      {lastCompletedSale && (
        <div className="flex flex-col gap-3 rounded-2xl border border-emerald-200 bg-emerald-50 p-4 shadow-sm sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-start gap-3">
            <CheckCircle2 className="mt-0.5 h-5 w-5 shrink-0 text-emerald-600" />
            <div>
              <p className="text-sm font-bold text-emerald-950">
                Salida registrada · Folio {lastCompletedSale.folio}
              </p>
              <p className="text-xs text-emerald-800">
                {lastCompletedSale.storeName} · {formatCurrency(lastCompletedSale.totalAmount)} (
                {translatePaymentMethod(lastCompletedSale.paymentMethod)})
              </p>
            </div>
          </div>

          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={() => void handleShareSale(lastCompletedSale)}
              className="inline-flex min-h-12 flex-1 items-center justify-center gap-2 rounded-xl bg-emerald-600 px-4 py-2 text-xs font-bold text-white shadow-sm transition hover:bg-emerald-700 touch-manipulation sm:flex-initial"
            >
              <Share2 className="h-4 w-4" />
              <span>Compartir resumen</span>
            </button>
            <button
              type="button"
              onClick={() => setLastCompletedSale(null)}
              className="flex h-12 w-12 items-center justify-center rounded-xl border border-emerald-200 bg-white text-emerald-700 hover:bg-emerald-100"
              aria-label="Cerrar resumen"
            >
              <X className="h-4 w-4" />
            </button>
          </div>
        </div>
      )}

      {/* Vista dividida en tablet (md:grid-cols-12) y columna única en móvil */}
      <div className="grid grid-cols-1 gap-5 md:grid-cols-12 md:items-start">
        {/* Catálogo de productos */}
        <section className="space-y-3 md:col-span-7 lg:col-span-8">
          {/* Chips horizontales de categorías */}
          <div className="no-scrollbar -mx-3.5 flex gap-2 overflow-x-auto px-3.5 pb-1 sm:mx-0 sm:px-0">
            {categories.map((cat) => {
              const active = selectedCategory === cat;
              return (
                <button
                  key={cat}
                  type="button"
                  onClick={() => setSelectedCategory(cat)}
                  className={`min-h-[40px] shrink-0 rounded-full px-4 py-2 text-xs font-bold transition touch-manipulation ${
                    active
                      ? isT1
                        ? 'bg-indigo-600 text-white shadow-sm'
                        : 'bg-emerald-600 text-white shadow-sm'
                      : 'border border-slate-200 bg-white text-slate-600 hover:bg-slate-100'
                  }`}
                >
                  {cat === 'ALL' ? 'Todas' : cat}
                </button>
              );
            })}
          </div>

          {isLoading ? (
            <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
              {Array.from({ length: 6 }).map((_, idx) => (
                <div
                  key={idx}
                  className="h-36 animate-pulse rounded-2xl border border-slate-200 bg-white p-4"
                />
              ))}
            </div>
          ) : filteredProducts.length === 0 ? (
            <div className="rounded-2xl border border-dashed border-slate-300 bg-white p-10 text-center">
              <ShoppingBag className="mx-auto mb-2 h-9 w-9 text-slate-300" />
              <p className="text-sm font-semibold text-slate-500">
                No se encontraron productos disponibles.
              </p>
            </div>
          ) : (
            <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3">
              {filteredProducts.map((product) => {
                const stock = product.stockOnHand ?? 0;
                const reorder = product.reorderPoint ?? 5;
                const inCartQty = cart.find((c) => c.product.id === product.id)?.quantity ?? 0;
                const remaining = stock - inCartQty;
                const outOfStock = remaining <= 0;

                const stockBadge =
                  stock <= 0 ? (
                    <span className="rounded-full bg-rose-100 px-2.5 py-0.5 text-[11px] font-bold text-rose-700">
                      Agotado
                    </span>
                  ) : stock <= reorder ? (
                    <span className="rounded-full bg-amber-100 px-2.5 py-0.5 text-[11px] font-bold text-amber-800">
                      Stock bajo: {stock}
                    </span>
                  ) : (
                    <span className="rounded-full bg-slate-100 px-2.5 py-0.5 text-[11px] font-bold text-slate-700">
                      Disp: {stock}
                    </span>
                  );

                return (
                  <div
                    key={product.id}
                    className={`flex flex-col justify-between gap-3 rounded-2xl border bg-white p-4 shadow-sm transition ${
                      stock <= 0 ? 'border-slate-200 opacity-65' : 'border-slate-200'
                    }`}
                  >
                    <div>
                      <div className="mb-1.5 flex items-center justify-between gap-2">
                        <span className="font-mono text-[11px] font-bold text-slate-400">
                          {product.sku}
                        </span>
                        {stockBadge}
                      </div>
                      <h3 className="line-clamp-2 text-sm font-bold leading-snug text-slate-900">
                        {product.name}
                      </h3>
                      <span className="mt-0.5 inline-block text-[11px] text-slate-400">
                        {product.category}
                      </span>
                    </div>

                    <div className="flex items-center justify-between gap-2 border-t border-slate-100 pt-3">
                      <span className="text-base font-extrabold text-slate-900">
                        {formatCurrency(product.salePrice)}
                      </span>

                      {inCartQty > 0 ? (
                        <div className="flex items-center gap-1 rounded-xl border border-slate-200 bg-slate-50 p-1">
                          <button
                            type="button"
                            onClick={() => handleStepQty(product, inCartQty, -1)}
                            className="flex h-10 w-10 items-center justify-center rounded-lg bg-white text-slate-700 shadow-sm active:bg-slate-200"
                            aria-label="Restar unidad"
                          >
                            <Minus className="h-4 w-4" />
                          </button>
                          <span className="w-7 text-center text-sm font-extrabold text-slate-900">
                            {inCartQty}
                          </span>
                          <button
                            type="button"
                            disabled={outOfStock}
                            onClick={() => handleStepQty(product, inCartQty, 1)}
                            className={`flex h-10 w-10 items-center justify-center rounded-lg text-white shadow-sm disabled:bg-slate-200 disabled:text-slate-400 ${
                              isT1 ? 'bg-indigo-600' : 'bg-emerald-600'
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
                          onClick={() => handleAdd(product)}
                          className={`flex min-h-12 items-center gap-1.5 rounded-xl px-4 text-xs font-bold transition touch-manipulation ${
                            outOfStock
                              ? 'cursor-not-allowed bg-slate-100 text-slate-400'
                              : isT1
                                ? 'bg-indigo-600 text-white shadow-sm hover:bg-indigo-700'
                                : 'bg-emerald-600 text-white shadow-sm hover:bg-emerald-700'
                          }`}
                        >
                          <Plus className="h-4 w-4" />
                          <span>Agregar</span>
                        </button>
                      )}
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </section>

        {/* Panel derecho fijo en Tablet (>= 768px) */}
        <aside className="sticky top-28 hidden flex-col overflow-hidden rounded-2xl border border-slate-200 bg-white shadow-sm md:col-span-5 md:flex lg:col-span-4">
          <div className="flex items-center justify-between bg-slate-900 p-4 text-white">
            <div>
              <h2 className="flex items-center gap-2 text-base font-bold">
                <span>Resumen de Salida</span>
                <span
                  className={`rounded-md px-2 py-0.5 text-[11px] font-bold text-white ${
                    isT1 ? 'bg-indigo-500' : 'bg-emerald-500'
                  }`}
                >
                  {activeStore.code}
                </span>
              </h2>
              <p className="mt-0.5 text-xs text-slate-400">Próximo folio: {nextFolio}</p>
            </div>
            {cart.length > 0 && (
              <button
                type="button"
                onClick={clearCart}
                className="min-h-[36px] rounded-lg bg-white/10 px-3 text-xs font-semibold text-slate-200 hover:bg-white/20 hover:text-rose-300"
              >
                Vaciar
              </button>
            )}
          </div>

          <div className="max-h-[45vh] flex-1 divide-y divide-slate-100 overflow-y-auto p-4">
            {cart.length === 0 ? (
              <div className="space-y-2 py-10 text-center text-slate-400">
                <ShoppingBag className="mx-auto h-9 w-9 text-slate-300" />
                <p className="text-xs font-semibold">Sin artículos seleccionados</p>
                <p className="text-[11px]">
                  Toca "+ Agregar" en cualquier producto para registrar la salida.
                </p>
              </div>
            ) : (
              cart.map((item) => (
                <div key={item.product.id} className="flex items-center justify-between gap-2 py-3">
                  <div className="min-w-0 flex-1">
                    <p className="truncate text-xs font-bold text-slate-900">
                      {item.product.name}
                    </p>
                    <p className="text-[11px] text-slate-400">
                      {formatCurrency(item.product.salePrice)} c/u · {item.product.sku}
                    </p>
                  </div>
                  <div className="flex items-center gap-1">
                    <button
                      type="button"
                      onClick={() => handleStepQty(item.product, item.quantity, -1)}
                      className="flex h-9 w-9 items-center justify-center rounded-lg bg-slate-100 text-sm font-bold text-slate-700 hover:bg-slate-200"
                    >
                      -
                    </button>
                    <span className="w-6 text-center text-xs font-extrabold">{item.quantity}</span>
                    <button
                      type="button"
                      onClick={() => handleStepQty(item.product, item.quantity, 1)}
                      className="flex h-9 w-9 items-center justify-center rounded-lg bg-slate-100 text-sm font-bold text-slate-700 hover:bg-slate-200"
                    >
                      +
                    </button>
                  </div>
                  <span className="w-20 text-right text-xs font-extrabold text-slate-900">
                    {formatCurrency(item.product.salePrice * item.quantity)}
                  </span>
                </div>
              ))
            )}
          </div>

          <div className="space-y-3 border-t border-slate-200 bg-slate-50 p-4">
            <div className="flex items-baseline justify-between">
              <span className="text-xs font-semibold text-slate-500">
                Total ({cartStats.units} u.)
              </span>
              <span className="text-2xl font-extrabold text-slate-900">
                {formatCurrency(cartStats.total)}
              </span>
            </div>

            <button
              type="button"
              disabled={cart.length === 0}
              onClick={() => setCheckoutOpen(true)}
              className={`min-h-12 w-full rounded-xl px-4 text-sm font-bold text-white shadow-md transition disabled:cursor-not-allowed disabled:bg-slate-300 ${
                isT1 ? 'bg-indigo-600 hover:bg-indigo-700' : 'bg-emerald-600 hover:bg-emerald-700'
              }`}
            >
              Confirmar Salida / Cobrar
            </button>
          </div>
        </aside>
      </div>

      {/* Bottom Sheet deslizable fijo en Celular (< 768px) */}
      {cart.length > 0 && (
        <div className="fixed inset-x-0 bottom-[56px] z-20 border-t border-slate-200 bg-white shadow-[0_-10px_30px_rgba(15,23,42,0.14)] pb-safe md:hidden">
          {sheetExpanded && (
            <div className="max-h-[48vh] overflow-y-auto border-b border-slate-200 bg-slate-50/70 px-4 py-3">
              <div className="mb-2 flex items-center justify-between">
                <span className="text-xs font-bold uppercase tracking-wider text-slate-500">
                  Artículos en salida ({cartStats.units})
                </span>
                <button
                  type="button"
                  onClick={() => {
                    clearCart();
                    setSheetExpanded(false);
                  }}
                  className="inline-flex min-h-[36px] items-center gap-1 rounded-lg px-2 text-xs font-bold text-rose-600 hover:bg-rose-50"
                >
                  <Trash2 className="h-3.5 w-3.5" />
                  Vaciar
                </button>
              </div>

              <div className="divide-y divide-slate-200/80">
                {cart.map((item) => (
                  <div
                    key={item.product.id}
                    className="flex items-center justify-between gap-2 py-2.5"
                  >
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-xs font-bold text-slate-900">
                        {item.product.name}
                      </p>
                      <p className="text-[11px] text-slate-500">
                        {formatCurrency(item.product.salePrice)} c/u
                      </p>
                    </div>
                    <div className="flex items-center gap-1">
                      <button
                        type="button"
                        onClick={() => handleStepQty(item.product, item.quantity, -1)}
                        className="flex h-9 w-9 items-center justify-center rounded-lg border border-slate-200 bg-white font-bold text-slate-700"
                      >
                        -
                      </button>
                      <span className="w-6 text-center text-xs font-extrabold">
                        {item.quantity}
                      </span>
                      <button
                        type="button"
                        onClick={() => handleStepQty(item.product, item.quantity, 1)}
                        className="flex h-9 w-9 items-center justify-center rounded-lg border border-slate-200 bg-white font-bold text-slate-700"
                      >
                        +
                      </button>
                      <button
                        type="button"
                        onClick={() => removeFromCart(item.product.id)}
                        className="ml-1 flex h-9 w-9 items-center justify-center rounded-lg text-slate-400 hover:text-rose-600"
                        aria-label="Quitar"
                      >
                        <X className="h-4 w-4" />
                      </button>
                    </div>
                  </div>
                ))}
              </div>
            </div>
          )}

          {/* Barra resumen táctil siempre visible cuando hay ítems */}
          <div className="px-3.5 pb-2.5 pt-2">
            <button
              type="button"
              onClick={() => setSheetExpanded((prev) => !prev)}
              className="mx-auto mb-2 flex w-full flex-col items-center py-0.5 touch-manipulation"
              aria-label={sheetExpanded ? 'Contraer detalle' : 'Expandir detalle'}
            >
              <span className="h-1 w-10 rounded-full bg-slate-300" />
            </button>

            <div className="flex items-center justify-between gap-3">
              <button
                type="button"
                onClick={() => setSheetExpanded((prev) => !prev)}
                className="flex min-h-12 items-center gap-2 text-left touch-manipulation"
              >
                <div>
                  <span className="flex items-center gap-1 text-xs font-semibold text-slate-500">
                    <span>{cartStats.units} artículo(s)</span>
                    {sheetExpanded ? (
                      <ChevronDown className="h-4 w-4" />
                    ) : (
                      <ChevronUp className="h-4 w-4" />
                    )}
                  </span>
                  <span className="text-lg font-extrabold text-slate-900">
                    {formatCurrency(cartStats.total)}
                  </span>
                </div>
              </button>

              <button
                type="button"
                onClick={() => setCheckoutOpen(true)}
                className={`min-h-12 rounded-xl px-5 text-sm font-bold text-white shadow-md transition touch-manipulation ${
                  isT1
                    ? 'bg-indigo-600 active:bg-indigo-700'
                    : 'bg-emerald-600 active:bg-emerald-700'
                }`}
              >
                Registrar Salida
              </button>
            </div>
          </div>
        </div>
      )}

      <CheckoutModal
        open={checkoutOpen}
        onClose={() => setCheckoutOpen(false)}
        storeId={activeStoreId}
        storeName={activeStore.name}
        isT1={isT1}
        defaultCashier={defaultOperator}
        cart={cart}
        onSaleCompleted={(sale) => {
          setCheckoutOpen(false);
          setSheetExpanded(false);
          clearCart();
          setLastCompletedSale(sale);
        }}
      />
    </div>
  );
}

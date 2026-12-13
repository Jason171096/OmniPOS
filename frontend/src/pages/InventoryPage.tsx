import React, { useMemo, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { AlertTriangle, Boxes, Plus } from 'lucide-react';
import { ApiError } from '../api/client';
import { inventoryApi } from '../api/inventory';
import { productsApi } from '../api/products';
import type { StoreInventoryDto } from '../api/types';
import { Modal } from '../components/common/Modal';
import { useToast } from '../components/common/Toast';
import { StockCard } from '../components/inventory/StockCard';
import { useStore } from '../context/StoreContext';

export function InventoryPage() {
  const { activeStore, activeStoreId, isLoadingStores, isT1, stores, searchQuery } = useStore();
  const queryClient = useQueryClient();
  const { notify } = useToast();

  const [selectedCategory, setSelectedCategory] = useState<string>('ALL');
  const [lowStockOnly, setLowStockOnly] = useState<boolean>(false);

  // Modal Reabastecer (+)
  const [restockTarget, setRestockTarget] = useState<StoreInventoryDto | null>(null);
  const [restockQty, setRestockQty] = useState('5');
  const [restockNotes, setRestockNotes] = useState('');

  // Modal Ajustar Stock (entrada / merma con motivo)
  const [adjustTarget, setAdjustTarget] = useState<StoreInventoryDto | null>(null);
  const [adjustQty, setAdjustQty] = useState('0');
  const [adjustNotes, setAdjustNotes] = useState('');

  // Modal Alta de Nuevo Producto (FAB)
  const [newProductOpen, setNewProductOpen] = useState(false);
  const [newSku, setNewSku] = useState('');
  const [newCategory, setNewCategory] = useState('');
  const [newName, setNewName] = useState('');
  const [newCost, setNewCost] = useState('');
  const [newPrice, setNewPrice] = useState('');
  const [newStockT1, setNewStockT1] = useState('10');
  const [newStockT2, setNewStockT2] = useState('10');

  const store1 = useMemo(
    () => stores.find((s) => s.code.toUpperCase() === 'T1') ?? stores[0] ?? null,
    [stores]
  );
  const store2 = useMemo(
    () => stores.find((s) => s.code.toUpperCase() === 'T2') ?? stores[1] ?? null,
    [stores]
  );

  const { data: inventory = [], isLoading } = useQuery({
    queryKey: ['inventory', activeStoreId],
    queryFn: () => inventoryApi.listByStore({ storeId: activeStoreId! }),
    enabled: !isLoadingStores && Boolean(activeStoreId),
  });

  const categories = useMemo(() => {
    const unique = Array.from(new Set(inventory.map((i) => i.category))).sort();
    return ['ALL', ...unique];
  }, [inventory]);

  const filteredInventory = useMemo(() => {
    const q = searchQuery.trim().toLowerCase();
    return inventory.filter((item) => {
      if (selectedCategory !== 'ALL' && item.category !== selectedCategory) return false;
      if (lowStockOnly && !item.isLowStock) return false;
      if (!q) return true;
      return (
        item.productName.toLowerCase().includes(q) ||
        item.sku.toLowerCase().includes(q) ||
        item.category.toLowerCase().includes(q)
      );
    });
  }, [inventory, selectedCategory, lowStockOnly, searchQuery]);

  const lowStockCount = useMemo(
    () => inventory.filter((i) => i.isLowStock).length,
    [inventory]
  );

  const invalidateInventory = async () => {
    await Promise.all([
      queryClient.invalidateQueries({ queryKey: ['inventory'] }),
      queryClient.invalidateQueries({ queryKey: ['inventory-ledger'] }),
      queryClient.invalidateQueries({ queryKey: ['products'] }),
    ]);
  };

  const restockMutation = useMutation({
    mutationFn: inventoryApi.restock,
    onSuccess: async (updated) => {
      await invalidateInventory();
      notify({
        variant: 'success',
        title: `Stock reabastecido (${updated.sku})`,
        message: `Existencia en ${updated.storeName}: ${updated.quantityOnHand} uds`,
      });
      setRestockTarget(null);
    },
    onError: (err: unknown) => {
      notify({
        variant: 'error',
        title: 'Error al reabastecer stock',
        message: err instanceof ApiError ? err.message : 'Error inesperado',
      });
    },
  });

  const adjustMutation = useMutation({
    mutationFn: inventoryApi.adjust,
    onSuccess: async (updated) => {
      await invalidateInventory();
      notify({
        variant: 'success',
        title: `Ajuste registrado (${updated.sku})`,
        message: `Existencia actual en ${updated.storeName}: ${updated.quantityOnHand} uds`,
      });
      setAdjustTarget(null);
    },
    onError: (err: unknown) => {
      notify({
        variant: 'error',
        title: 'Error al ajustar stock',
        message: err instanceof ApiError ? err.message : 'Error inesperado',
      });
    },
  });

  const createProductMutation = useMutation({
    mutationFn: productsApi.create,
    onSuccess: async (created) => {
      await invalidateInventory();
      notify({
        variant: 'success',
        title: `Producto "${created.name}" creado`,
        message: `SKU ${created.sku} disponible en el catálogo multisucursal.`,
      });
      setNewProductOpen(false);
      setNewSku('');
      setNewCategory('');
      setNewName('');
      setNewCost('');
      setNewPrice('');
      setNewStockT1('10');
      setNewStockT2('10');
    },
    onError: (err: unknown) => {
      notify({
        variant: 'error',
        title: 'Error al registrar producto',
        message: err instanceof ApiError ? err.message : 'Error inesperado',
      });
    },
  });

  const handleCreateProduct = (e: React.FormEvent) => {
    e.preventDefault();
    const initialStockByStore: Record<string, number> = {};
    if (store1) {
      initialStockByStore[store1.id] = Math.max(0, Number.parseInt(newStockT1, 10) || 0);
    }
    if (store2) {
      initialStockByStore[store2.id] = Math.max(0, Number.parseInt(newStockT2, 10) || 0);
    }

    createProductMutation.mutate({
      sku: newSku.trim().toUpperCase(),
      name: newName.trim(),
      category: newCategory.trim() || 'General',
      costPrice: Number.parseFloat(newCost) || 0,
      salePrice: Number.parseFloat(newPrice) || 0,
      reorderPoint: 5,
      initialStockByStore,
    });
  };

  if (!activeStore || !activeStoreId) return null;

  const adjustQtyParsed = Math.max(0, Number.parseInt(adjustQty, 10) || 0);
  const adjustDelta = adjustTarget ? adjustQtyParsed - adjustTarget.quantityOnHand : 0;

  return (
    <div className="space-y-4">
      {/* Resumen de tienda activa + alerta bajo stock */}
      <div className="flex flex-wrap items-center justify-between gap-2 rounded-2xl border border-slate-200 bg-white px-4 py-3 shadow-sm">
        <div className="flex items-center gap-2">
          <span
            className={`inline-flex items-center gap-1.5 rounded-full px-3 py-1 text-xs font-bold ${
              isT1 ? 'bg-indigo-50 text-indigo-700' : 'bg-emerald-50 text-emerald-700'
            }`}
          >
            <span
              className={`h-2 w-2 rounded-full ${isT1 ? 'bg-indigo-600' : 'bg-emerald-600'}`}
            />
            {activeStore.name}
          </span>
          <span className="text-xs font-semibold text-slate-500">
            {filteredInventory.length} artículo(s)
          </span>
        </div>

        <button
          type="button"
          onClick={() => setLowStockOnly((prev) => !prev)}
          className={`inline-flex min-h-[40px] items-center gap-1.5 rounded-xl border px-3 py-1.5 text-xs font-bold transition touch-manipulation ${
            lowStockOnly
              ? 'border-amber-300 bg-amber-100 text-amber-900'
              : 'border-slate-200 bg-slate-50 text-slate-600 hover:bg-slate-100'
          }`}
        >
          <AlertTriangle className="h-3.5 w-3.5 text-amber-600" />
          <span>Bajo stock ({lowStockCount})</span>
        </button>
      </div>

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
              {cat === 'ALL' ? 'Todas las categorías' : cat}
            </button>
          );
        })}
      </div>

      {/* Cuadrícula de tarjetas táctiles StockCard */}
      {isLoading ? (
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3 lg:gap-4">
          {Array.from({ length: 6 }).map((_, idx) => (
            <div
              key={idx}
              className="h-44 animate-pulse rounded-2xl border border-slate-200 bg-white p-4"
            />
          ))}
        </div>
      ) : filteredInventory.length === 0 ? (
        <div className="rounded-2xl border border-dashed border-slate-300 bg-white p-10 text-center">
          <Boxes className="mx-auto mb-2 h-10 w-10 text-slate-300" />
          <p className="text-sm font-bold text-slate-600">
            No se encontraron productos en {activeStore.name}
          </p>
          <p className="mt-1 text-xs text-slate-400">
            Prueba cambiando la categoría o limpiando el filtro de búsqueda.
          </p>
        </div>
      ) : (
        <div className="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-3 lg:gap-4">
          {filteredInventory.map((item) => (
            <StockCard
              key={item.id}
              item={item}
              isT1={isT1}
              onRestock={(target) => {
                setRestockTarget(target);
                setRestockQty('5');
                setRestockNotes('');
              }}
              onAdjust={(target) => {
                setAdjustTarget(target);
                setAdjustQty(String(target.quantityOnHand));
                setAdjustNotes('');
              }}
            />
          ))}
        </div>
      )}

      {/* Botón Flotante (FAB) para Alta de Nuevo Producto */}
      <button
        type="button"
        onClick={() => setNewProductOpen(true)}
        aria-label="Registrar nuevo producto"
        className={`fixed bottom-20 right-4 z-20 flex min-h-[56px] items-center gap-2 rounded-2xl px-4 py-3 text-sm font-extrabold text-white shadow-xl transition active:scale-95 touch-manipulation md:bottom-6 md:right-6 ${
          isT1
            ? 'bg-indigo-600 hover:bg-indigo-700'
            : 'bg-emerald-600 hover:bg-emerald-700'
        }`}
      >
        <Plus className="h-5 w-5" />
        <span>Nuevo producto</span>
      </button>

      {/* Modal Reabastecer (+) */}
      <Modal
        open={Boolean(restockTarget)}
        onClose={() => setRestockTarget(null)}
        title={`Reabastecer ${restockTarget?.sku ?? ''}`}
        subtitle={`${restockTarget?.productName ?? ''} · ${activeStore.name}`}
        maxWidthClass="max-w-md"
      >
        {restockTarget && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              restockMutation.mutate({
                storeId: activeStoreId,
                productId: restockTarget.productId,
                quantity: Number.parseInt(restockQty, 10) || 0,
                notes: restockNotes.trim() || undefined,
                performedBy: 'Almacén Móvil',
              });
            }}
            className="space-y-4 p-5"
          >
            <div className="flex items-center justify-between rounded-xl border border-slate-200 bg-slate-50 px-4 py-3 text-xs">
              <span className="font-semibold text-slate-600">Existencia actual:</span>
              <span className="text-base font-extrabold text-slate-900">
                {restockTarget.quantityOnHand} uds
              </span>
            </div>

            <div>
              <span className="mb-2 block text-xs font-bold uppercase text-slate-500">
                Accesos rápidos de entrada
              </span>
              <div className="grid grid-cols-4 gap-2">
                {[5, 10, 20, 50].map((preset) => (
                  <button
                    key={preset}
                    type="button"
                    onClick={() => setRestockQty(String(preset))}
                    className={`min-h-12 rounded-xl border text-sm font-extrabold transition touch-manipulation ${
                      restockQty === String(preset)
                        ? isT1
                          ? 'border-indigo-600 bg-indigo-50 text-indigo-700'
                          : 'border-emerald-600 bg-emerald-50 text-emerald-700'
                        : 'border-slate-200 bg-white text-slate-700 hover:bg-slate-50'
                    }`}
                  >
                    +{preset}
                  </button>
                ))}
              </div>
            </div>

            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-slate-600">
                Cantidad a ingresar *
              </label>
              <input
                type="number"
                inputMode="numeric"
                min={1}
                required
                value={restockQty}
                onChange={(e) => setRestockQty(e.target.value)}
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3.5 py-2 text-base font-extrabold text-slate-900 focus:outline-none focus:ring-2 focus:ring-indigo-500"
              />
            </div>

            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-slate-600">
                Nota / Referencia (opcional)
              </label>
              <input
                type="text"
                value={restockNotes}
                onChange={(e) => setRestockNotes(e.target.value)}
                placeholder="Ej. Recepción de proveedor"
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3.5 py-2 text-base sm:text-sm focus:outline-none focus:ring-2 focus:ring-indigo-500"
              />
            </div>

            <div className="flex gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => setRestockTarget(null)}
                className="min-h-12 flex-1 rounded-xl border border-slate-300 font-semibold text-slate-700 hover:bg-slate-50"
              >
                Cancelar
              </button>
              <button
                type="submit"
                disabled={restockMutation.isPending}
                className={`min-h-12 flex-1 rounded-xl font-bold text-white shadow-sm disabled:opacity-50 ${
                  isT1 ? 'bg-indigo-600 hover:bg-indigo-700' : 'bg-emerald-600 hover:bg-emerald-700'
                }`}
              >
                {restockMutation.isPending ? 'Guardando...' : 'Confirmar Entrada'}
              </button>
            </div>
          </form>
        )}
      </Modal>

      {/* Modal Ajustar Stock (Entrada / Merma con motivo) */}
      <Modal
        open={Boolean(adjustTarget)}
        onClose={() => setAdjustTarget(null)}
        title={`Ajustar Stock ${adjustTarget?.sku ?? ''}`}
        subtitle={`${adjustTarget?.productName ?? ''} · ${activeStore.name}`}
        maxWidthClass="max-w-md"
      >
        {adjustTarget && (
          <form
            onSubmit={(e) => {
              e.preventDefault();
              adjustMutation.mutate({
                storeId: activeStoreId,
                productId: adjustTarget.productId,
                newQuantity: adjustQtyParsed,
                notes: adjustNotes.trim() || 'Ajuste físico desde móvil',
                performedBy: 'Supervisor Móvil',
              });
            }}
            className="space-y-4 p-5"
          >
            <div className="grid grid-cols-2 gap-3 rounded-xl border border-slate-200 bg-slate-50 p-3 text-center text-xs">
              <div>
                <span className="block text-slate-500">Stock actual</span>
                <strong className="text-lg text-slate-900">
                  {adjustTarget.quantityOnHand} uds
                </strong>
              </div>
              <div>
                <span className="block text-slate-500">Variación</span>
                <strong
                  className={`text-lg ${
                    adjustDelta > 0
                      ? 'text-emerald-600'
                      : adjustDelta < 0
                        ? 'text-rose-600'
                        : 'text-slate-600'
                  }`}
                >
                  {adjustDelta > 0 ? `+${adjustDelta}` : adjustDelta} uds
                </strong>
              </div>
            </div>

            <div>
              <span className="mb-2 block text-xs font-bold uppercase text-slate-500">
                Ajuste rápido (merma o entrada)
              </span>
              <div className="grid grid-cols-4 gap-2">
                {[-5, -1, 1, 5].map((delta) => (
                  <button
                    key={delta}
                    type="button"
                    onClick={() =>
                      setAdjustQty(String(Math.max(0, adjustQtyParsed + delta)))
                    }
                    className={`min-h-12 rounded-xl border text-sm font-extrabold transition touch-manipulation ${
                      delta < 0
                        ? 'border-rose-200 bg-rose-50 text-rose-700 hover:bg-rose-100'
                        : 'border-emerald-200 bg-emerald-50 text-emerald-700 hover:bg-emerald-100'
                    }`}
                  >
                    {delta > 0 ? `+${delta}` : delta}
                  </button>
                ))}
              </div>
            </div>

            <div>
              <label className="mb-1 block text-xs font-bold uppercase text-slate-600">
                Nueva existencia física contada *
              </label>
              <input
                type="number"
                inputMode="numeric"
                min={0}
                required
                value={adjustQty}
                onChange={(e) => setAdjustQty(e.target.value)}
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3.5 py-2 text-base font-extrabold text-slate-900 focus:outline-none focus:ring-2 focus:ring-indigo-500"
              />
            </div>

            <div>
              <label className="mb-1.5 block text-xs font-bold uppercase text-slate-600">
                Motivo del ajuste *
              </label>
              <div className="mb-2 flex flex-wrap gap-1.5">
                {['Merma / daño', 'Conteo físico', 'Entrada directa'].map((preset) => (
                  <button
                    key={preset}
                    type="button"
                    onClick={() => setAdjustNotes(preset)}
                    className={`rounded-lg border px-2.5 py-1.5 text-xs font-semibold transition ${
                      adjustNotes === preset
                        ? 'border-slate-900 bg-slate-900 text-white'
                        : 'border-slate-200 bg-slate-50 text-slate-600'
                    }`}
                  >
                    {preset}
                  </button>
                ))}
              </div>
              <input
                type="text"
                required
                value={adjustNotes}
                onChange={(e) => setAdjustNotes(e.target.value)}
                placeholder="Describe el motivo (ej. Producto dañado en almacén)"
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3.5 py-2 text-base sm:text-sm focus:outline-none focus:ring-2 focus:ring-indigo-500"
              />
            </div>

            <div className="flex gap-2.5 pt-2">
              <button
                type="button"
                onClick={() => setAdjustTarget(null)}
                className="min-h-12 flex-1 rounded-xl border border-slate-300 font-semibold text-slate-700 hover:bg-slate-50"
              >
                Cancelar
              </button>
              <button
                type="submit"
                disabled={adjustMutation.isPending}
                className="min-h-12 flex-1 rounded-xl bg-slate-900 font-bold text-white hover:bg-slate-800 disabled:opacity-50"
              >
                {adjustMutation.isPending ? 'Guardando...' : 'Guardar Ajuste'}
              </button>
            </div>
          </form>
        )}
      </Modal>

      {/* Modal Nuevo Producto (FAB) */}
      <Modal
        open={newProductOpen}
        onClose={() => setNewProductOpen(false)}
        title="Registrar Nuevo Producto"
        subtitle="Se agregará al catálogo multisucursal"
        maxWidthClass="max-w-md"
      >
        <form onSubmit={handleCreateProduct} className="space-y-3.5 p-5 text-sm">
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="mb-1 block text-xs font-bold text-slate-600">SKU / Código *</label>
              <input
                type="text"
                required
                value={newSku}
                onChange={(e) => setNewSku(e.target.value)}
                placeholder="SKU-1011"
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3 py-2 text-base uppercase sm:text-sm"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold text-slate-600">Categoría *</label>
              <input
                type="text"
                required
                value={newCategory}
                onChange={(e) => setNewCategory(e.target.value)}
                placeholder="Accesorios"
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3 py-2 text-base sm:text-sm"
              />
            </div>
          </div>

          <div>
            <label className="mb-1 block text-xs font-bold text-slate-600">
              Nombre del Producto *
            </label>
            <input
              type="text"
              required
              value={newName}
              onChange={(e) => setNewName(e.target.value)}
              placeholder="Ej. Cargador USB-C 45W"
              className="min-h-12 w-full rounded-xl border border-slate-300 px-3 py-2 text-base sm:text-sm"
            />
          </div>

          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="mb-1 block text-xs font-bold text-slate-600">
                Costo Unitario ($) *
              </label>
              <input
                type="number"
                inputMode="decimal"
                required
                min="0.01"
                step="0.01"
                value={newCost}
                onChange={(e) => setNewCost(e.target.value)}
                placeholder="150.00"
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3 py-2 text-base font-bold sm:text-sm"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold text-slate-600">
                Precio Venta ($) *
              </label>
              <input
                type="number"
                inputMode="decimal"
                required
                min="0.01"
                step="0.01"
                value={newPrice}
                onChange={(e) => setNewPrice(e.target.value)}
                placeholder="290.00"
                className="min-h-12 w-full rounded-xl border border-slate-300 px-3 py-2 text-base font-bold sm:text-sm"
              />
            </div>
          </div>

          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="mb-1 block text-xs font-bold text-indigo-700">
                Stock Inicial T1 *
              </label>
              <input
                type="number"
                inputMode="numeric"
                required
                min="0"
                value={newStockT1}
                onChange={(e) => setNewStockT1(e.target.value)}
                className="min-h-12 w-full rounded-xl border border-indigo-200 bg-indigo-50/40 px-3 py-2 text-base font-bold sm:text-sm"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-bold text-emerald-700">
                Stock Inicial T2 *
              </label>
              <input
                type="number"
                inputMode="numeric"
                required
                min="0"
                value={newStockT2}
                onChange={(e) => setNewStockT2(e.target.value)}
                className="min-h-12 w-full rounded-xl border border-emerald-200 bg-emerald-50/40 px-3 py-2 text-base font-bold sm:text-sm"
              />
            </div>
          </div>

          <div className="flex gap-2.5 pt-2">
            <button
              type="button"
              onClick={() => setNewProductOpen(false)}
              className="min-h-12 flex-1 rounded-xl border border-slate-300 font-semibold text-slate-700 hover:bg-slate-50"
            >
              Cancelar
            </button>
            <button
              type="submit"
              disabled={createProductMutation.isPending}
              className={`min-h-12 flex-1 rounded-xl font-bold text-white shadow-sm disabled:opacity-50 ${
                isT1 ? 'bg-indigo-600 hover:bg-indigo-700' : 'bg-emerald-600 hover:bg-emerald-700'
              }`}
            >
              {createProductMutation.isPending ? 'Guardando...' : 'Guardar Producto'}
            </button>
          </div>
        </form>
      </Modal>
    </div>
  );
}

import { RefreshCw, Search, X, Zap } from 'lucide-react';
import { type AppTab, useStore } from '../../context/StoreContext';
import { NAV_ITEMS } from './BottomNav';

export function StoreHeader() {
  const {
    stores,
    activeStore,
    activeStoreId,
    isT1,
    setActiveStoreId,
    isLoadingStores,
    refetchStores,
    activeTab,
    setActiveTab,
    searchQuery,
    setSearchQuery,
    cart,
  } = useStore();

  const cartUnitsCount = cart.reduce((acc, item) => acc + item.quantity, 0);

  return (
    <header className="sticky top-0 z-30 border-b border-slate-200 bg-white/95 shadow-sm backdrop-blur">
      <div className="mx-auto max-w-7xl px-3.5 py-2.5 sm:px-6 lg:px-8">
        {/* Fila superior: Marca + Selector de tienda tipo pill */}
        <div className="flex flex-col gap-2.5 md:flex-row md:items-center md:justify-between">
          <div className="flex items-center justify-between gap-2">
            <div className="flex items-center gap-2.5">
              <div
                className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-xl text-white shadow-sm transition-colors duration-300 ${
                  isT1 ? 'bg-indigo-600' : 'bg-emerald-600'
                }`}
              >
                <Zap className="h-5 w-5" />
              </div>
              <div className="min-w-0">
                <div className="flex items-center gap-1.5">
                  <h1 className="text-base font-extrabold tracking-tight text-slate-900 sm:text-lg">
                    OmniPOS
                  </h1>
                  <span className="rounded-full bg-slate-100 px-2 py-0.5 text-[10px] font-bold uppercase tracking-wider text-slate-600">
                    PWA
                  </span>
                </div>
                <p className="truncate text-[11px] font-medium text-slate-500">
                  {activeStore?.name ??
                    (isLoadingStores ? 'Conectando...' : 'Sin sucursal activa')}
                </p>
              </div>
            </div>

            {/* Selector compacto en móvil y tablet */}
            {isLoadingStores ? (
              <span className="rounded-xl bg-slate-100 px-3 py-2 text-xs font-semibold text-slate-500">
                Cargando...
              </span>
            ) : stores.length > 0 ? (
              <div className="flex items-center rounded-xl border border-slate-200 bg-slate-100 p-1">
                {stores.map((store) => {
                  const isStoreT1 = store.code.toUpperCase() === 'T1';
                  const isSelected = store.id === activeStoreId;
                  const shortLabel = isStoreT1 ? 'T1 · Centro' : 'T2 · Norte';

                  return (
                    <button
                      key={store.id}
                      type="button"
                      onClick={() => setActiveStoreId(store.id)}
                      className={`flex min-h-[38px] items-center justify-center gap-1.5 rounded-lg px-2.5 py-1.5 text-xs transition-all sm:px-3.5 sm:text-sm ${
                        isSelected
                          ? isStoreT1
                            ? 'bg-indigo-600 font-bold text-white shadow-sm'
                            : 'bg-emerald-600 font-bold text-white shadow-sm'
                          : 'font-semibold text-slate-600 hover:text-slate-900'
                      }`}
                    >
                      <span
                        className={`h-2 w-2 rounded-full ${
                          isSelected
                            ? 'bg-white'
                            : isStoreT1
                              ? 'bg-indigo-500'
                              : 'bg-emerald-500'
                        }`}
                      />
                      <span className="sm:hidden">{shortLabel}</span>
                      <span className="hidden sm:inline">{store.name}</span>
                    </button>
                  );
                })}
              </div>
            ) : (
              <button
                type="button"
                onClick={refetchStores}
                className="inline-flex min-h-[40px] items-center gap-1.5 rounded-xl border border-rose-200 bg-rose-50 px-3 py-1.5 text-xs font-semibold text-rose-700"
              >
                <RefreshCw className="h-3.5 w-3.5" />
                Reintentar
              </button>
            )}
          </div>

          {/* Barra de búsqueda rápida por nombre o SKU */}
          <div className="relative w-full md:max-w-xs lg:max-w-sm">
            <Search className="pointer-events-none absolute left-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-slate-400" />
            <input
              type="search"
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              placeholder="Buscar producto por nombre o SKU..."
              aria-label="Buscar producto por nombre o SKU"
              className={`min-h-[44px] w-full rounded-xl border border-slate-200 bg-slate-50 py-2 pl-10 pr-10 text-base text-slate-900 transition focus:bg-white focus:outline-none focus:ring-2 sm:text-sm ${
                isT1 ? 'focus:ring-indigo-500' : 'focus:ring-emerald-500'
              }`}
            />
            {searchQuery && (
              <button
                type="button"
                onClick={() => setSearchQuery('')}
                className="absolute right-1 top-1/2 flex h-10 w-10 -translate-y-1/2 items-center justify-center rounded-lg text-slate-400 hover:text-slate-700"
                aria-label="Limpiar búsqueda"
              >
                <X className="h-4 w-4" />
              </button>
            )}
          </div>
        </div>

        {/* Pestañas superiores únicamente en tablets / pantallas >= 768px */}
        <nav
          aria-label="Navegación principal tablet"
          className="mt-2.5 hidden gap-1 border-t border-slate-100 pt-1.5 md:flex"
        >
          {NAV_ITEMS.map((item) => {
            const Icon = item.icon;
            const isActive = activeTab === item.id;
            return (
              <button
                key={item.id}
                type="button"
                onClick={() => setActiveTab(item.id as AppTab)}
                className={`flex min-h-[44px] items-center gap-2 rounded-t-xl border-b-2 px-4 py-2 text-sm transition ${
                  isActive
                    ? isT1
                      ? 'border-indigo-600 bg-indigo-50/60 font-bold text-indigo-700'
                      : 'border-emerald-600 bg-emerald-50/60 font-bold text-emerald-700'
                    : 'border-transparent font-semibold text-slate-500 hover:bg-slate-50 hover:text-slate-800'
                }`}
              >
                <Icon className="h-4 w-4" />
                <span>{item.tabletLabel}</span>
                {item.id === 'quick-sale' && cartUnitsCount > 0 && (
                  <span
                    className={`rounded-full px-2 py-0.5 text-[11px] font-bold text-white ${
                      isT1 ? 'bg-indigo-600' : 'bg-emerald-600'
                    }`}
                  >
                    {cartUnitsCount}
                  </span>
                )}
              </button>
            );
          })}
        </nav>
      </div>
    </header>
  );
}

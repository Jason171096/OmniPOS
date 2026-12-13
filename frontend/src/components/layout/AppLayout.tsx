import React from 'react';
import { RefreshCw } from 'lucide-react';
import { useStore } from '../../context/StoreContext';
import { BottomNav } from './BottomNav';
import { StoreHeader } from './StoreHeader';

export function AppLayout({ children }: { children: React.ReactNode }) {
  const { storesError, refetchStores } = useStore();

  return (
    <div className="flex min-h-screen flex-col bg-slate-50 font-sans text-slate-800 antialiased">
      <StoreHeader />

      <main className="mx-auto w-full max-w-7xl flex-1 px-3.5 pb-28 pt-4 sm:px-6 md:pb-8 md:pt-5 lg:px-8">
        {storesError ? (
          <div className="rounded-2xl border border-rose-200 bg-rose-50 p-5 text-rose-900 shadow-sm">
            <h2 className="text-base font-bold">No fue posible conectar con OmniPOS API</h2>
            <p className="mt-1 text-sm text-rose-800">
              {storesError.message ||
                'Verifica que el backend .NET esté ejecutándose y PostgreSQL esté activo.'}
            </p>
            <button
              type="button"
              onClick={refetchStores}
              className="mt-4 inline-flex min-h-[48px] items-center gap-2 rounded-xl bg-rose-600 px-5 py-2.5 text-sm font-bold text-white shadow-sm transition hover:bg-rose-700"
            >
              <RefreshCw className="h-4 w-4" />
              Reintentar conexión
            </button>
          </div>
        ) : (
          children
        )}
      </main>

      <BottomNav />
    </div>
  );
}

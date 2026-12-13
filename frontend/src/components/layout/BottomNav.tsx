import React from 'react';
import { Boxes, ClipboardList, ShoppingBag } from 'lucide-react';
import { type AppTab, useStore } from '../../context/StoreContext';

export const NAV_ITEMS: Array<{
  id: AppTab;
  mobileLabel: string;
  tabletLabel: string;
  icon: React.ComponentType<{ className?: string }>;
}> = [
  {
    id: 'inventory',
    mobileLabel: 'Inventario',
    tabletLabel: 'Inventario',
    icon: Boxes,
  },
  {
    id: 'quick-sale',
    mobileLabel: 'Salida / Venta',
    tabletLabel: 'Registrar Salida / Venta',
    icon: ShoppingBag,
  },
  {
    id: 'kardex',
    mobileLabel: 'Historial',
    tabletLabel: 'Historial y Kardex',
    icon: ClipboardList,
  },
];

export function BottomNav() {
  const { activeTab, setActiveTab, isT1, cart } = useStore();
  const cartUnitsCount = cart.reduce((acc, item) => acc + item.quantity, 0);

  return (
    <nav
      aria-label="Navegación inferior móvil"
      className="fixed inset-x-0 bottom-0 z-30 border-t border-slate-200 bg-white/95 shadow-[0_-4px_20px_rgba(15,23,42,0.08)] backdrop-blur pb-safe md:hidden"
    >
      <div className="grid grid-cols-3">
        {NAV_ITEMS.map((item) => {
          const Icon = item.icon;
          const isActive = activeTab === item.id;
          const activeColor = isT1 ? 'text-indigo-600' : 'text-emerald-600';
          const activeIndicator = isT1 ? 'bg-indigo-600' : 'bg-emerald-600';

          return (
            <button
              key={item.id}
              type="button"
              onClick={() => setActiveTab(item.id)}
              className={`relative flex min-h-[56px] flex-col items-center justify-center gap-1 px-2 py-2 text-[11px] font-bold transition touch-manipulation ${
                isActive ? activeColor : 'text-slate-500 active:bg-slate-100'
              }`}
            >
              {isActive && (
                <span
                  className={`absolute top-0 h-0.5 w-12 rounded-full ${activeIndicator}`}
                />
              )}
              <div className="relative">
                <Icon className="h-5 w-5" />
                {item.id === 'quick-sale' && cartUnitsCount > 0 && (
                  <span
                    className={`absolute -right-3 -top-1.5 flex h-4 min-w-[16px] items-center justify-center rounded-full px-1 text-[10px] font-extrabold text-white ${
                      isT1 ? 'bg-indigo-600' : 'bg-emerald-600'
                    }`}
                  >
                    {cartUnitsCount}
                  </span>
                )}
              </div>
              <span className="truncate">{item.mobileLabel}</span>
            </button>
          );
        })}
      </div>
    </nav>
  );
}

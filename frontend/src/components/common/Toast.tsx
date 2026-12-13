import React, { createContext, useCallback, useContext, useState } from 'react';
import { X } from 'lucide-react';

export type ToastVariant = 'success' | 'error' | 'warning' | 'info';

interface ToastItem {
  id: number;
  variant: ToastVariant;
  title: string;
  message?: string;
}

interface ToastContextValue {
  notify: (toast: Omit<ToastItem, 'id'>) => void;
}

const ToastContext = createContext<ToastContextValue | undefined>(undefined);

export function ToastProvider({ children }: { children: React.ReactNode }) {
  const [toasts, setToasts] = useState<ToastItem[]>([]);

  const dismiss = useCallback((id: number) => {
    setToasts((prev) => prev.filter((t) => t.id !== id));
  }, []);

  const notify = useCallback((toast: Omit<ToastItem, 'id'>) => {
    const id = Date.now() + Math.floor(Math.random() * 1000);
    setToasts((prev) => [...prev, { ...toast, id }]);
    window.setTimeout(() => {
      setToasts((prev) => prev.filter((t) => t.id !== id));
    }, 4000);
  }, []);

  return (
    <ToastContext.Provider value={{ notify }}>
      {children}
      <div className="pointer-events-none fixed inset-x-4 bottom-20 z-50 flex flex-col gap-2 sm:inset-x-auto sm:right-5 md:bottom-5">
        {toasts.map((t) => {
          const colors =
            t.variant === 'success'
              ? 'bg-slate-900 text-white border-emerald-500'
              : t.variant === 'warning'
                ? 'bg-amber-600 text-white border-amber-300'
                : t.variant === 'error'
                  ? 'bg-rose-600 text-white border-rose-300'
                  : 'bg-slate-900 text-white border-sky-400';

          return (
            <div
              key={t.id}
              className={`pointer-events-auto flex w-full items-start gap-2.5 rounded-xl border-l-4 px-4 py-3 text-xs font-semibold shadow-lg transition-all duration-300 sm:max-w-sm sm:text-sm ${colors}`}
            >
              <div className="min-w-0 flex-1">
                <p>{t.title}</p>
                {t.message && <p className="mt-0.5 text-xs font-normal opacity-90">{t.message}</p>}
              </div>
              <button
                type="button"
                onClick={() => dismiss(t.id)}
                className="-mr-1 -mt-1 flex h-8 w-8 shrink-0 items-center justify-center rounded-lg opacity-75 transition hover:opacity-100"
                aria-label="Cerrar notificación"
              >
                <X className="h-4 w-4" />
              </button>
            </div>
          );
        })}
      </div>
    </ToastContext.Provider>
  );
}

export function useToast() {
  const ctx = useContext(ToastContext);
  if (!ctx) throw new Error('useToast debe usarse dentro de ToastProvider.');
  return ctx;
}

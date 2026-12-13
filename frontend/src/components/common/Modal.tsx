import React, { useEffect } from 'react';
import { X } from 'lucide-react';

interface ModalProps {
  open: boolean;
  onClose: () => void;
  title?: string;
  subtitle?: string;
  maxWidthClass?: string;
  zIndexClass?: string;
  headerStyle?: 'dark' | 'none';
  bodyClassName?: string;
  children: React.ReactNode;
}

export function Modal({
  open,
  onClose,
  title,
  subtitle,
  maxWidthClass = 'max-w-md',
  zIndexClass = 'z-40',
  headerStyle = 'dark',
  bodyClassName = 'overflow-y-auto',
  children,
}: ModalProps) {
  useEffect(() => {
    if (!open) return;
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [open, onClose]);

  if (!open) return null;

  return (
    <div
      className={`fixed inset-0 ${zIndexClass} flex items-end justify-center bg-slate-900/60 p-0 backdrop-blur-sm sm:items-center sm:p-4`}
    >
      <div
        className={`relative flex max-h-[92vh] w-full ${maxWidthClass} flex-col overflow-hidden rounded-t-3xl border border-slate-200 bg-white shadow-2xl pb-safe sm:rounded-2xl`}
      >
        {headerStyle === 'dark' && (
          <div className="flex items-center justify-between bg-slate-900 px-5 py-4 text-white">
            <div className="min-w-0 pr-2">
              {title && <h3 className="truncate text-base font-bold sm:text-lg">{title}</h3>}
              {subtitle && <p className="mt-0.5 truncate text-xs text-slate-400">{subtitle}</p>}
            </div>
            <button
              type="button"
              onClick={onClose}
              className="-mr-2 flex h-11 w-11 shrink-0 items-center justify-center rounded-xl text-slate-400 transition hover:bg-white/10 hover:text-white"
              aria-label="Cerrar modal"
            >
              <X className="h-5 w-5" />
            </button>
          </div>
        )}
        <div className={bodyClassName}>{children}</div>
      </div>
    </div>
  );
}

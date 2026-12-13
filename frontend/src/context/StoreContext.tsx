import React, { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { storesApi } from '../api/stores';
import type { ProductDto, StoreDto } from '../api/types';

export interface CartItem {
  product: ProductDto;
  quantity: number;
}

export type AppTab = 'inventory' | 'quick-sale' | 'kardex';

const ACTIVE_STORE_STORAGE_KEY = 'omnipos_active_store_id';

function readStoredStoreId(): string | null {
  if (typeof window === 'undefined') return null;
  try {
    const value = window.localStorage.getItem(ACTIVE_STORE_STORAGE_KEY)?.trim();
    return value ? value : null;
  } catch {
    return null;
  }
}

function writeStoredStoreId(storeId: string | null): void {
  if (typeof window === 'undefined') return;
  try {
    if (storeId) {
      window.localStorage.setItem(ACTIVE_STORE_STORAGE_KEY, storeId);
    } else {
      window.localStorage.removeItem(ACTIVE_STORE_STORAGE_KEY);
    }
  } catch {
    // Ignore storage errors in restricted browsing contexts
  }
}

interface StoreContextValue {
  stores: StoreDto[];
  activeStore: StoreDto | null;
  activeStoreId: string | null;
  isT1: boolean;
  setActiveStoreId: (storeId: string) => void;
  isLoadingStores: boolean;
  storesError: Error | null;
  refetchStores: () => void;
  activeTab: AppTab;
  setActiveTab: (tab: AppTab) => void;
  searchQuery: string;
  setSearchQuery: (value: string) => void;
  cart: CartItem[];
  addToCart: (product: ProductDto, quantity?: number) => void;
  updateCartQuantity: (productId: string, quantity: number) => void;
  removeFromCart: (productId: string) => void;
  clearCart: () => void;
}

const StoreContext = createContext<StoreContextValue | undefined>(undefined);

export function StoreProvider({ children }: { children: React.ReactNode }) {
  const [selectedStoreId, setSelectedStoreId] = useState<string | null>(() => readStoredStoreId());
  const [activeTab, setActiveTab] = useState<AppTab>('inventory');
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [cartsByStore, setCartsByStore] = useState<Record<string, CartItem[]>>({});

  const {
    data: storesData,
    isLoading: isLoadingStores,
    error: storesError,
    refetch: refetchStores,
  } = useQuery({
    queryKey: ['stores'],
    queryFn: storesApi.list,
    retry: 1,
  });

  const stores = useMemo(() => storesData ?? [], [storesData]);

  useEffect(() => {
    if (isLoadingStores || storesData === undefined) return;

    if (storesData.length === 0) {
      if (selectedStoreId !== null) {
        setSelectedStoreId(null);
      }
      writeStoredStoreId(null);
      return;
    }

    const exists =
      selectedStoreId !== null && storesData.some((store) => store.id === selectedStoreId);

    if (!exists) {
      const fallbackStoreId = storesData[0].id;
      setSelectedStoreId(fallbackStoreId);
      writeStoredStoreId(fallbackStoreId);
      return;
    }

    if (readStoredStoreId() !== selectedStoreId) {
      writeStoredStoreId(selectedStoreId);
    }
  }, [isLoadingStores, storesData, selectedStoreId]);

  const setActiveStoreId = (storeId: string) => {
    setSelectedStoreId(storeId);
    writeStoredStoreId(storeId);
  };

  const activeStore = useMemo(() => {
    if (isLoadingStores || storesData === undefined || !selectedStoreId) {
      return null;
    }
    return storesData.find((store) => store.id === selectedStoreId) ?? null;
  }, [isLoadingStores, storesData, selectedStoreId]);

  const effectiveStoreId = activeStore?.id ?? null;
  const isT1 = (activeStore?.code ?? 'T1').toUpperCase() === 'T1';

  const cart = useMemo(
    () => (effectiveStoreId ? cartsByStore[effectiveStoreId] ?? [] : []),
    [cartsByStore, effectiveStoreId]
  );

  const addToCart = (product: ProductDto, quantity = 1) => {
    if (!effectiveStoreId || quantity <= 0) return;
    setCartsByStore((prev) => {
      const current = prev[effectiveStoreId] ?? [];
      const existing = current.find((item) => item.product.id === product.id);
      const updated = existing
        ? current.map((item) =>
            item.product.id === product.id
              ? { ...item, product, quantity: item.quantity + quantity }
              : item
          )
        : [...current, { product, quantity }];
      return { ...prev, [effectiveStoreId]: updated };
    });
  };

  const updateCartQuantity = (productId: string, quantity: number) => {
    if (!effectiveStoreId) return;
    setCartsByStore((prev) => {
      const current = prev[effectiveStoreId] ?? [];
      const updated =
        quantity <= 0
          ? current.filter((item) => item.product.id !== productId)
          : current.map((item) =>
              item.product.id === productId ? { ...item, quantity } : item
            );
      return { ...prev, [effectiveStoreId]: updated };
    });
  };

  const removeFromCart = (productId: string) => {
    if (!effectiveStoreId) return;
    setCartsByStore((prev) => ({
      ...prev,
      [effectiveStoreId]: (prev[effectiveStoreId] ?? []).filter(
        (item) => item.product.id !== productId
      ),
    }));
  };

  const clearCart = () => {
    if (!effectiveStoreId) return;
    setCartsByStore((prev) => ({ ...prev, [effectiveStoreId]: [] }));
  };

  return (
    <StoreContext.Provider
      value={{
        stores,
        activeStore,
        activeStoreId: effectiveStoreId,
        isT1,
        setActiveStoreId,
        isLoadingStores,
        storesError: storesError as Error | null,
        refetchStores: () => void refetchStores(),
        activeTab,
        setActiveTab,
        searchQuery,
        setSearchQuery,
        cart,
        addToCart,
        updateCartQuantity,
        removeFromCart,
        clearCart,
      }}
    >
      {children}
    </StoreContext.Provider>
  );
}

export function useStore() {
  const ctx = useContext(StoreContext);
  if (!ctx) {
    throw new Error('useStore debe usarse dentro de StoreProvider.');
  }
  return ctx;
}

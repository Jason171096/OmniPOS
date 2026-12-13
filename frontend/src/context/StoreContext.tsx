import React, { createContext, useContext, useEffect, useMemo, useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { storesApi } from '../api/stores';
import type { ProductDto, StoreDto } from '../api/types';

export interface CartItem {
  product: ProductDto;
  quantity: number;
}

export type AppTab = 'inventory' | 'quick-sale' | 'kardex';

interface StoreContextValue {
  stores: StoreDto[];
  activeStore: StoreDto | null;
  activeStoreId: string;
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
  const [selectedStoreId, setSelectedStoreId] = useState<string>('');
  const [activeTab, setActiveTab] = useState<AppTab>('inventory');
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [cartsByStore, setCartsByStore] = useState<Record<string, CartItem[]>>({});

  const {
    data: stores = [],
    isLoading: isLoadingStores,
    error: storesError,
    refetch: refetchStores,
  } = useQuery({
    queryKey: ['stores'],
    queryFn: storesApi.list,
    retry: 1,
  });

  useEffect(() => {
    if (stores.length === 0) return;
    const exists = stores.some((s) => s.id === selectedStoreId);
    if (!exists) {
      setSelectedStoreId(stores[0].id);
    }
  }, [stores, selectedStoreId]);

  const setActiveStoreId = (storeId: string) => {
    setSelectedStoreId(storeId);
  };

  const activeStore = useMemo(
    () => stores.find((s) => s.id === selectedStoreId) ?? stores[0] ?? null,
    [stores, selectedStoreId]
  );

  const effectiveStoreId = activeStore?.id ?? '';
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

import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { ToastProvider } from './components/common/Toast';
import { AppLayout } from './components/layout/AppLayout';
import { StoreProvider, useStore } from './context/StoreContext';
import { InventoryPage } from './pages/InventoryPage';
import { KardexHistoryPage } from './pages/KardexHistoryPage';
import { QuickSalePage } from './pages/QuickSalePage';

const queryClient = new QueryClient({
  defaultOptions: {
    queries: {
      staleTime: 15_000,
      refetchOnWindowFocus: false,
    },
  },
});

function ActivePageView() {
  const { activeTab } = useStore();

  switch (activeTab) {
    case 'inventory':
      return <InventoryPage />;
    case 'quick-sale':
      return <QuickSalePage />;
    case 'kardex':
      return <KardexHistoryPage />;
    default:
      return <InventoryPage />;
  }
}

export function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <ToastProvider>
        <StoreProvider>
          <AppLayout>
            <ActivePageView />
          </AppLayout>
        </StoreProvider>
      </ToastProvider>
    </QueryClientProvider>
  );
}

export default App;

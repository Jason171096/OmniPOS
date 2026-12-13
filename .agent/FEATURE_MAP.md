# FEATURE_MAP.md

## Módulo: Punto de Venta (POS)
- **Frontend UI:** `client/src/features/pos/PosTerminal.tsx`
- **Estado/Queries:** `client/src/features/pos/useCartStore.ts`
- **Backend Endpoints:** `server/Features/Sales/CreateSaleEndpoint.cs`
- **Tests E2E:** `tests/e2e/pos-checkout.spec.ts`
- **Flujo de verificación:** Iniciar sesión -> `/pos` -> Agregar producto SKU-01 -> Cobro efectivo -> Verificar descuento en tabla `InventoryMovements`.

## Módulo: Cierre de Caja
- **Frontend UI:** `client/src/features/cash-register/CloseShiftModal.tsx`
- **Backend Endpoints:** `server/Features/Shifts/CloseShiftEndpoint.cs`

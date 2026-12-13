# OmniPOS — Arquitectura del Sistema Multisucursal

**OmniPOS** es una plataforma full-stack de Punto de Venta (POS), control de inventario en tiempo real, arqueo de caja y analítica financiera diseñada para operar múltiples sucursales de forma aislada y concurrente (**Tienda 1 - Centro** y **Tienda 2 - Norte**).

> **Regla permanente de mantenimiento:** Cada vez que se modifiquen módulos, endpoints, reglas de negocio o entidades del modelo de datos en futuros cambios, este archivo `ARCHITECTURE.md` debe actualizarse en el mismo cambio para mantenerse sincronizado con el código fuente.

---

## 1. Stack Tecnológico

| Capa | Tecnología | Propósito |
| :--- | :--- | :--- |
| **Backend** | C# / .NET 8, ASP.NET Core Minimal APIs | API REST modular por vertical slices y Swagger/OpenAPI |
| **ORM y BD** | Entity Framework Core 8 + PostgreSQL (`Npgsql`) | Persistencia relacional, transacciones explícitas y concurrencia optimista (`xmin`) |
| **Frontend** | React 18, TypeScript, Vite, `vite-plugin-pwa` | PWA Mobile-First instalable (`standalone`) optimizada para celulares y tablets |
| **Estado Remoto** | TanStack Query (React Query) + Fetch tipado | Caché por sucursal, invalidación automática y manejo centralizado de errores |
| **Estilos e Iconos** | Tailwind CSS + Lucide React | Interfaz táctil Mobile-First (`>= 48px` en controles), Bottom Sheet y Web Share API (sin flujo de impresión física ni escáner) |

---

## 2. Estructura de Carpetas (Vertical Slices)

```text
multi-store/
├── ARCHITECTURE.md                         # Documentación viva de arquitectura y modelo de datos
├── Dockerfile                              # Build multi-etapa .NET 8 para producción en Railway
├── .dockerignore                           # Exclusiones del contexto Docker (bin/, obj/, node_modules/, .git/, .vs/)
├── OmniPOS.sln                             # Solución .NET
├── docker-compose.yml                      # Servicio PostgreSQL 16 para desarrollo local
├── .gitignore
├── backend/
│   ├── OmniPOS.Api/
│   │   ├── Program.cs                      # Composición, DI, Swagger, CORS (FRONTEND_URL), PostgreSQL (DATABASE_URL), puerto (PORT), migraciones/seed y /health
│   │   ├── appsettings.json
│   │   ├── Common/
│   │   │   ├── ApiErrors.cs                # Excepciones de dominio (ConflictDomainException, NotFoundException, ValidationDomainException) y ProblemDetails
│   │   │   └── EndpointExtensions.cs       # Registro centralizado de rutas por módulo
│   │   ├── Infrastructure/
│   │   │   └── Persistence/
│   │   │       ├── OmniPosDbContext.cs     # DbContext, configuraciones Fluent API, índices y xmin
│   │   │       ├── DesignTimeDbContextFactory.cs
│   │   │       ├── DbSeeder.cs             # Seed idempotente (2 sucursales, 10 productos, stock, ventas demo)
│   │   │       └── Migrations/             # Migraciones iniciales EF Core
│   │   └── Features/
│   │       ├── Stores/                     # Sucursales (T1- Centro, T2- Norte)
│   │       ├── Products/                   # Catálogo maestro de productos (CostPrice, SalePrice, SKU)
│   │       ├── Inventory/                  # Stock aislado por StoreId, reabastecimiento e InventoryLedger
│   │       ├── Sales/                      # Checkout transaccional atómico, folios y cancelación con reintegro
│   │       ├── CashRegister/               # Apertura, movimientos manuales y arqueo/cierre de caja
│   │       └── Analytics/                  # KPIs brutos/netos, desglose de pagos, top productos y comparativa
│   └── OmniPOS.Tests/                      # Pruebas automatizadas de dominio y reglas críticas
└── frontend/
    ├── .env.example                        # Plantilla documentada de VITE_API_URL para desarrollo y producción
    ├── .env.production                     # Variable VITE_API_URL para builds de producción (ignorada por .gitignore)
    ├── package.json
    ├── index.html                          # Meta tags PWA móviles (maximum-scale=1, user-scalable=no, apple-touch-icon)
    ├── vite.config.ts                      # Vite + VitePWA (manifest.webmanifest "OmniPOS Inventario" y Service Worker Workbox)
    ├── public/
    │   ├── _redirects                      # Regla SPA de Netlify (/* -> /index.html 200) para evitar 404 al recargar rutas
    │   └── icons/                          # Íconos PWA SVG y PNG (192x192, 512x512, apple-touch-icon 180x180)
    └── src/
        ├── vite-env.d.ts                   # Tipos de Vite y definición de import.meta.env.VITE_API_URL
        ├── api/                            # Cliente HTTP centralizado (client.ts con API_BASE_URL) y módulos por dominio
        ├── context/                        # StoreContext (sucursal activa, búsqueda global y carritos en memoria por tienda)
        ├── components/
        │   ├── common/                     # Modales adaptativos y notificaciones Toast flotantes
        │   ├── inventory/
        │   │   └── StockCard.tsx           # Tarjeta táctil de stock con botones >= 48px (Reabastecer + / Ajustar)
        │   ├── layout/
        │   │   ├── StoreHeader.tsx         # Header compacto sticky con selector T1/T2, búsqueda y pestañas tablet (>= 768px)
        │   │   ├── BottomNav.tsx           # Barra inferior fija para pulgares en móvil (< 768px)
        │   │   └── AppLayout.tsx           # Shell responsivo móvil/tablet
        │   └── pos/
        │       └── CheckoutModal.tsx       # Modal táctil de cobro (Cash/Card/Transfer/Mixed) y manejo HTTP 409
        └── pages/
            ├── InventoryPage.tsx           # Vista por defecto: tarjetas StockCard, chips de categoría y FAB nuevo producto
            ├── QuickSalePage.tsx           # Registro rápido de salida/venta con Bottom Sheet móvil, vista dividida tablet y navigator.share
            └── KardexHistoryPage.tsx       # Tarjetas cronológicas de ventas (cancelación/reintegro) e InventoryLedger por sucursal
```

### Arquitectura PWA Mobile-First (Celular y Tablet)
- **Instalabilidad y Service Worker:** Configurado con `vite-plugin-pwa` (`registerType: 'autoUpdate'`, `display: 'standalone'`, `orientation: 'any'`, `theme_color: '#4f46e5'`, `background_color: '#0f172a'`). Precarga el shell estático excluyendo `/api`, `/swagger` y `/health` de `navigateFallback`.
- **Ergonomía Táctil:** En `< 768px` la navegación utiliza `BottomNav` fija inferior (área mínima `56px` / `>= 48px`) y un panel deslizable inferior (*Bottom Sheet*) en `QuickSalePage`. En tablets (`>= 768px`), `StoreHeader` muestra navegación superior y las vistas se adaptan a cuadrículas `md:grid-cols-2 lg:grid-cols-3` o vista dividida.
- **Sin Hardware ni Impresión Física:** Se eliminaron el ticket térmico imprimible (`#printable-ticket-area` / `@media print`) y los flujos de lectores de código de barras. Tras registrar una salida (`POST /api/sales`), se confirma con un Toast breve y se habilita compartir el resumen mediante Web Share API (`navigator.share`).

---

## 3. Esquema Entidad-Relación

Todas las entidades operativas (`StoreInventory`, `InventoryLedger`, `Sale`, `SaleItem`, `SalePayment`, `CashRegisterSession`, `CashMovement`) mantienen un vínculo estricto e indexado a `StoreId` para garantizar aislamiento total entre **Tienda 1 - Centro** y **Tienda 2 - Norte**.

```mermaid
erDiagram
    STORES ||--o{ STORE_INVENTORIES : "tiene stock independiente"
    STORES ||--o{ INVENTORY_LEDGER : "registra kardex"
    STORES ||--o{ SALES : "emite folios T1-/T2-"
    STORES ||--o{ CASH_REGISTER_SESSIONS : "opera turnos de caja"

    PRODUCTS ||--o{ STORE_INVENTORIES : "almacenado por sucursal"
    PRODUCTS ||--o{ INVENTORY_LEDGER : "trazabilidad por SKU"
    PRODUCTS ||--o{ SALE_ITEMS : "vendido en"

    CASH_REGISTER_SESSIONS ||--o{ CASH_MOVEMENTS : "entradas/salidas manuales"
    CASH_REGISTER_SESSIONS ||--o{ SALES : "agrupa ventas del turno"

    SALES ||--|{ SALE_ITEMS : "contiene lineas"
    SALES ||--|{ SALE_PAYMENTS : "desglosa pagos"

    STORES {
        uuid Id PK
        string Code UK "T1 | T2"
        string Name "Tienda 1 - Centro | Tienda 2 - Norte"
        string FolioPrefix UK "T1- | T2-"
        int NextFolioNumber "Contador secuencial atómico"
        boolean IsActive
    }

    PRODUCTS {
        uuid Id PK
        string Sku UK
        string Name
        string Category
        decimal CostPrice
        decimal SalePrice
        boolean IsActive
    }

    STORE_INVENTORIES {
        uuid Id PK
        uuid StoreId FK
        uuid ProductId FK
        int QuantityOnHand "CHECK >= 0"
        int ReorderPoint
        uint Version "xmin (Optimistic Concurrency)"
    }

    INVENTORY_LEDGER {
        uuid Id PK
        uuid StoreId FK
        uuid ProductId FK
        string MovementType "InitialSeed | Restock | SaleDeduction | SaleCancellationRestock | Adjustment"
        int QuantityDelta
        int BalanceBefore
        int BalanceAfter
        string ReferenceType
        uuid ReferenceId
        string ReferenceFolio
        datetimeoffset CreatedAt
    }

    SALES {
        uuid Id PK
        uuid StoreId FK
        uuid CashRegisterSessionId FK
        string Folio UK "T1-000001"
        string Status "Completed | Cancelled"
        string PaymentMethod "Cash | Card | Transfer | Mixed"
        decimal TotalAmount
        decimal TotalCost
        decimal AmountPaid
        decimal ChangeAmount
        datetimeoffset CreatedAt
        datetimeoffset CancelledAt
    }

    SALE_ITEMS {
        uuid Id PK
        uuid SaleId FK
        uuid StoreId FK
        uuid ProductId FK
        string Sku
        string ProductName
        int Quantity
        decimal UnitPrice
        decimal UnitCost
        decimal LineTotal
        decimal LineProfit
    }

    SALE_PAYMENTS {
        uuid Id PK
        uuid SaleId FK
        uuid StoreId FK
        string Method "Cash | Card | Transfer"
        decimal Amount
        decimal TenderedAmount
        string Reference
    }

    CASH_REGISTER_SESSIONS {
        uuid Id PK
        uuid StoreId FK
        string Status "Open | Closed"
        decimal OpeningBalance
        decimal ExpectedCash
        decimal ActualCountedCash
        decimal Difference
        uint Version "xmin"
    }

    CASH_MOVEMENTS {
        uuid Id PK
        uuid CashRegisterSessionId FK
        uuid StoreId FK
        string Type "CashIn | CashOut"
        decimal Amount
        string Reason
        datetimeoffset CreatedAt
    }
```

### Reglas clave de integridad en base de datos
- **`StoreInventory` (`xmin`):** Columna del sistema PostgreSQL `xmin` mapeada como token de concurrencia optimista (`IsRowVersion()`) junto con índice único `(StoreId, ProductId)` y restricción `CHECK (QuantityOnHand >= 0)`.
- **`InventoryLedger` (Kardex Inmutable):** Registro append-only de cada variación de inventario; almacena saldo previo, delta, saldo posterior, tipo de movimiento, folio de referencia y `StoreId`.
- **`CashRegisterSession`:** Índice único filtrado en PostgreSQL garantizando como máximo **una** sesión en estado `Open` por `StoreId` simultáneamente.

---

## 4. Flujos Transaccionales Críticos

### A. Flujo de Venta Atómica (`POST /api/sales`)

```mermaid
sequenceDiagram
    actor Cajero as Cajero (POS UI)
    participant API as SaleEndpoints / SaleService
    participant DB as PostgreSQL (Tx Explícita)

    Cajero->>API: POST /api/sales (storeId, items[], paymentMethod, payments[])
    API->>API: Valida ítems, consolida SKUs repetidos y valida pagos/cambio
    API->>DB: BEGIN TRANSACTION
    API->>DB: Incrementa atómicamente Store.NextFolioNumber -> Folio (T1-000003)
    API->>DB: Lee StoreInventories (con xmin) exclusivos de storeId

    alt Stock insuficiente en la sucursal
        API->>DB: ROLLBACK TRANSACTION
        API-->>Cajero: HTTP 409 Conflict (indica SKU afectado, disponible vs solicitado)
    else Stock suficiente
        API->>DB: Descuenta QuantityOnHand en StoreInventories
        API->>DB: Inserta Sale + SaleItems + SalePayments (vincula CashRegisterSession abierta si existe)
        API->>DB: Inserta registros en InventoryLedger (SaleDeduction)
        API->>DB: SaveChangesAsync() (verifica xmin)
        alt DbUpdateConcurrencyException (colisión concurrente sobre mismo SKU)
            API->>DB: ROLLBACK TRANSACTION
            API-->>Cajero: HTTP 409 Conflict (indica SKU afectado por concurrencia)
        else Éxito
            API->>DB: COMMIT TRANSACTION
            API-->>Cajero: HTTP 201 Created (Ticket con Folio y cambio)
        end
    end
```

### B. Flujo de Cancelación con Reintegro (`POST /api/sales/{id}/cancel`)
1. Inicia transacción explícita en PostgreSQL.
2. Verifica que el ticket exista y no esté ya en estado `Cancelled` (si ya fue cancelado devuelve `409 Conflict`).
3. Cambia `Sale.Status = Cancelled`, guarda `CancelledAt` y `CancellationReason`.
4. Por cada `SaleItem`, incrementa `StoreInventory.QuantityOnHand` en la sucursal de origen (`Sale.StoreId`) usando `xmin` y registra un movimiento `SaleCancellationRestock` en `InventoryLedger` con el folio original.
5. Si el ticket tuvo pagos en efectivo (`Cash` o parte `Cash` en `Mixed`):
   - Si pertenecía a una sesión de caja aún abierta (`Open`), al pasar la venta a `Cancelled` deja de sumar al efectivo esperado del turno.
   - Si pertenecía a una sesión ya cerrada (o sin sesión) y actualmente existe un turno `Open` en esa sucursal, registra un movimiento `CashOut` automático por concepto de reembolso de ticket.
6. Confirma la transacción (`COMMIT`).

### C. Arqueo de Caja (`POST /api/cash-registers/{id}/close`)
Calcula el efectivo esperado en caja durante el turno:
$$\text{ExpectedCash} = \text{OpeningBalance} + \text{CashSalesTotal} + \text{ManualCashInTotal} - \text{ManualCashOutTotal}$$
Y calcula la diferencia de arqueo:
$$\text{Difference} = \text{ActualCountedCash} - \text{ExpectedCash}$$

---

## 5. Endpoints Principales de la API

Todos los endpoints están documentados en Swagger/OpenAPI (`/swagger`).

| Módulo | Método y Ruta | Descripción |
| :--- | :--- | :--- |
| **Stores** | `GET /api/stores` | Lista todas las sucursales activas (`Tienda 1 - Centro`, `Tienda 2 - Norte`). |
| **Stores** | `GET /api/stores/{id}` | Obtiene el detalle de una sucursal específica. |
| **Products** | `GET /api/products?storeId=&search=&category=` | Lista el catálogo; si recibe `storeId`, adjunta el stock de esa sucursal. |
| **Products** | `POST /api/products` | Crea un producto nuevo en catálogo e inicializa su registro de inventario en todas las sucursales. |
| **Products** | `PUT /api/products/{id}` | Actualiza nombre, categoría, costo de compra o precio de venta. |
| **Inventory** | `GET /api/inventory?storeId=&search=&lowStockOnly=` | Consulta existencias exclusivas de una sucursal. |
| **Inventory** | `POST /api/inventory/restock` | Reabastece stock de un SKU en una sucursal y registra `Restock` en `InventoryLedger`. |
| **Inventory** | `POST /api/inventory/adjust` | Realiza ajuste manual de inventario en una sucursal y registra `Adjustment` en `InventoryLedger`. |
| **Inventory** | `GET /api/inventory/ledger?storeId=&productId=&limit=` | Consulta el kardex inmutable (`InventoryLedger`) filtrado por sucursal. |
| **Sales** | `GET /api/sales?storeId=&status=&search=` | Lista historial de tickets por sucursal con detalle de ítems y pagos. |
| **Sales** | `GET /api/sales/{id}` | Obtiene el detalle completo de un ticket para vista/impresión. |
| **Sales** | `POST /api/sales` | Confirma una venta en transacción explícita con `xmin` (devuelve `409 Conflict` con SKU si falta stock). |
| **Sales** | `POST /api/sales/{id}/cancel` | Anula el ticket, reintegra el stock a su sucursal y registra `SaleCancellationRestock` en `InventoryLedger`. |
| **CashRegister** | `GET /api/cash-registers/current?storeId=` | Consulta el turno `Open` de la sucursal y su efectivo esperado en tiempo real. |
| **CashRegister** | `GET /api/cash-registers?storeId=` | Historial de turnos y arqueos cerrados por sucursal. |
| **CashRegister** | `POST /api/cash-registers/open` | Abre turno de caja con fondo inicial para un `StoreId`. |
| **CashRegister** | `POST /api/cash-registers/{id}/movements` | Registra entrada (`CashIn`) o salida (`CashOut`) manual en un turno abierto. |
| **CashRegister** | `POST /api/cash-registers/{id}/close` | Realiza el corte de caja calculando esperado vs contado físico y guardando la diferencia. |
| **Analytics** | `GET /api/analytics/summary?storeId=&from=&to=` | Devuelve ventas brutas, utilidad neta (`PrecioVenta - CostoCompra`), ticket promedio, desglose por método de pago, top productos y comparativa por tienda. |
| **System** | `GET /health` | Verifica disponibilidad del servicio `OmniPOS.Api` (retorna HTTP `200 OK` en desarrollo y producción). |

---

## 6. Despliegue en Producción (Railway + Netlify)

El backend `OmniPOS.Api` está preparado para desplegarse como contenedor independiente en **Railway** conectado a una instancia administrada de **PostgreSQL**, manteniendo compatibilidad total con `appsettings.Development.json` en desarrollo local.

### Contenedor Docker Multi-Etapa (`./Dockerfile` y `./.dockerignore`)
1. **Etapa `build` (`mcr.microsoft.com/dotnet/sdk:8.0`):** Copia `backend/OmniPOS.Api/OmniPOS.Api.csproj`, ejecuta `dotnet restore`, copia el código fuente de `backend/` y publica en modo `Release` hacia `/app/publish` (`/p:UseAppHost=false`).
2. **Etapa `final` (`mcr.microsoft.com/dotnet/aspnet:8.0`):** Copia `/app/publish` en `/app`, configura `ENV ASPNETCORE_URLS=http://+:${PORT:-8080}` y arranca con `ENTRYPOINT ["dotnet", "OmniPOS.Api.dll"]`.
3. **Contexto limpio (`.dockerignore`):** Excluye `bin/`, `obj/`, `node_modules/`, `.git/`, `.vs/`, artefactos de frontend (`frontend/dist/`, `frontend/.vite/`) y archivos `.env`.

### Variables de Entorno en Railway

| Variable | Obligatoria | Comportamiento en `Program.cs` | Respaldo Local |
| :--- | :--- | :--- | :--- |
| **`DATABASE_URL`** | Sí (Prod) | Si existe en formato URI (`postgresql://user:pass@host:port/db` o `postgres://...`), se convierte automáticamente al formato clave-valor de `Npgsql` (`Host=...;Port=...;Database=...;Username=...;Password=...;SSL Mode=Require;Trust Server Certificate=true`). | `ConnectionStrings:DefaultConnection` (`appsettings.json`) |
| **`PORT`** | Inyectada por Railway | Kestrel escucha dinámicamente en `http://+:{PORT}` (combinando `ENV ASPNETCORE_URLS=http://+:${PORT:-8080}` y lectura directa de `PORT` al iniciar). | `8080` en Docker / `launchSettings.json` (`5050`) local |
| **`FRONTEND_URL`** | Sí (Prod) | Orígenes permitidos en la política CORS `FrontendPolicy` (`AllowAnyHeader()`, `AllowAnyMethod()`). Soporta múltiples orígenes separados por coma y normaliza barras finales. | `Cors:AllowedOrigins` / `http://localhost:5173` |

### Arranque Automático y Healthcheck
- **Migraciones y Seed al Arrancar:** Al iniciar (controlado por `Database:AutoMigrateAndSeed`, activo por defecto en `true`), `Program.cs` abre un `IServiceScope`, ejecuta `db.Database.MigrateAsync()` sobre PostgreSQL e invoca `DbSeeder.SeedAsync(db)` de forma idempotente para garantizar el esquema y las sucursales iniciales (`Tienda 1 - Centro` y `Tienda 2 - Norte`).
- **Healthcheck (`GET /health`):** Activo en producción sin autenticación ni redirección HTTPS forzada, retornando HTTP `200 OK` para la validación de salud del contenedor en Railway.

### Despliegue del Frontend en Netlify (SPA / PWA)
- **Variable de entorno `VITE_API_URL`:** Toda la capa HTTP del frontend (`storesApi`, `productsApi`, `inventoryApi`, `salesApi`, `cashRegisterApi` y `analyticsApi`) consume `apiFetch` en `frontend/src/api/client.ts`, que centraliza `API_BASE_URL = (import.meta.env.VITE_API_URL || 'http://localhost:5050').replace(/\/$/, '')` (tipada en `frontend/src/vite-env.d.ts` y documentada en `frontend/.env.example`).
- **Configuración de producción:** `frontend/.env.production` fija `VITE_API_URL` hacia el servicio de Railway (`https://omnipos-production-c4cee551.up.railway.app`, sin `/` final). Debido a que `.gitignore` excluye `.env.*`, en despliegues desde Git en Netlify se debe definir también `VITE_API_URL` en las variables de entorno del sitio en Netlify (y registrar la URL de Netlify en `FRONTEND_URL` del backend en Railway para CORS).
- **Enrutamiento SPA (`frontend/public/_redirects`):** Define `/*    /index.html   200` (archivo sin extensión `.txt`). Al ejecutar `npm run build` (`tsc -b && vite build`) dentro de `frontend/`, Vite genera `frontend/dist/index.html` y copia `_redirects` a `frontend/dist/_redirects` para evitar errores 404 al recargar rutas en Netlify.

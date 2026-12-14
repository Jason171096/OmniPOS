using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Features.CashRegister;
using OmniPOS.Api.Features.Categories;
using OmniPOS.Api.Features.Inventory;
using OmniPOS.Api.Features.Products;
using OmniPOS.Api.Features.Sales;
using OmniPOS.Api.Features.Stores;

namespace OmniPOS.Api.Infrastructure.Persistence;

public static class DbSeeder
{
    private static readonly Guid Store1Id = Guid.Parse("11111111-1111-1111-1111-111111111101");
    private static readonly Guid Store2Id = Guid.Parse("22222222-2222-2222-2222-222222222202");

    public static async Task SeedAsync(OmniPosDbContext db, CancellationToken ct = default)
    {
        if (await db.Stores.AnyAsync(ct))
        {
            return;
        }

        var baseTime = DateTimeOffset.UtcNow.AddDays(-1);

        var store1 = new Store
        {
            Id = Store1Id,
            Code = "T1",
            Name = "Tienda 1 - Centro",
            FolioPrefix = "T1-",
            NextFolioNumber = 3,
            Address = "Av. Juárez 120, Col. Centro",
            Phone = "55-1001-2001",
            IsActive = true,
            CreatedAt = baseTime
        };

        var store2 = new Store
        {
            Id = Store2Id,
            Code = "T2",
            Name = "Tienda 2 - Norte",
            FolioPrefix = "T2-",
            NextFolioNumber = 3,
            Address = "Blvd. Norte 845, Parque Industrial",
            Phone = "55-2002-3002",
            IsActive = true,
            CreatedAt = baseTime
        };

        db.Stores.AddRange(store1, store2);

        var categorySpecs = new (Guid Id, string Name)[]
        {
            (Guid.Parse("bbbb0001-0000-0000-0000-000000000001"), "Accesorios"),
            (Guid.Parse("bbbb0002-0000-0000-0000-000000000002"), "Cafetería"),
            (Guid.Parse("bbbb0003-0000-0000-0000-000000000003"), "Consumibles"),
            (Guid.Parse("bbbb0004-0000-0000-0000-000000000004"), "Hardware POS"),
            (Guid.Parse("bbbb0005-0000-0000-0000-000000000005"), "Lifestyle"),
            (Guid.Parse("bbbb0006-0000-0000-0000-000000000006"), "Papelería"),
            (Guid.Parse("bbbb0007-0000-0000-0000-000000000007"), "Periféricos"),
        };

        var categoriesByName = new Dictionary<string, Category>(StringComparer.OrdinalIgnoreCase);
        foreach (var catSpec in categorySpecs)
        {
            var category = new Category
            {
                Id = catSpec.Id,
                Name = catSpec.Name,
                IsActive = true,
                CreatedAt = baseTime
            };
            categoriesByName[catSpec.Name] = category;
            db.Categories.Add(category);
        }

        var productSpecs = new (Guid Id, string Sku, string Name, string Category, decimal Cost, decimal Price, int T1SeedQty, int T2SeedQty, int Reorder)[]
        {
            (Guid.Parse("aaaa0001-0000-0000-0000-000000000001"), "SKU-1001", "Café Espresso Grano 1kg", "Cafetería", 210m, 340m, 24, 15, 5),
            (Guid.Parse("aaaa0002-0000-0000-0000-000000000002"), "SKU-1002", "Rollo Térmico 80mm (Pack x5)", "Consumibles", 85m, 150m, 40, 22, 8),
            (Guid.Parse("aaaa0003-0000-0000-0000-000000000003"), "SKU-1003", "Mouse Inalámbrico Ergonómico", "Periféricos", 190m, 320m, 14, 9, 4),
            (Guid.Parse("aaaa0004-0000-0000-0000-000000000004"), "SKU-1004", "Lector Código de Barras USB", "Hardware POS", 520m, 890m, 2, 16, 4),
            (Guid.Parse("aaaa0005-0000-0000-0000-000000000005"), "SKU-1005", "Teclado Mecánico Compacto", "Periféricos", 640m, 1090m, 9, 4, 3),
            (Guid.Parse("aaaa0006-0000-0000-0000-000000000006"), "SKU-1006", "Hub USB-C Multipuerto 6-en-1", "Accesorios", 310m, 550m, 5, 19, 5),
            (Guid.Parse("aaaa0007-0000-0000-0000-000000000007"), "SKU-1007", "Termo Acero Inoxidable 500ml", "Lifestyle", 145m, 280m, 18, 3, 5),
            (Guid.Parse("aaaa0008-0000-0000-0000-000000000008"), "SKU-1008", "Libreta Ejecutiva A5 Pasta Dura", "Papelería", 75m, 145m, 30, 14, 6),
            (Guid.Parse("aaaa0009-0000-0000-0000-000000000009"), "SKU-1009", "Cable USB-C Carga Rápida 2m", "Accesorios", 68m, 139m, 3, 25, 6),
            (Guid.Parse("aaaa0010-0000-0000-0000-000000000010"), "SKU-1010", "Base Metálica para Tablet POS", "Hardware POS", 410m, 720m, 7, 11, 3)
        };

        var products = new Dictionary<Guid, Product>();
        var inventories = new Dictionary<(Guid StoreId, Guid ProductId), StoreInventory>();

        foreach (var spec in productSpecs)
        {
            var category = categoriesByName[spec.Category];
            var product = new Product
            {
                Id = spec.Id,
                Sku = spec.Sku,
                Name = spec.Name,
                Description = $"Artículo de catálogo {spec.Category}",
                CategoryId = category.Id,
                CostPrice = spec.Cost,
                SalePrice = spec.Price,
                IsActive = true,
                CreatedAt = baseTime,
                UpdatedAt = baseTime
            };
            products[product.Id] = product;
            db.Products.Add(product);

            var inv1 = new StoreInventory
            {
                Id = Guid.NewGuid(),
                StoreId = Store1Id,
                ProductId = spec.Id,
                QuantityOnHand = spec.T1SeedQty,
                ReorderPoint = spec.Reorder,
                UpdatedAt = baseTime
            };
            var inv2 = new StoreInventory
            {
                Id = Guid.NewGuid(),
                StoreId = Store2Id,
                ProductId = spec.Id,
                QuantityOnHand = spec.T2SeedQty,
                ReorderPoint = spec.Reorder,
                UpdatedAt = baseTime
            };

            inventories[(Store1Id, spec.Id)] = inv1;
            inventories[(Store2Id, spec.Id)] = inv2;
            db.StoreInventories.AddRange(inv1, inv2);

            db.InventoryLedger.AddRange(
                new InventoryLedger
                {
                    Id = Guid.NewGuid(),
                    StoreId = Store1Id,
                    ProductId = spec.Id,
                    MovementType = InventoryMovementType.InitialSeed,
                    QuantityDelta = spec.T1SeedQty,
                    BalanceBefore = 0,
                    BalanceAfter = spec.T1SeedQty,
                    ReferenceType = "Seed",
                    ReferenceFolio = "SEED-T1",
                    Notes = "Carga inicial de inventario Tienda 1 - Centro",
                    CreatedBy = "Seed",
                    CreatedAt = baseTime
                },
                new InventoryLedger
                {
                    Id = Guid.NewGuid(),
                    StoreId = Store2Id,
                    ProductId = spec.Id,
                    MovementType = InventoryMovementType.InitialSeed,
                    QuantityDelta = spec.T2SeedQty,
                    BalanceBefore = 0,
                    BalanceAfter = spec.T2SeedQty,
                    ReferenceType = "Seed",
                    ReferenceFolio = "SEED-T2",
                    Notes = "Carga inicial de inventario Tienda 2 - Norte",
                    CreatedBy = "Seed",
                    CreatedAt = baseTime
                });
        }

        // Seed 1 historical closed cash register shift per store and 2 historical sales per store
        var shift1Id = Guid.Parse("cccc0001-0000-0000-0000-000000000001");
        var shift2Id = Guid.Parse("cccc0002-0000-0000-0000-000000000002");

        // Store 1 historical sales:
        // Sale T1-000001: 2x SKU-1001 ($680) + 1x SKU-1002 ($150) = $830 Cash (tendered $1000, change $170)
        // Sale T1-000002: 1x SKU-1005 ($1090) + 1x SKU-1006 ($550) = $1640 Mixed ($640 Cash + $1000 Card)
        var t1Sale1 = CreateSeededSale(
            Guid.Parse("dddd0001-0000-0000-0000-000000000001"),
            Store1Id,
            shift1Id,
            "T1-000001",
            PaymentMethod.Cash,
            "Ana López",
            baseTime.AddHours(2),
            [(products[productSpecs[0].Id], 2), (products[productSpecs[1].Id], 1)],
            [(PaymentMethod.Cash, 830m, 1000m, null)],
            inventories,
            db);

        var t1Sale2 = CreateSeededSale(
            Guid.Parse("dddd0002-0000-0000-0000-000000000002"),
            Store1Id,
            shift1Id,
            "T1-000002",
            PaymentMethod.Mixed,
            "Ana López",
            baseTime.AddHours(5),
            [(products[productSpecs[4].Id], 1), (products[productSpecs[5].Id], 1)],
            [(PaymentMethod.Cash, 640m, 640m, null), (PaymentMethod.Card, 1000m, 1000m, "VISA-4821")],
            inventories,
            db);

        // Store 2 historical sales:
        // Sale T2-000001: 2x SKU-1004 ($1780) = $1780 Card
        // Sale T2-000002: 3x SKU-1009 ($417) + 2x SKU-1008 ($290) = $707 Transfer
        var t2Sale1 = CreateSeededSale(
            Guid.Parse("dddd0003-0000-0000-0000-000000000003"),
            Store2Id,
            shift2Id,
            "T2-000001",
            PaymentMethod.Card,
            "Carlos Méndez",
            baseTime.AddHours(3),
            [(products[productSpecs[3].Id], 2)],
            [(PaymentMethod.Card, 1780m, 1780m, "MC-9032")],
            inventories,
            db);

        var t2Sale2 = CreateSeededSale(
            Guid.Parse("dddd0004-0000-0000-0000-000000000004"),
            Store2Id,
            shift2Id,
            "T2-000002",
            PaymentMethod.Transfer,
            "Carlos Méndez",
            baseTime.AddHours(6),
            [(products[productSpecs[8].Id], 3), (products[productSpecs[7].Id], 2)],
            [(PaymentMethod.Transfer, 707m, 707m, "SPEI-77410")],
            inventories,
            db);

        // Shift 1 closed yesterday: Opening 1500 + CashSales (830 + 640 = 1470) + ManualIn 200 - ManualOut 150 = Expected 3020
        var shift1 = new CashRegisterSession
        {
            Id = shift1Id,
            StoreId = Store1Id,
            OpenedBy = "Ana López",
            ClosedBy = "Ana López",
            Status = CashRegisterStatus.Closed,
            OpeningBalance = 1500m,
            CashSalesTotal = 1470m,
            CardSalesTotal = 1000m,
            TransferSalesTotal = 0m,
            ManualCashInTotal = 200m,
            ManualCashOutTotal = 150m,
            ExpectedCash = 3020m,
            ActualCountedCash = 3020m,
            Difference = 0m,
            ClosingNotes = "Cierre turno anterior sin diferencias",
            OpenedAt = baseTime.AddHours(1),
            ClosedAt = baseTime.AddHours(9)
        };

        var shift2 = new CashRegisterSession
        {
            Id = shift2Id,
            StoreId = Store2Id,
            OpenedBy = "Carlos Méndez",
            ClosedBy = "Carlos Méndez",
            Status = CashRegisterStatus.Closed,
            OpeningBalance = 1200m,
            CashSalesTotal = 0m,
            CardSalesTotal = 1780m,
            TransferSalesTotal = 707m,
            ManualCashInTotal = 0m,
            ManualCashOutTotal = 100m,
            ExpectedCash = 1100m,
            ActualCountedCash = 1095m,
            Difference = -5m,
            ClosingNotes = "Faltante menor de $5.00 en morralla",
            OpenedAt = baseTime.AddHours(1),
            ClosedAt = baseTime.AddHours(9)
        };

        db.CashRegisterSessions.AddRange(shift1, shift2);
        db.CashMovements.AddRange(
            new CashMovement
            {
                Id = Guid.NewGuid(),
                CashRegisterSessionId = shift1Id,
                StoreId = Store1Id,
                Type = CashMovementType.CashIn,
                Amount = 200m,
                Reason = "Ingreso de cambio fraccionario",
                CreatedBy = "Ana López",
                CreatedAt = baseTime.AddHours(1.5)
            },
            new CashMovement
            {
                Id = Guid.NewGuid(),
                CashRegisterSessionId = shift1Id,
                StoreId = Store1Id,
                Type = CashMovementType.CashOut,
                Amount = 150m,
                Reason = "Pago de mensajería local",
                CreatedBy = "Ana López",
                CreatedAt = baseTime.AddHours(4)
            },
            new CashMovement
            {
                Id = Guid.NewGuid(),
                CashRegisterSessionId = shift2Id,
                StoreId = Store2Id,
                Type = CashMovementType.CashOut,
                Amount = 100m,
                Reason = "Compra de insumos de limpieza",
                CreatedBy = "Carlos Méndez",
                CreatedAt = baseTime.AddHours(5)
            });

        db.Sales.AddRange(t1Sale1, t1Sale2, t2Sale1, t2Sale2);

        await db.SaveChangesAsync(ct);
    }

    private static Sale CreateSeededSale(
        Guid saleId,
        Guid storeId,
        Guid shiftId,
        string folio,
        PaymentMethod primaryMethod,
        string cashierName,
        DateTimeOffset createdAt,
        (Product Product, int Qty)[] items,
        (PaymentMethod Method, decimal Amount, decimal Tendered, string? Ref)[] payments,
        Dictionary<(Guid StoreId, Guid ProductId), StoreInventory> inventories,
        OmniPosDbContext db)
    {
        var subtotal = items.Sum(x => x.Product.SalePrice * x.Qty);
        var totalCost = items.Sum(x => x.Product.CostPrice * x.Qty);
        var amountPaid = payments.Sum(p => p.Tendered);
        var change = amountPaid - subtotal;

        var sale = new Sale
        {
            Id = saleId,
            StoreId = storeId,
            CashRegisterSessionId = shiftId,
            Folio = folio,
            Status = SaleStatus.Completed,
            PaymentMethod = primaryMethod,
            Subtotal = subtotal,
            TaxAmount = 0m,
            TotalAmount = subtotal,
            TotalCost = totalCost,
            AmountPaid = amountPaid,
            ChangeAmount = change,
            CashierName = cashierName,
            CreatedAt = createdAt
        };

        foreach (var (product, qty) in items)
        {
            var inv = inventories[(storeId, product.Id)];
            var before = inv.QuantityOnHand;
            inv.QuantityOnHand -= qty;
            inv.UpdatedAt = createdAt;

            sale.Items.Add(new SaleItem
            {
                Id = Guid.NewGuid(),
                SaleId = saleId,
                StoreId = storeId,
                ProductId = product.Id,
                Sku = product.Sku,
                ProductName = product.Name,
                Quantity = qty,
                UnitPrice = product.SalePrice,
                UnitCost = product.CostPrice,
                LineTotal = product.SalePrice * qty,
                LineProfit = (product.SalePrice - product.CostPrice) * qty
            });

            db.InventoryLedger.Add(new InventoryLedger
            {
                Id = Guid.NewGuid(),
                StoreId = storeId,
                ProductId = product.Id,
                MovementType = InventoryMovementType.SaleDeduction,
                QuantityDelta = -qty,
                BalanceBefore = before,
                BalanceAfter = inv.QuantityOnHand,
                ReferenceType = "Sale",
                ReferenceId = saleId,
                ReferenceFolio = folio,
                Notes = $"Venta semilla ({folio})",
                CreatedBy = cashierName,
                CreatedAt = createdAt
            });
        }

        foreach (var (method, amount, tendered, reference) in payments)
        {
            sale.Payments.Add(new SalePayment
            {
                Id = Guid.NewGuid(),
                SaleId = saleId,
                StoreId = storeId,
                Method = method,
                Amount = amount,
                TenderedAmount = tendered,
                Reference = reference,
                CreatedAt = createdAt
            });
        }

        return sale;
    }
}

using Microsoft.EntityFrameworkCore;
using OmniPOS.Api.Common;
using OmniPOS.Api.Features.CashRegister;
using OmniPOS.Api.Features.Inventory;
using OmniPOS.Api.Features.Sales;
using OmniPOS.Api.Infrastructure.Persistence;
using Xunit;

namespace OmniPOS.Tests;

public sealed class SalePaymentsAndModelTests
{
    [Fact]
    public void ResolvePayments_CashWithChange_AppliesExactTotalAndComputesChange()
    {
        var result = SaleService.ResolvePayments(
            PaymentMethod.Cash,
            [new CreateSalePaymentRequest(PaymentMethod.Cash, 340m, 500m)],
            totalAmount: 340m);

        Assert.Equal(500m, result.TotalTendered);
        Assert.Equal(160m, result.ChangeAmount);
        var line = Assert.Single(result.Lines);
        Assert.Equal(PaymentMethod.Cash, line.Method);
        Assert.Equal(340m, line.AppliedAmount);
        Assert.Equal(500m, line.TenderedAmount);
    }

    [Fact]
    public void ResolvePayments_MixedCashAndCard_ComputesChangeFromCashComponentOnly()
    {
        var result = SaleService.ResolvePayments(
            PaymentMethod.Mixed,
            [
                new CreateSalePaymentRequest(PaymentMethod.Card, 200m, 200m, "VISA-1234"),
                new CreateSalePaymentRequest(PaymentMethod.Cash, 150m, 150m)
            ],
            totalAmount: 300m);

        Assert.Equal(350m, result.TotalTendered);
        Assert.Equal(50m, result.ChangeAmount);

        var cardLine = result.Lines.Single(l => l.Method == PaymentMethod.Card);
        var cashLine = result.Lines.Single(l => l.Method == PaymentMethod.Cash);
        Assert.Equal(200m, cardLine.AppliedAmount);
        Assert.Equal(100m, cashLine.AppliedAmount);
        Assert.Equal(150m, cashLine.TenderedAmount);
    }

    [Fact]
    public void ResolvePayments_CardOverpayment_ThrowsValidationException()
    {
        var ex = Assert.Throws<ValidationDomainException>(() =>
            SaleService.ResolvePayments(
                PaymentMethod.Card,
                [new CreateSalePaymentRequest(PaymentMethod.Card, 400m)],
                totalAmount: 300m));

        Assert.Contains("exceder", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolvePayments_InsufficientPayment_ThrowsValidationException()
    {
        var ex = Assert.Throws<ValidationDomainException>(() =>
            SaleService.ResolvePayments(
                PaymentMethod.Mixed,
                [
                    new CreateSalePaymentRequest(PaymentMethod.Card, 100m),
                    new CreateSalePaymentRequest(PaymentMethod.Transfer, 150m)
                ],
                totalAmount: 300m));

        Assert.Contains("menor", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DbContext_ConfiguresXminOptimisticConcurrencyOnStoreInventoryAndCashRegister()
    {
        var options = new DbContextOptionsBuilder<OmniPosDbContext>()
            .UseNpgsql("Host=localhost;Database=omnipos_design;Username=postgres;Password=postgres")
            .Options;

        using var db = new OmniPosDbContext(options);

        var invVersion = db.Model.FindEntityType(typeof(StoreInventory))?.FindProperty(nameof(StoreInventory.Version));
        Assert.NotNull(invVersion);
        Assert.True(invVersion!.IsConcurrencyToken);
        Assert.Equal("xmin", invVersion.GetColumnName());

        var cashVersion = db.Model.FindEntityType(typeof(CashRegisterSession))?.FindProperty(nameof(CashRegisterSession.Version));
        Assert.NotNull(cashVersion);
        Assert.True(cashVersion!.IsConcurrencyToken);
        Assert.Equal("xmin", cashVersion.GetColumnName());
    }
}

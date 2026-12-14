using OmniPOS.Api.Features.Analytics;
using OmniPOS.Api.Features.CashRegister;
using OmniPOS.Api.Features.Categories;
using OmniPOS.Api.Features.Inventory;
using OmniPOS.Api.Features.Products;
using OmniPOS.Api.Features.Sales;
using OmniPOS.Api.Features.Stores;

namespace OmniPOS.Api.Common;

public static class EndpointExtensions
{
    public static IEndpointRouteBuilder MapOmniPosEndpoints(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapStoreEndpoints();
        api.MapCategoryEndpoints();
        api.MapProductEndpoints();
        api.MapInventoryEndpoints();
        api.MapSaleEndpoints();
        api.MapCashRegisterEndpoints();
        api.MapAnalyticsEndpoints();

        return app;
    }
}

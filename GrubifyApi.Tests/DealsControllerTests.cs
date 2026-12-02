using GrubifyApi.Controllers;
using GrubifyApi.Models;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace GrubifyApi.Tests;

public class DealsControllerTests
{
    [Fact]
    public void RepeatedRequestsKeepPromoBannerCacheBoundedAndReturnTheSameDeals()
    {
        var controller = new DealsController();
        var expectedDeals = GetDeals(controller.GetHotDeals());

        Assert.Equal(expectedDeals.Count, DealsController.CachedPromoBannerCount);

        for (var request = 0; request < 20; request++)
        {
            var actualDeals = GetDeals(controller.GetHotDeals());

            Assert.Equal(
                expectedDeals.Select(ToDealSnapshot),
                actualDeals.Select(ToDealSnapshot));
            Assert.Equal(expectedDeals.Count, DealsController.CachedPromoBannerCount);
        }
    }

    private static List<Deal> GetDeals(ActionResult<IEnumerable<Deal>> result)
    {
        var response = Assert.IsType<OkObjectResult>(result.Result);
        return Assert.IsAssignableFrom<IEnumerable<Deal>>(response.Value).ToList();
    }

    private static (int Id, string Headline, int DiscountPercent, decimal DealPrice, int FoodItemId)
        ToDealSnapshot(Deal deal) =>
        (deal.Id, deal.Headline, deal.DiscountPercent, deal.DealPrice, deal.FoodItem.Id);
}

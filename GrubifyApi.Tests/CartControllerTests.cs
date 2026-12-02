using GrubifyApi.Controllers;
using GrubifyApi.Configuration;
using GrubifyApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Xunit;

namespace GrubifyApi.Tests;

public class CartControllerTests
{
    [Fact]
    public void AddItemAfterRemovalKeepsIdsUniqueAndTargetsTheReturnedItem()
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController();
        var firstItem = GetCart(controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 1,
            Quantity = 1
        })).Items.Single();
        var secondItem = GetCart(controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 2,
            Quantity = 2
        })).Items.Single(item => item.FoodItemId == 2);

        GetCart(controller.RemoveItemFromCart(userId, firstItem.Id));
        var addedItem = GetCart(controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 3,
            Quantity = 3
        })).Items.Single(item => item.FoodItemId == 3);

        Assert.NotEqual(secondItem.Id, addedItem.Id);
        Assert.NotEqual(firstItem.Id, addedItem.Id);

        var updatedCart = GetCart(controller.UpdateCartItem(userId, addedItem.Id, new UpdateCartItemRequest
        {
            Quantity = 5
        }));

        Assert.Equal(5, updatedCart.Items.Single(item => item.Id == addedItem.Id).Quantity);
        Assert.Equal(2, updatedCart.Items.Single(item => item.Id == secondItem.Id).Quantity);

        var remainingCart = GetCart(controller.RemoveItemFromCart(userId, addedItem.Id));
        Assert.Equal(secondItem.Id, Assert.Single(remainingCart.Items).Id);
    }

    [Fact]
    public void AddItemToCartReturnsBadRequestForUnknownFoodItem()
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController();

        var result = controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 999,
            Quantity = 1
        });

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddItemToCartReturnsBadRequestForNonpositiveQuantity(int quantity)
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController();

        var result = controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 1,
            Quantity = quantity
        });

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public void AddItemToCartAcceptsValidFoodItemAndPositiveQuantity()
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController();
        var result = controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 1,
            Quantity = 2
        });

        Assert.IsType<OkObjectResult>(result.Result);
        var item = Assert.Single(GetCart(result).Items);
        Assert.Equal(1, item.FoodItemId);
        Assert.Equal(2, item.Quantity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void UpdateCartItemRejectsNonpositiveQuantityWithoutChangingCart(int quantity)
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController(rejectNonpositiveUpdates: true);
        var item = GetCart(controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 1,
            Quantity = 2
        })).Items.Single();

        var result = controller.UpdateCartItem(userId, item.Id, new UpdateCartItemRequest
        {
            Quantity = quantity
        });

        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Equal(2, GetCart(controller.GetCart(userId)).Items.Single().Quantity);
    }

    [Fact]
    public void UpdateCartItemAcceptsPositiveQuantityWhenValidationIsEnabled()
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController(rejectNonpositiveUpdates: true);
        var item = GetCart(controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 1,
            Quantity = 2
        })).Items.Single();

        var result = controller.UpdateCartItem(userId, item.Id, new UpdateCartItemRequest
        {
            Quantity = 5
        });

        Assert.Equal(5, GetCart(result).Items.Single().Quantity);
    }

    [Fact]
    public void UpdateCartItemKeepsPreviousBehaviorWhenValidationFlagIsDisabled()
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController();
        var item = GetCart(controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 1,
            Quantity = 2
        })).Items.Single();

        var result = controller.UpdateCartItem(userId, item.Id, new UpdateCartItemRequest
        {
            Quantity = 0
        });

        Assert.Equal(0, GetCart(result).Items.Single().Quantity);
    }

    private static CartController CreateController(bool rejectNonpositiveUpdates = false)
    {
        return new CartController(Options.Create(new CartFeatureFlags
        {
            RejectNonpositiveCartItemUpdates = rejectNonpositiveUpdates
        }));
    }

    private static Cart GetCart(ActionResult<Cart> result)
    {
        var response = Assert.IsType<OkObjectResult>(result.Result);
        return Assert.IsType<Cart>(response.Value);
    }
}

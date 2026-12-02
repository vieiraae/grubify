using GrubifyApi.Controllers;
using GrubifyApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GrubifyApi.Tests;

public class CartControllerTests
{
    [Fact]
    public void AddItemAfterRemovalKeepsIdsUniqueAndTargetsTheReturnedItem()
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController(userId);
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
    public void AddItemToCartReturnsBadRequestForUnknownFoodItemWhenValidationIsEnabled()
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController(userId);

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
    public void AddItemToCartReturnsBadRequestForNonpositiveQuantityWhenValidationIsEnabled(int quantity)
    {
        var userId = Guid.NewGuid().ToString();
        var controller = CreateController(userId);

        var result = controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 1,
            Quantity = quantity
        });

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public void AddItemToCartKeepsValidationScopedToTheConfiguredOwner()
    {
        var ownerUserId = Guid.NewGuid().ToString();
        var controller = CreateController(ownerUserId);

        var result = controller.AddItemToCart(Guid.NewGuid().ToString(), new AddCartItemRequest
        {
            FoodItemId = 999,
            Quantity = 0
        });

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public void AddItemToCartPreservesExistingBehaviorWhenValidationIsDisabled()
    {
        var controller = CreateController(validationEnabled: false);
        var userId = Guid.NewGuid().ToString();

        var result = controller.AddItemToCart(userId, new AddCartItemRequest
        {
            FoodItemId = 999,
            Quantity = 0
        });

        Assert.IsType<OkObjectResult>(result.Result);
        var cart = GetCart(result);
        Assert.Equal(0, Assert.Single(cart.Items).Quantity);
        Assert.Equal(0, cart.Items[0].FoodItem.Id);
    }

    private static CartController CreateController(string? ownerUserId = null, bool validationEnabled = true)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["CartValidation:RejectInvalidItems"] = validationEnabled.ToString(),
                ["CartValidation:OwnerUserId"] = ownerUserId ?? string.Empty
            })
            .Build();

        return new CartController(configuration);
    }

    private static Cart GetCart(ActionResult<Cart> result)
    {
        var response = Assert.IsType<OkObjectResult>(result.Result);
        return Assert.IsType<Cart>(response.Value);
    }
}

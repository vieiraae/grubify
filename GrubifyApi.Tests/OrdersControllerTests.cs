using System.Text.Json;
using GrubifyApi.Controllers;
using GrubifyApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace GrubifyApi.Tests;

public class OrdersControllerTests
{
    [Fact]
    public void PlaceOrder_AllowsV2StandardPayment_WhenFeatureFlagIsEnabled()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");
        var previousConsoleOutput = Console.Out;
        using var output = new StringWriter();

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            Console.SetOut(output);
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["FeatureFlags:EnableV2StandardPayments"] = "true",
                    ["PaymentGateway:V2Url"] = "https://payment-gateway-prod.grubify.com/v2/process"
                })
                .Build();

            var controller = new OrdersController(configuration);
            var result = controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "v2-standard-payment",
                RestaurantId = 1,
                PaymentMethod = "card"
            });

            var createdResponse = Assert.IsType<CreatedAtActionResult>(result.Result);
            var createdOrder = Assert.IsType<Order>(createdResponse.Value);
            Assert.Equal("card", createdOrder.PaymentMethod);
            Assert.Contains("https://payment-gateway-prod.grubify.com/v2/process", output.ToString());
        }
        finally
        {
            Console.SetOut(previousConsoleOutput);
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public void PlaceOrder_PreservesV2PaymentFailure_WhenFeatureFlagIsDisabled()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");

            var controller = new OrdersController();
            var result = controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "v2-disabled-payment",
                RestaurantId = 1,
                PaymentMethod = "card"
            });

            var errorResponse = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(500, errorResponse.StatusCode);
            Assert.Equal("PAYMENT_ERROR", errorResponse.Value?.GetType().GetProperty("code")?.GetValue(errorResponse.Value));
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public void PlaceOrder_PreservesGrubifyPayFailure_WhenV2StandardPaymentsAreEnabled()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["FeatureFlags:EnableV2StandardPayments"] = "true",
                    ["PaymentGateway:V2Url"] = "https://payment-gateway-prod.grubify.com/v2/process"
                })
                .Build();

            var controller = new OrdersController(configuration);
            var result = controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "v2-grubify-pay",
                RestaurantId = 1,
                PaymentMethod = "grubify-pay"
            });

            var errorResponse = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(500, errorResponse.StatusCode);
            Assert.Equal("PAYMENT_ERROR", errorResponse.Value?.GetType().GetProperty("code")?.GetValue(errorResponse.Value));
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public void PlaceOrder_PersistsCustomerPhoneInCreatedAndRetrievedOrder()
    {
        const string customerPhone = "+1-555-0100";
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v1");
            var request = JsonSerializer.Deserialize<PlaceOrderRequest>(
                """
                {
                  "userId": "phone-regression",
                  "restaurantId": 1,
                  "items": [],
                  "deliveryAddress": "123 Main St, Anytown, 12345",
                  "customerPhone": "+1-555-0100",
                  "paymentMethod": "card",
                  "specialInstructions": ""
                }
                """,
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

            var controller = new OrdersController();
            var placeOrderResult = controller.PlaceOrder(request);
            var createdResponse = Assert.IsType<CreatedAtActionResult>(placeOrderResult.Result);
            var createdOrder = Assert.IsType<Order>(createdResponse.Value);

            Assert.Equal(customerPhone, createdOrder.CustomerPhone);

            var getOrderResult = controller.GetOrder(createdOrder.Id);
            var retrievedResponse = Assert.IsType<OkObjectResult>(getOrderResult.Result);
            var retrievedOrder = Assert.IsType<Order>(retrievedResponse.Value);

            Assert.Equal(customerPhone, retrievedOrder.CustomerPhone);
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }
}

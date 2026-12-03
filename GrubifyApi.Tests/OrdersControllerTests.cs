using System.Net;
using System.Text.Json;
using GrubifyApi.Controllers;
using GrubifyApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace GrubifyApi.Tests;

public class OrdersControllerTests
{
    [Fact]
    public async Task PlaceOrder_AllowsV2StandardPayment_WhenGatewayConfirmsPayment()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var handler = new StubPaymentGatewayHandler(HttpStatusCode.OK, """{"success":true}""");
            var controller = CreateController(enableV2Payments: true, handler);
            var result = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "v2-standard-payment",
                RestaurantId = 1,
                PaymentMethod = "card",
                Items =
                [
                    new CartItem
                    {
                        FoodItemId = 1,
                        FoodItem = new FoodItem { Id = 1, Price = 0.01m },
                        Quantity = 2
                    }
                ]
            });

            var createdResponse = Assert.IsType<CreatedAtActionResult>(result.Result);
            var createdOrder = Assert.IsType<Order>(createdResponse.Value);
            Assert.Equal("card", createdOrder.PaymentMethod);
            Assert.Equal(33.98m, createdOrder.SubTotal);
            Assert.Equal(2.7184m, createdOrder.Tax);
            Assert.Equal(2.99m, createdOrder.DeliveryFee);
            Assert.Equal(39.69m, createdOrder.Total);
            Assert.Equal(16.99m, createdOrder.Items.Single().FoodItem.Price);
            Assert.Equal("https://payment-gateway-prod.grubify.com/v2/process", handler.RequestUri?.ToString());
            Assert.Contains("\"amount\":39.69", handler.RequestBody);
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public async Task PlaceOrder_DoesNotCreateOrder_WhenGatewayDeclinesPayment()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var handler = new StubPaymentGatewayHandler(HttpStatusCode.OK, """{"success":false}""");
            var controller = CreateController(enableV2Payments: true, handler);
            var result = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "v2-disabled-payment",
                RestaurantId = 1,
                PaymentMethod = "card",
                Items = [new CartItem { FoodItemId = 1, Quantity = 1 }]
            });

            var errorResponse = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(500, errorResponse.StatusCode);
            Assert.Equal("PAYMENT_ERROR", errorResponse.Value?.GetType().GetProperty("code")?.GetValue(errorResponse.Value));
            Assert.Equal("https://payment-gateway-prod.grubify.com/v2/process", handler.RequestUri?.ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public async Task PlaceOrder_DoesNotCreateOrder_WhenGatewayReturnsFailureStatus()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var handler = new StubPaymentGatewayHandler(HttpStatusCode.PaymentRequired, """{"success":true}""");
            var controller = CreateController(enableV2Payments: true, handler);
            var result = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "v2-failed-status-payment",
                RestaurantId = 1,
                PaymentMethod = "card",
                Items = [new CartItem { FoodItemId = 1, Quantity = 1 }]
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
    public async Task PlaceOrder_RejectsEmptyItemsBeforePayment_WhenV2StandardPaymentsAreEnabled()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var handler = new StubPaymentGatewayHandler(HttpStatusCode.OK, """{"success":true}""");
            var controller = CreateController(enableV2Payments: true, handler);
            var result = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "v2-empty-order",
                RestaurantId = 1,
                PaymentMethod = "card",
                Items = []
            });

            Assert.IsType<BadRequestObjectResult>(result.Result);
            Assert.Null(handler.RequestUri);
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public async Task PlaceOrder_PreservesV2PaymentFailure_WhenFeatureFlagIsDisabled()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var handler = new StubPaymentGatewayHandler(HttpStatusCode.OK, """{"success":true}""");
            var controller = CreateController(enableV2Payments: false, handler);
            var result = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "v2-disabled-payment",
                RestaurantId = 1,
                PaymentMethod = "card"
            });

            var errorResponse = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(500, errorResponse.StatusCode);
            Assert.Equal("PAYMENT_ERROR", errorResponse.Value?.GetType().GetProperty("code")?.GetValue(errorResponse.Value));
            Assert.Null(handler.RequestUri);
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public async Task PlaceOrder_PreservesGrubifyPayFailure_WhenV2StandardPaymentsAreEnabled()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var handler = new StubPaymentGatewayHandler(HttpStatusCode.OK, """{"success":true}""");
            var controller = CreateController(enableV2Payments: true, handler);
            var result = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "v2-grubify-pay",
                RestaurantId = 1,
                PaymentMethod = "grubify-pay",
                Items = [new CartItem { FoodItemId = 1, Quantity = 1 }]
            });

            var errorResponse = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(500, errorResponse.StatusCode);
            Assert.Equal("PAYMENT_ERROR", errorResponse.Value?.GetType().GetProperty("code")?.GetValue(errorResponse.Value));
            Assert.Null(handler.RequestUri);
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public async Task PlaceOrder_AllowsGrubifyPay_WhenGatewayConfirmsPayment()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");
        const string gatewayUrl = "https://payments.example.com/v2/grubify-pay";

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var handler = new StubPaymentGatewayHandler(HttpStatusCode.OK, """{"success":true}""");
            var controller = CreateController(
                enableGrubifyPayPayments: true,
                handler: handler,
                grubifyPayUrl: gatewayUrl);
            var result = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "grubify-pay-confirmed",
                RestaurantId = 1,
                PaymentMethod = "grubify-pay",
                Items = [new CartItem { FoodItemId = 1, Quantity = 2 }]
            });

            var createdResponse = Assert.IsType<CreatedAtActionResult>(result.Result);
            var createdOrder = Assert.IsType<Order>(createdResponse.Value);
            Assert.Equal("grubify-pay", createdOrder.PaymentMethod);
            Assert.Equal(gatewayUrl, handler.RequestUri?.ToString());
            Assert.Contains("\"amount\":39.69", handler.RequestBody);
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public async Task PlaceOrder_ReturnsPaymentError_WhenGrubifyPayIsDeclined()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");
        const string gatewayUrl = "https://payments.example.com/v2/grubify-pay";

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var handler = new StubPaymentGatewayHandler(HttpStatusCode.OK, """{"success":false}""");
            var controller = CreateController(
                enableGrubifyPayPayments: true,
                handler: handler,
                grubifyPayUrl: gatewayUrl);
            var result = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "grubify-pay-declined",
                RestaurantId = 1,
                PaymentMethod = "grubify-pay",
                Items = [new CartItem { FoodItemId = 1, Quantity = 1 }]
            });

            var errorResponse = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(500, errorResponse.StatusCode);
            Assert.Equal("PAYMENT_ERROR", errorResponse.Value?.GetType().GetProperty("code")?.GetValue(errorResponse.Value));
            Assert.Equal(gatewayUrl, handler.RequestUri?.ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public async Task PlaceOrder_ReturnsPaymentError_WhenGrubifyPayGatewayRequestFails()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");
        const string gatewayUrl = "https://payments.example.com/v2/grubify-pay";

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v2");
            var handler = new StubPaymentGatewayHandler(
                HttpStatusCode.OK,
                """{"success":true}""",
                new HttpRequestException("Gateway unavailable"));
            var controller = CreateController(
                enableGrubifyPayPayments: true,
                handler: handler,
                grubifyPayUrl: gatewayUrl);
            var result = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "grubify-pay-request-failed",
                RestaurantId = 1,
                PaymentMethod = "grubify-pay",
                Items = [new CartItem { FoodItemId = 1, Quantity = 1 }]
            });

            var errorResponse = Assert.IsType<ObjectResult>(result.Result);
            Assert.Equal(500, errorResponse.StatusCode);
            Assert.Equal("PAYMENT_ERROR", errorResponse.Value?.GetType().GetProperty("code")?.GetValue(errorResponse.Value));
            Assert.Equal(gatewayUrl, handler.RequestUri?.ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    [Fact]
    public async Task PlaceOrder_PersistsCustomerPhoneInCreatedAndRetrievedOrder()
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

            var controller = CreateController();
            var placeOrderResult = await controller.PlaceOrder(request);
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

    [Fact]
    public async Task ScheduledStatusProgression_DoesNotChangeCancelledOrder()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v1");
            var controller = CreateController();
            var placeOrderResult = await controller.PlaceOrder(new PlaceOrderRequest
            {
                UserId = "cancelled-order-regression",
                PaymentMethod = "card"
            });
            var createdResponse = Assert.IsType<CreatedAtActionResult>(placeOrderResult.Result);
            var order = Assert.IsType<Order>(createdResponse.Value);
            var cancelOrderResult = controller.CancelOrder(order.Id);
            Assert.IsType<OkObjectResult>(cancelOrderResult.Result);

            var delays = new List<TimeSpan>();
            await OrdersController.ProgressOrderStatusAsync(order, delay =>
            {
                delays.Add(delay);
                return Task.CompletedTask;
            });

            Assert.Equal(OrderStatus.Cancelled, order.Status);
            Assert.Equal(new[] { TimeSpan.FromSeconds(30) }, delays);
        }
        finally
        {
            Environment.SetEnvironmentVariable("API_VERSION", previousApiVersion);
        }
    }

    private static OrdersController CreateController(
        bool enableV2Payments = false,
        StubPaymentGatewayHandler? handler = null,
        bool requireNonEmptyOrderItems = false,
        bool enableGrubifyPayPayments = false,
        string grubifyPayUrl = "https://payment-gateway-prod.grubify.com/v2/grubify-pay")
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FeatureFlags:EnableV2StandardPayments"] = enableV2Payments.ToString(),
                ["FeatureFlags:EnableGrubifyPayPayments"] = enableGrubifyPayPayments.ToString(),
                ["FeatureFlags:RequireNonEmptyOrderItems"] = requireNonEmptyOrderItems.ToString(),
                ["PaymentGateway:V2Url"] = "https://payment-gateway-prod.grubify.com/v2/process",
                ["PaymentGateway:GrubifyPayUrl"] = grubifyPayUrl
            })
            .Build();

        var factory = new StubHttpClientFactory(handler ?? new StubPaymentGatewayHandler(HttpStatusCode.OK, """{"success":true}"""));
        return new OrdersController(configuration, factory);
    }

    private sealed class StubHttpClientFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        private readonly HttpClient _client = new(handler);

        public HttpClient CreateClient(string name) => _client;
    }

    private sealed class StubPaymentGatewayHandler(
        HttpStatusCode statusCode,
        string responseBody,
        Exception? exception = null) : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            if (exception is not null)
            {
                throw exception;
            }

            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody)
            };
        }
    }
}

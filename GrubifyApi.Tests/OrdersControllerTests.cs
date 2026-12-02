using System.Text.Json;
using GrubifyApi.Controllers;
using GrubifyApi.Models;
using Microsoft.AspNetCore.Mvc;

namespace GrubifyApi.Tests;

public class OrdersControllerTests
{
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

    [Fact]
    public async Task ScheduledStatusProgression_DoesNotChangeCancelledOrder()
    {
        var previousApiVersion = Environment.GetEnvironmentVariable("API_VERSION");

        try
        {
            Environment.SetEnvironmentVariable("API_VERSION", "v1");
            var controller = new OrdersController();
            var placeOrderResult = controller.PlaceOrder(new PlaceOrderRequest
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
}

using System.Net.Http.Json;
using System.Text.Json;
using GrubifyApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace GrubifyApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OrdersController : ControllerBase
    {
        // In-memory order storage (in production, use database)
        private static readonly List<Order> Orders = new();
        private static int NextOrderId = 1;
        private static readonly object OrderStatusLock = new();
        
        // Version detection based on environment or Docker image tag
        private readonly bool _isV2Version;
        private readonly bool _enableV2StandardPayments;
        private readonly bool _enableGrubifyPayPayments;
        private readonly bool _requireNonEmptyOrderItems;
        private readonly IConfiguration _configuration;
        private readonly HttpClient _httpClient;
        
        public OrdersController(IConfiguration configuration, IHttpClientFactory httpClientFactory)
        {
            _configuration = configuration;
            _httpClient = httpClientFactory.CreateClient();

            // Detect version from environment variable (set in Docker builds)
            var version = Environment.GetEnvironmentVariable("API_VERSION") ?? "v1";
            _isV2Version = version.ToLower() == "v2";
            _enableV2StandardPayments =
                bool.TryParse(configuration["FeatureFlags:EnableV2StandardPayments"], out var enabled) && enabled;
            _enableGrubifyPayPayments =
                bool.TryParse(configuration["FeatureFlags:EnableGrubifyPayPayments"], out var enableGrubifyPay) &&
                enableGrubifyPay;
            _requireNonEmptyOrderItems =
                bool.TryParse(configuration["FeatureFlags:RequireNonEmptyOrderItems"], out var requireNonEmptyOrderItems) &&
                requireNonEmptyOrderItems;
            
            Console.WriteLine($"OrdersController initialized with version: {version}");
        }

        private async Task<PaymentResult> ProcessPaymentAsync(string paymentMethod, decimal amount)
        {
            if (paymentMethod == "grubify-pay")
            {
                if (!_enableGrubifyPayPayments)
                {
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "Grubify Pay payments are disabled"
                    };
                }

                var gatewayUrl = GetGrubifyPayGatewayUrl();
                if (!Uri.TryCreate(gatewayUrl, UriKind.Absolute, out var gatewayUri) ||
                    gatewayUri.Scheme != Uri.UriSchemeHttps)
                {
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "Grubify Pay gateway URL is not configured"
                    };
                }

                Console.WriteLine($"Grubify Pay: Attempting payment processing with gateway: {gatewayUri}");

                try
                {
                    using var response = await _httpClient.PostAsJsonAsync(gatewayUri, new
                    {
                        paymentMethod,
                        amount
                    });

                    if (!response.IsSuccessStatusCode)
                    {
                        return new PaymentResult
                        {
                            Success = false,
                            ErrorMessage = $"Payment gateway returned HTTP {(int)response.StatusCode}"
                        };
                    }

                    var gatewayResult = await response.Content.ReadFromJsonAsync<PaymentGatewayResponse>();
                    if (gatewayResult?.Success != true)
                    {
                        return new PaymentResult
                        {
                            Success = false,
                            ErrorMessage = "Payment gateway did not confirm payment"
                        };
                    }

                    Console.WriteLine($"Grubify Pay: Payment confirmed by gateway: {gatewayUri}");
                    return new PaymentResult { Success = true };
                }
                catch (HttpRequestException exception)
                {
                    Console.WriteLine($"Grubify Pay gateway request failed: {exception.Message}");
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "Payment gateway request failed"
                    };
                }
                catch (TaskCanceledException)
                {
                    Console.WriteLine("Grubify Pay gateway request timed out");
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "Payment gateway request timed out"
                    };
                }
                catch (JsonException exception)
                {
                    Console.WriteLine($"Grubify Pay gateway returned an invalid response: {exception.Message}");
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "Payment gateway returned an invalid response"
                    };
                }
            }

            if (_isV2Version)
            {
                if (!_enableV2StandardPayments)
                {
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "V2 standard payments are disabled"
                    };
                }

                var gatewayUrl = GetPaymentGatewayUrlV2();
                if (!Uri.TryCreate(gatewayUrl, UriKind.Absolute, out var gatewayUri))
                {
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "V2 payment gateway URL is not configured"
                    };
                }

                try
                {
                    using var response = await _httpClient.PostAsJsonAsync(gatewayUri, new
                    {
                        paymentMethod,
                        amount
                    });

                    if (!response.IsSuccessStatusCode)
                    {
                        return new PaymentResult
                        {
                            Success = false,
                            ErrorMessage = $"Payment gateway returned HTTP {(int)response.StatusCode}"
                        };
                    }

                    var gatewayResult = await response.Content.ReadFromJsonAsync<PaymentGatewayResponse>();
                    if (gatewayResult?.Success != true)
                    {
                        return new PaymentResult
                        {
                            Success = false,
                            ErrorMessage = "Payment gateway did not confirm payment"
                        };
                    }

                    Console.WriteLine($"V2: Payment confirmed by gateway: {gatewayUri}");
                    return new PaymentResult { Success = true };
                }
                catch (HttpRequestException exception)
                {
                    Console.WriteLine($"V2 payment gateway request failed: {exception.Message}");
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "Payment gateway request failed"
                    };
                }
                catch (TaskCanceledException)
                {
                    Console.WriteLine("V2 payment gateway request timed out");
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "Payment gateway request timed out"
                    };
                }
                catch (JsonException exception)
                {
                    Console.WriteLine($"V2 payment gateway returned an invalid response: {exception.Message}");
                    return new PaymentResult
                    {
                        Success = false,
                        ErrorMessage = "Payment gateway returned an invalid response"
                    };
                }
            }
            else
            {
                // V1: Working payment processing
                var gatewayUrl = GetPaymentGatewayUrlV1();
                
                Console.WriteLine($"V1: Processing payment successfully with gateway: {gatewayUrl}");
                
                // Simulate successful payment processing
                return new PaymentResult 
                { 
                    Success = true, 
                    ErrorMessage = string.Empty 
                };
            }
        }

        private string GetPaymentGatewayUrlV1()
        {
            // V1: Correct production payment gateway URL
            return "https://payment-gateway-prod.grubify.com/v1/process";
        }
        
        private string GetPaymentGatewayUrlV2()
        {
            return _configuration["PaymentGateway:V2Url"] ?? string.Empty;
        }

        private string GetGrubifyPayGatewayUrl()
        {
            return _configuration["PaymentGateway:GrubifyPayUrl"] ?? string.Empty;
        }

        [HttpPost]
        public async Task<ActionResult<Order>> PlaceOrder([FromBody] PlaceOrderRequest request)
        {
            Console.WriteLine($"PlaceOrder called - Version: {(_isV2Version ? "v2" : "v1")}");
            
            // Validate payment information
            if (string.IsNullOrEmpty(request.PaymentMethod))
            {
                return BadRequest("Payment method is required");
            }

            // Process payment through gateway
            if (request.Items is null ||
                (request.Items.Count == 0 &&
                 (_requireNonEmptyOrderItems || (_isV2Version && _enableV2StandardPayments))))
            {
                return BadRequest("Order items are required");
            }

            var pricedItems = new List<CartItem>(request.Items.Count);
            foreach (var requestedItem in request.Items)
            {
                if (requestedItem.Quantity < 1)
                {
                    return BadRequest("Quantity must be at least 1.");
                }

                var foodItem = FoodItemsController.FoodItems
                    .FirstOrDefault(item => item.Id == requestedItem.FoodItemId);
                if (foodItem == null)
                {
                    return BadRequest("Food item not found.");
                }

                pricedItems.Add(new CartItem
                {
                    Id = requestedItem.Id,
                    FoodItemId = foodItem.Id,
                    FoodItem = foodItem,
                    Quantity = requestedItem.Quantity,
                    SpecialInstructions = requestedItem.SpecialInstructions
                });
            }

            var cart = new Cart { Items = pricedItems };
            var total = decimal.Round(cart.Total, 2, MidpointRounding.AwayFromZero);
            var paymentResult = await ProcessPaymentAsync(request.PaymentMethod, total);
            if (!paymentResult.Success)
            {
                Console.WriteLine($"Payment processing failed in {(_isV2Version ? "v2" : "v1")} for payment method '{request.PaymentMethod}': {paymentResult.ErrorMessage}");
                return StatusCode(500, new { 
                    error = "Payment processing failed",
                    code = "PAYMENT_ERROR",
                    message = "Unable to process payment. Please check your payment information and try again.",
                    timestamp = DateTime.UtcNow,
                    details = paymentResult.ErrorMessage,
                    version = _isV2Version ? "v2" : "v1"
                });
            }

            // Successful standard payments in V1 and V2 reach here; Grubify Pay failures return above.
            Console.WriteLine($"Payment successful in {(_isV2Version ? "v2" : "v1")} - creating order");
            var order = new Order
            {
                Id = NextOrderId++,
                UserId = request.UserId,
                RestaurantId = request.RestaurantId,
                Items = pricedItems,
                SubTotal = cart.SubTotal,
                Tax = cart.Tax,
                DeliveryFee = cart.DeliveryFee,
                Total = total,
                Status = OrderStatus.Placed,
                OrderDate = DateTime.UtcNow,
                DeliveryAddress = request.DeliveryAddress,
                CustomerPhone = request.CustomerPhone,
                PaymentMethod = request.PaymentMethod,
                SpecialInstructions = request.SpecialInstructions
            };

            Orders.Add(order);

            // Simulate order status updates after placement
            _ = Task.Run(() => ProgressOrderStatusAsync(order, Task.Delay));

            return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, order);
        }

        internal static async Task ProgressOrderStatusAsync(Order order, Func<TimeSpan, Task> delayAsync)
        {
            await delayAsync(TimeSpan.FromSeconds(30));
            if (!TryAdvanceScheduledOrderStatus(order, OrderStatus.Confirmed))
            {
                return;
            }

            await delayAsync(TimeSpan.FromMinutes(10));
            if (!TryAdvanceScheduledOrderStatus(order, OrderStatus.Preparing))
            {
                return;
            }

            await delayAsync(TimeSpan.FromMinutes(15));
            if (!TryAdvanceScheduledOrderStatus(order, OrderStatus.OutForDelivery))
            {
                return;
            }

            await delayAsync(TimeSpan.FromMinutes(10));
            TryAdvanceScheduledOrderStatus(order, OrderStatus.Delivered);
        }

        private static bool TryAdvanceScheduledOrderStatus(Order order, OrderStatus status)
        {
            lock (OrderStatusLock)
            {
                if (order.Status == OrderStatus.Cancelled)
                {
                    return false;
                }

                order.Status = status;
                if (status == OrderStatus.Delivered)
                {
                    order.DeliveryTime = DateTime.UtcNow;
                }

                return true;
            }
        }

        [HttpGet("{id}")]
        public ActionResult<Order> GetOrder(int id)
        {
            var order = Orders.FirstOrDefault(o => o.Id == id);
            if (order == null)
            {
                return NotFound();
            }
            return Ok(order);
        }

        [HttpGet("user/{userId}")]
        public ActionResult<IEnumerable<Order>> GetUserOrders(string userId)
        {
            var userOrders = Orders.Where(o => o.UserId == userId)
                                 .OrderByDescending(o => o.OrderDate)
                                 .ToList();
            return Ok(userOrders);
        }

        [HttpGet("user/{userId}/active")]
        public ActionResult<IEnumerable<Order>> GetActiveUserOrders(string userId)
        {
            var activeOrders = Orders.Where(o => o.UserId == userId && 
                                          o.Status != OrderStatus.Delivered && 
                                          o.Status != OrderStatus.Cancelled)
                                   .OrderByDescending(o => o.OrderDate)
                                   .ToList();
            return Ok(activeOrders);
        }

        [HttpPut("{id}/cancel")]
        public ActionResult<Order> CancelOrder(int id)
        {
            var order = Orders.FirstOrDefault(o => o.Id == id);
            if (order == null)
            {
                return NotFound();
            }

            lock (OrderStatusLock)
            {
                if (order.Status == OrderStatus.Preparing ||
                    order.Status == OrderStatus.OutForDelivery)
                {
                    return BadRequest("Cannot cancel order that is already being prepared or delivered");
                }

                order.Status = OrderStatus.Cancelled;
            }
            return Ok(order);
        }

        [HttpGet("restaurant/{restaurantId}")]
        public ActionResult<IEnumerable<Order>> GetRestaurantOrders(int restaurantId)
        {
            var restaurantOrders = Orders.Where(o => o.RestaurantId == restaurantId)
                                       .OrderByDescending(o => o.OrderDate)
                                       .ToList();
            return Ok(restaurantOrders);
        }

        [HttpPut("{id}/status")]
        public ActionResult<Order> UpdateOrderStatus(int id, [FromBody] UpdateOrderStatusRequest request)
        {
            var order = Orders.FirstOrDefault(o => o.Id == id);
            if (order == null)
            {
                return NotFound();
            }

            order.Status = request.Status;
            if (request.Status == OrderStatus.Delivered)
            {
                order.DeliveryTime = DateTime.UtcNow;
            }

            return Ok(order);
        }
    }

    public class PlaceOrderRequest
    {
        public string UserId { get; set; } = string.Empty;
        public int RestaurantId { get; set; }
        public List<CartItem> Items { get; set; } = new();
        public string DeliveryAddress { get; set; } = string.Empty;
        public string CustomerPhone { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;
        public string SpecialInstructions { get; set; } = string.Empty;
    }

    public class UpdateOrderStatusRequest
    {
        public OrderStatus Status { get; set; }
    }

    public class PaymentResult
    {
        public bool Success { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
    }

    internal sealed class PaymentGatewayResponse
    {
        public bool Success { get; set; }
    }
}

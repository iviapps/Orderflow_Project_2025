using System.Net;
using System.Net.Http.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using Moq.Protected;
using Orderflow.Orders.Data;
using Orderflow.Orders.Data.Entities;
using Orderflow.Orders.DTOs;
using Orderflow.Orders.Services;
using Orderflow.Shared.Events;

namespace Orderflow.Api.Orders.Test;

[TestFixture]
public class OrderServiceTests
{
    private OrdersDbContext _db = null!;
    private Mock<IHttpClientFactory> _httpClientFactoryMock = null!;
    private Mock<IPublishEndpoint> _publishEndpointMock = null!;
    private Mock<ILogger<OrderService>> _loggerMock = null!;
    private OrderService _sut = null!;

    [SetUp]
    public void Setup()
    {
        var options = new DbContextOptionsBuilder<OrdersDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _db = new OrdersDbContext(options);
        _httpClientFactoryMock = new Mock<IHttpClientFactory>();
        _publishEndpointMock = new Mock<IPublishEndpoint>();
        _loggerMock = new Mock<ILogger<OrderService>>();

        _sut = new OrderService(_db, _httpClientFactoryMock.Object, _publishEndpointMock.Object, _loggerMock.Object);
    }

    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
    }

    private void SetupHttpClient(HttpStatusCode statusCode, object? responseBody = null)
    {
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = statusCode,
                Content = responseBody is null
                    ? new StringContent("")
                    : JsonContent.Create(responseBody)
            });

        var httpClient = new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("http://catalog")
        };

        _httpClientFactoryMock
            .Setup(f => f.CreateClient("catalog"))
            .Returns(httpClient);
    }

    private void SetupCatalogReturnsProduct(int productId, string name, decimal price, bool isActive = true, int stock = 50)
    {
        var handlerMock = new Mock<HttpMessageHandler>();

        handlerMock.Protected()
            .SetupSequence<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            // First call: GET product info
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = JsonContent.Create(new
                {
                    Id = productId,
                    Name = name,
                    Price = price,
                    Stock = stock,
                    IsActive = isActive
                })
            })
            // Second call: POST stock/reserve
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = new StringContent("")
            });

        var httpClient = new HttpClient(handlerMock.Object)
        {
            BaseAddress = new Uri("http://catalog")
        };

        _httpClientFactoryMock
            .Setup(f => f.CreateClient("catalog"))
            .Returns(httpClient);
    }

    // ─── GetUserOrdersAsync ──────────────────────────────────

    [Test]
    public async Task GetUserOrdersAsync_ReturnsUserOrders_WhenOrdersExist()
    {
        var userId = "user-1";
        _db.Orders.AddRange(
            new Order { UserId = userId, TotalAmount = 100m },
            new Order { UserId = "other-user", TotalAmount = 200m });
        await _db.SaveChangesAsync();

        var result = await _sut.GetUserOrdersAsync(userId);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(1));
        Assert.That(result.Data!.First().TotalAmount, Is.EqualTo(100m));
    }

    [Test]
    public async Task GetUserOrdersAsync_ReturnsEmptyList_WhenNoOrders()
    {
        var result = await _sut.GetUserOrdersAsync("nonexistent-user");

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data, Is.Empty);
    }

    // ─── GetByIdAsync ────────────────────────────────────────

    [Test]
    public async Task GetByIdAsync_ReturnsOrder_WhenExistsAndBelongsToUser()
    {
        var userId = "user-1";
        var order = new Order { UserId = userId, TotalAmount = 50m };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        var result = await _sut.GetByIdAsync(order.Id, userId);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.TotalAmount, Is.EqualTo(50m));
    }

    [Test]
    public async Task GetByIdAsync_ReturnsFailure_WhenOrderNotFound()
    {
        var result = await _sut.GetByIdAsync(999, "user-1");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("not found"));
    }

    [Test]
    public async Task GetByIdAsync_ReturnsFailure_WhenOrderBelongsToDifferentUser()
    {
        var order = new Order { UserId = "owner-user", TotalAmount = 50m };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        var result = await _sut.GetByIdAsync(order.Id, "other-user");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("Access denied"));
    }

    // ─── CreateAsync ─────────────────────────────────────────

    [Test]
    public async Task CreateAsync_CreatesOrder_WhenValid()
    {
        SetupCatalogReturnsProduct(1, "Laptop", 999m);

        var request = new CreateOrderRequest("123 Main St", null,
            new[] { new CreateOrderItemRequest(1, 1) });

        var result = await _sut.CreateAsync("user-1", request);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(_db.Orders.Count(), Is.EqualTo(1));
        Assert.That(result.Data!.TotalAmount, Is.EqualTo(999m));
    }

    [Test]
    public async Task CreateAsync_PublishesOrderCreatedEvent_WhenOrderCreated()
    {
        SetupCatalogReturnsProduct(1, "Mouse", 29.99m);

        var request = new CreateOrderRequest(null, null,
            new[] { new CreateOrderItemRequest(1, 2) });

        await _sut.CreateAsync("user-1", request);

        _publishEndpointMock.Verify(
            p => p.Publish(It.IsAny<OrderCreatedEvent>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenItemsIsEmpty()
    {
        var request = new CreateOrderRequest(null, null, Array.Empty<CreateOrderItemRequest>());

        var result = await _sut.CreateAsync("user-1", request);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("at least one item"));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenProductNotFoundInCatalog()
    {
        SetupHttpClient(HttpStatusCode.NotFound);

        var request = new CreateOrderRequest(null, null,
            new[] { new CreateOrderItemRequest(999, 1) });

        var result = await _sut.CreateAsync("user-1", request);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("not found"));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenProductIsInactive()
    {
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = JsonContent.Create(new
                {
                    Id = 1,
                    Name = "Discontinued",
                    Price = 50m,
                    Stock = 10,
                    IsActive = false
                })
            });

        var httpClient = new HttpClient(handlerMock.Object) { BaseAddress = new Uri("http://catalog") };
        _httpClientFactoryMock.Setup(f => f.CreateClient("catalog")).Returns(httpClient);

        var request = new CreateOrderRequest(null, null,
            new[] { new CreateOrderItemRequest(1, 1) });

        var result = await _sut.CreateAsync("user-1", request);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("not available"));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenStockReservationFails()
    {
        var handlerMock = new Mock<HttpMessageHandler>();
        handlerMock.Protected()
            .SetupSequence<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.OK,
                Content = JsonContent.Create(new
                {
                    Id = 1,
                    Name = "Laptop",
                    Price = 999m,
                    Stock = 0,
                    IsActive = true
                })
            })
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = HttpStatusCode.Conflict,
                Content = new StringContent("Insufficient stock")
            });

        var httpClient = new HttpClient(handlerMock.Object) { BaseAddress = new Uri("http://catalog") };
        _httpClientFactoryMock.Setup(f => f.CreateClient("catalog")).Returns(httpClient);

        var request = new CreateOrderRequest(null, null,
            new[] { new CreateOrderItemRequest(1, 100) });

        var result = await _sut.CreateAsync("user-1", request);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("Insufficient stock"));
    }

    // ─── CancelAsync ─────────────────────────────────────────

    [Test]
    public async Task CancelAsync_CancelsOrder_WhenPendingAndBelongsToUser()
    {
        var order = new Order
        {
            UserId = "user-1",
            Status = OrderStatus.Pending,
            TotalAmount = 100m,
            Items = new List<OrderItem>
            {
                new() { ProductId = 1, ProductName = "Laptop", UnitPrice = 100m, Quantity = 1 }
            }
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        SetupHttpClient(HttpStatusCode.OK);

        var result = await _sut.CancelAsync(order.Id, "user-1");

        Assert.That(result.Succeeded, Is.True);
        Assert.That(_db.Orders.Find(order.Id)!.Status, Is.EqualTo(OrderStatus.Cancelled));
    }

    [Test]
    public async Task CancelAsync_PublishesOrderCancelledEvent()
    {
        var order = new Order
        {
            UserId = "user-1",
            Status = OrderStatus.Pending,
            TotalAmount = 50m,
            Items = new List<OrderItem>
            {
                new() { ProductId = 2, ProductName = "Mouse", UnitPrice = 50m, Quantity = 1 }
            }
        };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        SetupHttpClient(HttpStatusCode.OK);

        await _sut.CancelAsync(order.Id, "user-1");

        _publishEndpointMock.Verify(
            p => p.Publish(It.IsAny<OrderCancelledEvent>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Test]
    public async Task CancelAsync_ReturnsFailure_WhenOrderNotFound()
    {
        var result = await _sut.CancelAsync(999, "user-1");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("not found"));
    }

    [Test]
    public async Task CancelAsync_ReturnsFailure_WhenOrderBelongsToDifferentUser()
    {
        var order = new Order { UserId = "owner", Status = OrderStatus.Pending, TotalAmount = 100m };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        var result = await _sut.CancelAsync(order.Id, "other-user");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("Access denied"));
    }

    [Test]
    [TestCase(OrderStatus.Processing)]
    [TestCase(OrderStatus.Shipped)]
    [TestCase(OrderStatus.Delivered)]
    [TestCase(OrderStatus.Cancelled)]
    public async Task CancelAsync_ReturnsFailure_WhenOrderIsNotCancellable(OrderStatus status)
    {
        var order = new Order { UserId = "user-1", Status = status, TotalAmount = 100m };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        var result = await _sut.CancelAsync(order.Id, "user-1");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("cannot be cancelled"));
    }

    // ─── UpdateStatusAsync ───────────────────────────────────

    [Test]
    [TestCase(OrderStatus.Pending, OrderStatus.Confirmed)]
    [TestCase(OrderStatus.Pending, OrderStatus.Cancelled)]
    [TestCase(OrderStatus.Confirmed, OrderStatus.Processing)]
    [TestCase(OrderStatus.Confirmed, OrderStatus.Cancelled)]
    [TestCase(OrderStatus.Processing, OrderStatus.Shipped)]
    [TestCase(OrderStatus.Shipped, OrderStatus.Delivered)]
    public async Task UpdateStatusAsync_Succeeds_ForValidTransitions(OrderStatus from, OrderStatus to)
    {
        var order = new Order { UserId = "user-1", Status = from, TotalAmount = 100m };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        var result = await _sut.UpdateStatusAsync(order.Id, to);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(_db.Orders.Find(order.Id)!.Status, Is.EqualTo(to));
    }

    [Test]
    [TestCase(OrderStatus.Pending, OrderStatus.Shipped)]
    [TestCase(OrderStatus.Delivered, OrderStatus.Cancelled)]
    [TestCase(OrderStatus.Cancelled, OrderStatus.Confirmed)]
    public async Task UpdateStatusAsync_ReturnsFailure_ForInvalidTransitions(OrderStatus from, OrderStatus to)
    {
        var order = new Order { UserId = "user-1", Status = from, TotalAmount = 100m };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        var result = await _sut.UpdateStatusAsync(order.Id, to);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("Cannot transition"));
    }

    [Test]
    public async Task UpdateStatusAsync_ReturnsFailure_WhenOrderNotFound()
    {
        var result = await _sut.UpdateStatusAsync(999, OrderStatus.Confirmed);

        Assert.That(result.Succeeded, Is.False);
    }

    // ─── GetAllAsync (admin) ─────────────────────────────────

    [Test]
    public async Task GetAllAsync_ReturnsPaginatedOrders()
    {
        for (int i = 0; i < 5; i++)
            _db.Orders.Add(new Order { UserId = $"user-{i}", TotalAmount = i * 10m });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(page: 1, pageSize: 3);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Data.Count(), Is.EqualTo(3));
        Assert.That(result.Data!.Pagination.TotalCount, Is.EqualTo(5));
    }

    [Test]
    public async Task GetAllAsync_FiltersByStatus()
    {
        _db.Orders.AddRange(
            new Order { UserId = "u1", Status = OrderStatus.Pending, TotalAmount = 10m },
            new Order { UserId = "u2", Status = OrderStatus.Delivered, TotalAmount = 20m },
            new Order { UserId = "u3", Status = OrderStatus.Delivered, TotalAmount = 30m });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(status: OrderStatus.Delivered);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Data.Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task GetAllAsync_FiltersByUserId()
    {
        _db.Orders.AddRange(
            new Order { UserId = "user-A", TotalAmount = 10m },
            new Order { UserId = "user-B", TotalAmount = 20m },
            new Order { UserId = "user-A", TotalAmount = 30m });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(userId: "user-A");

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Data.Count(), Is.EqualTo(2));
    }

    // ─── GetByIdForAdminAsync ────────────────────────────────

    [Test]
    public async Task GetByIdForAdminAsync_ReturnsOrder_WhenExists()
    {
        var order = new Order { UserId = "user-1", TotalAmount = 77m };
        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        var result = await _sut.GetByIdForAdminAsync(order.Id);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.TotalAmount, Is.EqualTo(77m));
    }

    [Test]
    public async Task GetByIdForAdminAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.GetByIdForAdminAsync(999);

        Assert.That(result.Succeeded, Is.False);
    }
}

using Microsoft.EntityFrameworkCore;
using Orderflow.Catalog.Data;
using Orderflow.Catalog.Entities;
using Orderflow.Catalog.Services;

namespace Orderflow.Api.Catalog.Test;

[TestFixture]
public class StockServiceTests
{
    private CatalogDbContext _db = null!;
    private StockService _sut = null!;
    private Product _testProduct = null!;

    [SetUp]
    public async Task Setup()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _db = new CatalogDbContext(options);
        _sut = new StockService(_db);

        var category = new Category { Name = "Test" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        _testProduct = new Product
        {
            Name = "Test Product",
            Price = 10m,
            CategoryId = category.Id,
            Stock = new Stock { QuantityAvailable = 100, QuantityReserved = 0, UpdatedAt = DateTime.UtcNow }
        };
        _db.Products.Add(_testProduct);
        await _db.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
    }

    // ─── GetByProductIdAsync ─────────────────────────────────

    [Test]
    public async Task GetByProductIdAsync_ReturnsStock_WhenProductExists()
    {
        var result = await _sut.GetByProductIdAsync(_testProduct.Id);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(100));
        Assert.That(result.Data!.QuantityReserved, Is.EqualTo(0));
    }

    [Test]
    public async Task GetByProductIdAsync_ReturnsProductName_InResponse()
    {
        var result = await _sut.GetByProductIdAsync(_testProduct.Id);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.ProductName, Is.EqualTo("Test Product"));
    }

    [Test]
    public async Task GetByProductIdAsync_ReturnsFailure_WhenProductNotFound()
    {
        var result = await _sut.GetByProductIdAsync(999);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Is.Not.Empty);
    }

    // ─── UpdateStockAsync ────────────────────────────────────

    [Test]
    public async Task UpdateStockAsync_UpdatesQuantity_WhenValid()
    {
        var result = await _sut.UpdateStockAsync(_testProduct.Id, 50);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(50));
    }

    [Test]
    public async Task UpdateStockAsync_AllowsZero()
    {
        var result = await _sut.UpdateStockAsync(_testProduct.Id, 0);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(0));
    }

    [Test]
    public async Task UpdateStockAsync_ReturnsFailure_WhenQuantityIsNegative()
    {
        var result = await _sut.UpdateStockAsync(_testProduct.Id, -1);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("negative"));
    }

    [Test]
    public async Task UpdateStockAsync_ReturnsFailure_WhenProductNotFound()
    {
        var result = await _sut.UpdateStockAsync(999, 50);

        Assert.That(result.Succeeded, Is.False);
    }

    // ─── ReserveStockAsync ───────────────────────────────────

    [Test]
    public async Task ReserveStockAsync_ReservesStock_WhenSufficientAvailable()
    {
        var result = await _sut.ReserveStockAsync(_testProduct.Id, 30);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(70));
        Assert.That(result.Data!.QuantityReserved, Is.EqualTo(30));
    }

    [Test]
    public async Task ReserveStockAsync_ReservesExactAvailableQuantity()
    {
        var result = await _sut.ReserveStockAsync(_testProduct.Id, 100);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(0));
        Assert.That(result.Data!.QuantityReserved, Is.EqualTo(100));
    }

    [Test]
    public async Task ReserveStockAsync_ReturnsFailure_WhenInsufficientStock()
    {
        var result = await _sut.ReserveStockAsync(_testProduct.Id, 101);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("Insufficient stock"));
    }

    [Test]
    public async Task ReserveStockAsync_ReturnsFailure_WhenQuantityIsZero()
    {
        var result = await _sut.ReserveStockAsync(_testProduct.Id, 0);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("greater than zero"));
    }

    [Test]
    public async Task ReserveStockAsync_ReturnsFailure_WhenQuantityIsNegative()
    {
        var result = await _sut.ReserveStockAsync(_testProduct.Id, -5);

        Assert.That(result.Succeeded, Is.False);
    }

    [Test]
    public async Task ReserveStockAsync_ReturnsFailure_WhenProductNotFound()
    {
        var result = await _sut.ReserveStockAsync(999, 1);

        Assert.That(result.Succeeded, Is.False);
    }

    // ─── ReleaseStockAsync ───────────────────────────────────

    [Test]
    public async Task ReleaseStockAsync_ReleasesStock_AfterReservation()
    {
        await _sut.ReserveStockAsync(_testProduct.Id, 40);

        var result = await _sut.ReleaseStockAsync(_testProduct.Id, 20);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(80));
        Assert.That(result.Data!.QuantityReserved, Is.EqualTo(20));
    }

    [Test]
    public async Task ReleaseStockAsync_ReleasesFullReservation()
    {
        await _sut.ReserveStockAsync(_testProduct.Id, 50);

        var result = await _sut.ReleaseStockAsync(_testProduct.Id, 50);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(100));
        Assert.That(result.Data!.QuantityReserved, Is.EqualTo(0));
    }

    [Test]
    public async Task ReleaseStockAsync_ReturnsFailure_WhenReleasingMoreThanReserved()
    {
        var result = await _sut.ReleaseStockAsync(_testProduct.Id, 1);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("Cannot release more than reserved"));
    }

    [Test]
    public async Task ReleaseStockAsync_ReturnsFailure_WhenQuantityIsZero()
    {
        var result = await _sut.ReleaseStockAsync(_testProduct.Id, 0);

        Assert.That(result.Succeeded, Is.False);
    }

    [Test]
    public async Task ReleaseStockAsync_ReturnsFailure_WhenProductNotFound()
    {
        var result = await _sut.ReleaseStockAsync(999, 1);

        Assert.That(result.Succeeded, Is.False);
    }

    // ─── AdjustStockAsync ────────────────────────────────────

    [Test]
    public async Task AdjustStockAsync_IncreasesStock_WhenPositiveAdjustment()
    {
        var result = await _sut.AdjustStockAsync(_testProduct.Id, 50, "Restock from supplier");

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(150));
    }

    [Test]
    public async Task AdjustStockAsync_DecreasesStock_WhenNegativeAdjustment()
    {
        var result = await _sut.AdjustStockAsync(_testProduct.Id, -30, "Damaged goods correction");

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(70));
    }

    [Test]
    public async Task AdjustStockAsync_AllowsAdjustmentToZero()
    {
        var result = await _sut.AdjustStockAsync(_testProduct.Id, -100, "Clear stock");

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(0));
    }

    [Test]
    public async Task AdjustStockAsync_ReturnsFailure_WhenAdjustmentWouldResultInNegativeStock()
    {
        var result = await _sut.AdjustStockAsync(_testProduct.Id, -101, "Error");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("negative stock"));
    }

    [Test]
    public async Task AdjustStockAsync_ReturnsFailure_WhenReasonIsEmpty()
    {
        var result = await _sut.AdjustStockAsync(_testProduct.Id, 10, "");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("Reason is required"));
    }

    [Test]
    public async Task AdjustStockAsync_ReturnsFailure_WhenReasonIsWhitespace()
    {
        var result = await _sut.AdjustStockAsync(_testProduct.Id, 10, "   ");

        Assert.That(result.Succeeded, Is.False);
    }

    [Test]
    public async Task AdjustStockAsync_ReturnsFailure_WhenProductNotFound()
    {
        var result = await _sut.AdjustStockAsync(999, 10, "Reason");

        Assert.That(result.Succeeded, Is.False);
    }
}

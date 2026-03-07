using Microsoft.EntityFrameworkCore;
using Orderflow.Catalog.Data;
using Orderflow.Catalog.DTOs;
using Orderflow.Catalog.Entities;
using Orderflow.Catalog.Services;

namespace Orderflow.Api.Catalog.Test;

[TestFixture]
public class ProductServiceTests
{
    private CatalogDbContext _db = null!;
    private ProductService _sut = null!;
    private Category _testCategory = null!;

    [SetUp]
    public async Task Setup()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _db = new CatalogDbContext(options);
        _sut = new ProductService(_db);

        _testCategory = new Category { Name = "Electronics" };
        _db.Categories.Add(_testCategory);
        await _db.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
    }

    private Product BuildProduct(string name = "Laptop", decimal price = 999m, bool active = true, int stock = 10)
    {
        return new Product
        {
            Name = name,
            Price = price,
            IsActive = active,
            CategoryId = _testCategory.Id,
            Stock = new Stock
            {
                QuantityAvailable = stock,
                QuantityReserved = 0,
                UpdatedAt = DateTime.UtcNow
            }
        };
    }

    // ─── GetAllAsync ─────────────────────────────────────────

    [Test]
    public async Task GetAllAsync_ReturnsAllProducts_WhenNoFilters()
    {
        _db.Products.AddRange(BuildProduct("Laptop"), BuildProduct("Mouse"));
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync();

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task GetAllAsync_FiltersByCategoryId()
    {
        var otherCategory = new Category { Name = "Clothing" };
        _db.Categories.Add(otherCategory);
        await _db.SaveChangesAsync();

        _db.Products.Add(BuildProduct("Laptop"));
        var shirt = new Product
        {
            Name = "Shirt", Price = 20m, CategoryId = otherCategory.Id,
            Stock = new Stock { QuantityAvailable = 5, QuantityReserved = 0, UpdatedAt = DateTime.UtcNow }
        };
        _db.Products.Add(shirt);
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(categoryId: _testCategory.Id);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(1));
        Assert.That(result.Data!.First().Name, Is.EqualTo("Laptop"));
    }

    [Test]
    public async Task GetAllAsync_FiltersByIsActive()
    {
        _db.Products.AddRange(BuildProduct("Active", active: true), BuildProduct("Inactive", active: false));
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(isActive: true);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(1));
        Assert.That(result.Data!.First().Name, Is.EqualTo("Active"));
    }

    [Test]
    public async Task GetAllAsync_FiltersBySearch_MatchesName()
    {
        _db.Products.AddRange(BuildProduct("Gaming Laptop"), BuildProduct("USB Mouse"));
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(search: "Gaming");

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task GetAllAsync_ReturnsPaginatedResults()
    {
        for (int i = 1; i <= 5; i++)
            _db.Products.Add(BuildProduct($"Product {i:D2}"));
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(page: 2, pageSize: 2);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(2));
        Assert.That(result.TotalCount, Is.EqualTo(5));
    }

    // ─── GetByIdAsync ────────────────────────────────────────

    [Test]
    public async Task GetByIdAsync_ReturnsProduct_WhenExists()
    {
        var product = BuildProduct("Laptop");
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var result = await _sut.GetByIdAsync(product.Id);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("Laptop"));
        Assert.That(result.Data!.CategoryName, Is.EqualTo("Electronics"));
    }

    [Test]
    public async Task GetByIdAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.GetByIdAsync(999);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("not found"));
    }

    // ─── CreateAsync ─────────────────────────────────────────

    [Test]
    public async Task CreateAsync_CreatesProduct_WhenRequestIsValid()
    {
        var request = new CreateProductRequest("Keyboard", "Mechanical keyboard", 79.99m, 50, _testCategory.Id);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("Keyboard"));
        Assert.That(result.Data!.QuantityAvailable, Is.EqualTo(50));
        Assert.That(_db.Products.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenCategoryNotFound()
    {
        var request = new CreateProductRequest("Keyboard", null, 79.99m, 50, 9999);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("Category not found"));
    }

    [Test]
    public async Task CreateAsync_TrimsWhiteSpace_InName()
    {
        var request = new CreateProductRequest("  Keyboard  ", null, 79.99m, 10, _testCategory.Id);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("Keyboard"));
    }

    [Test]
    public async Task CreateAsync_SetsIsActiveTrue_ByDefault()
    {
        var request = new CreateProductRequest("Monitor", null, 299m, 5, _testCategory.Id);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.IsActive, Is.True);
    }

    // ─── UpdateAsync ─────────────────────────────────────────

    [Test]
    public async Task UpdateAsync_UpdatesProduct_WhenValid()
    {
        var product = BuildProduct("Old Name", 100m);
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var request = new UpdateProductRequest("New Name", "New desc", 200m, true, _testCategory.Id);

        var result = await _sut.UpdateAsync(product.Id, request);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("New Name"));
        Assert.That(result.Data!.Price, Is.EqualTo(200m));
    }

    [Test]
    public async Task UpdateAsync_ReturnsFailure_WhenProductNotFound()
    {
        var request = new UpdateProductRequest("Name", null, 100m, true, _testCategory.Id);

        var result = await _sut.UpdateAsync(999, request);

        Assert.That(result.IsSuccess, Is.False);
    }

    [Test]
    public async Task UpdateAsync_ReturnsFailure_WhenCategoryNotFound()
    {
        var product = BuildProduct();
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var request = new UpdateProductRequest("Name", null, 100m, true, 9999);

        var result = await _sut.UpdateAsync(product.Id, request);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("Category not found"));
    }

    // ─── DeleteAsync ─────────────────────────────────────────

    [Test]
    public async Task DeleteAsync_DeletesProduct_WhenExists()
    {
        var product = BuildProduct();
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var result = await _sut.DeleteAsync(product.Id);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(_db.Products.Count(), Is.EqualTo(0));
    }

    [Test]
    public async Task DeleteAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.DeleteAsync(999);

        Assert.That(result.IsSuccess, Is.False);
    }

    // ─── ActivateAsync / DeactivateAsync ─────────────────────

    [Test]
    public async Task ActivateAsync_ActivatesProduct()
    {
        var product = BuildProduct(active: false);
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var result = await _sut.ActivateAsync(product.Id);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(_db.Products.Find(product.Id)!.IsActive, Is.True);
    }

    [Test]
    public async Task ActivateAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.ActivateAsync(999);

        Assert.That(result.IsSuccess, Is.False);
    }

    [Test]
    public async Task DeactivateAsync_DeactivatesProduct()
    {
        var product = BuildProduct(active: true);
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var result = await _sut.DeactivateAsync(product.Id);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(_db.Products.Find(product.Id)!.IsActive, Is.False);
    }

    [Test]
    public async Task DeactivateAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.DeactivateAsync(999);

        Assert.That(result.IsSuccess, Is.False);
    }
}

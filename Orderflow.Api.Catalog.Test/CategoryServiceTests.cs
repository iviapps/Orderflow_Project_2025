using Microsoft.EntityFrameworkCore;
using Orderflow.Catalog.Data;
using Orderflow.Catalog.DTOs;
using Orderflow.Catalog.Entities;
using Orderflow.Catalog.Services;

namespace Orderflow.Api.Catalog.Test;

[TestFixture]
public class CategoryServiceTests
{
    private CatalogDbContext _db = null!;
    private CategoryService _sut = null!;

    [SetUp]
    public void Setup()
    {
        var options = new DbContextOptionsBuilder<CatalogDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _db = new CatalogDbContext(options);
        _sut = new CategoryService(_db);
    }

    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
    }

    // ─── GetAllAsync ─────────────────────────────────────────

    [Test]
    public async Task GetAllAsync_ReturnsAllCategories_WhenNoFilter()
    {
        _db.Categories.AddRange(
            new Category { Name = "Electronics" },
            new Category { Name = "Clothing" });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync();

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task GetAllAsync_ReturnsEmpty_WhenNoCategories()
    {
        var result = await _sut.GetAllAsync();

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data, Is.Empty);
    }

    [Test]
    public async Task GetAllAsync_FiltersbySearch_WhenSearchProvided()
    {
        _db.Categories.AddRange(
            new Category { Name = "Electronics" },
            new Category { Name = "Clothing" });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(search: "elec");

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(1));
        Assert.That(result.Data!.First().Name, Is.EqualTo("Electronics"));
    }

    [Test]
    public async Task GetAllAsync_ReturnsCorrectTotalCount()
    {
        _db.Categories.AddRange(
            new Category { Name = "A" },
            new Category { Name = "B" },
            new Category { Name = "C" });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(page: 1, pageSize: 2);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.TotalCount, Is.EqualTo(3));
        Assert.That(result.Data!.Count(), Is.EqualTo(2));
    }

    // ─── GetByIdAsync ────────────────────────────────────────

    [Test]
    public async Task GetByIdAsync_ReturnsCategory_WhenExists()
    {
        var category = new Category { Name = "Electronics" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var result = await _sut.GetByIdAsync(category.Id);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("Electronics"));
    }

    [Test]
    public async Task GetByIdAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.GetByIdAsync(999);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Errors, Is.Not.Empty);
    }

    // ─── CreateAsync ─────────────────────────────────────────

    [Test]
    public async Task CreateAsync_CreatesCategory_WhenRequestIsValid()
    {
        var request = new CreateCategoryRequest("Tools", "Hand and power tools");

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("Tools"));
        Assert.That(_db.Categories.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenNameIsEmpty()
    {
        var request = new CreateCategoryRequest("", null);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Errors, Contains.Item("Name is required."));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenNameExceedsMaxLength()
    {
        var longName = new string('A', 101);
        var request = new CreateCategoryRequest(longName, null);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Errors, Contains.Item("Name cannot exceed 100 characters."));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenDescriptionExceedsMaxLength()
    {
        var longDescription = new string('D', 501);
        var request = new CreateCategoryRequest("Valid Name", longDescription);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Errors, Contains.Item("Description cannot exceed 500 characters."));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenNameIsDuplicate()
    {
        _db.Categories.Add(new Category { Name = "Electronics" });
        await _db.SaveChangesAsync();

        var request = new CreateCategoryRequest("Electronics", null);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("already exists"));
    }

    [Test]
    public async Task CreateAsync_IsCaseInsensitive_WhenCheckingDuplicates()
    {
        _db.Categories.Add(new Category { Name = "Electronics" });
        await _db.SaveChangesAsync();

        var request = new CreateCategoryRequest("ELECTRONICS", null);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.IsSuccess, Is.False);
    }

    // ─── UpdateAsync ─────────────────────────────────────────

    [Test]
    public async Task UpdateAsync_UpdatesCategory_WhenValid()
    {
        var category = new Category { Name = "Old Name" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var request = new UpdateCategoryRequest("New Name", "Updated desc");

        var result = await _sut.UpdateAsync(category.Id, request);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("New Name"));
    }

    [Test]
    public async Task UpdateAsync_ReturnsFailure_WhenNotFound()
    {
        var request = new UpdateCategoryRequest("Name", null);

        var result = await _sut.UpdateAsync(999, request);

        Assert.That(result.IsSuccess, Is.False);
    }

    [Test]
    public async Task UpdateAsync_ReturnsFailure_WhenDuplicateNameOnOtherCategory()
    {
        _db.Categories.AddRange(
            new Category { Name = "Electronics" },
            new Category { Name = "Clothing" });
        await _db.SaveChangesAsync();

        var clothing = _db.Categories.First(c => c.Name == "Clothing");
        var request = new UpdateCategoryRequest("Electronics", null);

        var result = await _sut.UpdateAsync(clothing.Id, request);

        Assert.That(result.IsSuccess, Is.False);
    }

    [Test]
    public async Task UpdateAsync_Succeeds_WhenKeepingSameName()
    {
        var category = new Category { Name = "Electronics" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var request = new UpdateCategoryRequest("Electronics", "Updated description");

        var result = await _sut.UpdateAsync(category.Id, request);

        Assert.That(result.IsSuccess, Is.True);
    }

    // ─── DeleteAsync ─────────────────────────────────────────

    [Test]
    public async Task DeleteAsync_DeletesCategory_WhenNoProducts()
    {
        var category = new Category { Name = "Empty Category" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var result = await _sut.DeleteAsync(category.Id);

        Assert.That(result.IsSuccess, Is.True);
        Assert.That(_db.Categories.Count(), Is.EqualTo(0));
    }

    [Test]
    public async Task DeleteAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.DeleteAsync(999);

        Assert.That(result.IsSuccess, Is.False);
    }

    [Test]
    public async Task DeleteAsync_ReturnsFailure_WhenCategoryHasProducts()
    {
        var category = new Category { Name = "Electronics" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var product = new Product
        {
            Name = "Laptop",
            Price = 999.99m,
            CategoryId = category.Id,
            Stock = new Stock { QuantityAvailable = 10, QuantityReserved = 0, UpdatedAt = DateTime.UtcNow }
        };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var result = await _sut.DeleteAsync(category.Id);

        Assert.That(result.IsSuccess, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("1 associated products"));
    }
}

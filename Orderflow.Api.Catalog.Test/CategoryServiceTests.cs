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

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task GetAllAsync_ReturnsEmpty_WhenNoCategories()
    {
        var result = await _sut.GetAllAsync();

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data, Is.Empty);
    }

    [Test]
    public async Task GetAllAsync_FiltersBySearch_MatchingName()
    {
        _db.Categories.AddRange(
            new Category { Name = "Electronics" },
            new Category { Name = "Clothing" });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(search: "elec");

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(1));
        Assert.That(result.Data!.First().Name, Is.EqualTo("Electronics"));
    }

    [Test]
    public async Task GetAllAsync_FiltersBySearch_MatchingDescription()
    {
        _db.Categories.Add(new Category { Name = "Tools", Description = "Hand and power tools" });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(search: "power");

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task GetAllAsync_ReturnsPaginatedSubset_WhenPageSizeSmall()
    {
        for (int i = 1; i <= 5; i++)
            _db.Categories.Add(new Category { Name = $"Category {i:D2}" });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync(page: 1, pageSize: 2);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task GetAllAsync_ReturnsSecondPage_WhenPage2Requested()
    {
        for (int i = 1; i <= 5; i++)
            _db.Categories.Add(new Category { Name = $"Category {i:D2}" });
        await _db.SaveChangesAsync();

        var page1 = await _sut.GetAllAsync(page: 1, pageSize: 3);
        var page2 = await _sut.GetAllAsync(page: 2, pageSize: 3);

        Assert.That(page1.Data!.Count(), Is.EqualTo(3));
        Assert.That(page2.Data!.Count(), Is.EqualTo(2));
    }

    [Test]
    public async Task GetAllAsync_ReturnsOrderedByName()
    {
        _db.Categories.AddRange(
            new Category { Name = "Zebra" },
            new Category { Name = "Apple" },
            new Category { Name = "Mango" });
        await _db.SaveChangesAsync();

        var result = await _sut.GetAllAsync();

        var names = result.Data!.Select(c => c.Name).ToList();
        Assert.That(names, Is.EqualTo(names.OrderBy(n => n).ToList()));
    }

    // ─── GetByIdAsync ────────────────────────────────────────

    [Test]
    public async Task GetByIdAsync_ReturnsCategory_WhenExists()
    {
        var category = new Category { Name = "Electronics" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var result = await _sut.GetByIdAsync(category.Id);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("Electronics"));
    }

    [Test]
    public async Task GetByIdAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.GetByIdAsync(999);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Is.Not.Empty);
    }

    [Test]
    public async Task GetByIdAsync_ReturnsProductCount()
    {
        var category = new Category { Name = "Electronics" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var product = new Product
        {
            Name = "Laptop",
            Price = 999m,
            CategoryId = category.Id,
            Stock = new Stock { QuantityAvailable = 5, QuantityReserved = 0, UpdatedAt = DateTime.UtcNow }
        };
        _db.Products.Add(product);
        await _db.SaveChangesAsync();

        var result = await _sut.GetByIdAsync(category.Id);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.ProductCount, Is.EqualTo(1));
    }

    // ─── CreateAsync ─────────────────────────────────────────

    [Test]
    public async Task CreateAsync_CreatesCategory_WhenRequestIsValid()
    {
        var request = new CreateCategoryRequest("Tools", "Hand and power tools");

        var result = await _sut.CreateAsync(request);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("Tools"));
        Assert.That(_db.Categories.Count(), Is.EqualTo(1));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenNameIsEmpty()
    {
        var request = new CreateCategoryRequest("", null);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Contains.Item("Name is required."));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenNameExceedsMaxLength()
    {
        var longName = new string('A', 101);
        var request = new CreateCategoryRequest(longName, null);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Contains.Item("Name cannot exceed 100 characters."));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenDescriptionExceedsMaxLength()
    {
        var longDescription = new string('D', 501);
        var request = new CreateCategoryRequest("Valid Name", longDescription);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors, Contains.Item("Description cannot exceed 500 characters."));
    }

    [Test]
    public async Task CreateAsync_ReturnsFailure_WhenNameIsDuplicate()
    {
        _db.Categories.Add(new Category { Name = "Electronics" });
        await _db.SaveChangesAsync();

        var request = new CreateCategoryRequest("Electronics", null);

        var result = await _sut.CreateAsync(request);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("already exists"));
    }

    [Test]
    public async Task CreateAsync_IsCaseInsensitive_WhenCheckingDuplicates()
    {
        _db.Categories.Add(new Category { Name = "Electronics" });
        await _db.SaveChangesAsync();

        var result = await _sut.CreateAsync(new CreateCategoryRequest("ELECTRONICS", null));

        Assert.That(result.Succeeded, Is.False);
    }

    [Test]
    public async Task CreateAsync_TrimsWhiteSpace_InName()
    {
        var result = await _sut.CreateAsync(new CreateCategoryRequest("  Tools  ", null));

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("Tools"));
    }

    [Test]
    public async Task CreateAsync_SetsProductCountToZero_OnNewCategory()
    {
        var result = await _sut.CreateAsync(new CreateCategoryRequest("New Category", null));

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.ProductCount, Is.EqualTo(0));
    }

    // ─── UpdateAsync ─────────────────────────────────────────

    [Test]
    public async Task UpdateAsync_UpdatesCategory_WhenValid()
    {
        var category = new Category { Name = "Old Name" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var result = await _sut.UpdateAsync(category.Id, new UpdateCategoryRequest("New Name", "Updated desc"));

        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Data!.Name, Is.EqualTo("New Name"));
        Assert.That(result.Data!.Description, Is.EqualTo("Updated desc"));
    }

    [Test]
    public async Task UpdateAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.UpdateAsync(999, new UpdateCategoryRequest("Name", null));

        Assert.That(result.Succeeded, Is.False);
    }

    [Test]
    public async Task UpdateAsync_ReturnsFailure_WhenDuplicateNameOnOtherCategory()
    {
        _db.Categories.AddRange(
            new Category { Name = "Electronics" },
            new Category { Name = "Clothing" });
        await _db.SaveChangesAsync();

        var clothing = _db.Categories.First(c => c.Name == "Clothing");
        var result = await _sut.UpdateAsync(clothing.Id, new UpdateCategoryRequest("Electronics", null));

        Assert.That(result.Succeeded, Is.False);
    }

    [Test]
    public async Task UpdateAsync_Succeeds_WhenKeepingSameName()
    {
        var category = new Category { Name = "Electronics" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var result = await _sut.UpdateAsync(category.Id, new UpdateCategoryRequest("Electronics", "Updated description"));

        Assert.That(result.Succeeded, Is.True);
    }

    [Test]
    public async Task UpdateAsync_ReturnsFailure_WhenNameIsEmpty()
    {
        var category = new Category { Name = "Electronics" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var result = await _sut.UpdateAsync(category.Id, new UpdateCategoryRequest("", null));

        Assert.That(result.Succeeded, Is.False);
    }

    // ─── DeleteAsync ─────────────────────────────────────────

    [Test]
    public async Task DeleteAsync_DeletesCategory_WhenNoProducts()
    {
        var category = new Category { Name = "Empty Category" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        var result = await _sut.DeleteAsync(category.Id);

        Assert.That(result.Succeeded, Is.True);
        Assert.That(_db.Categories.Count(), Is.EqualTo(0));
    }

    [Test]
    public async Task DeleteAsync_ReturnsFailure_WhenNotFound()
    {
        var result = await _sut.DeleteAsync(999);

        Assert.That(result.Succeeded, Is.False);
    }

    [Test]
    public async Task DeleteAsync_ReturnsFailure_WhenCategoryHasProducts()
    {
        var category = new Category { Name = "Electronics" };
        _db.Categories.Add(category);
        await _db.SaveChangesAsync();

        _db.Products.Add(new Product
        {
            Name = "Laptop", Price = 999m, CategoryId = category.Id,
            Stock = new Stock { QuantityAvailable = 10, QuantityReserved = 0, UpdatedAt = DateTime.UtcNow }
        });
        await _db.SaveChangesAsync();

        var result = await _sut.DeleteAsync(category.Id);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.First(), Does.Contain("associated products"));
    }
}

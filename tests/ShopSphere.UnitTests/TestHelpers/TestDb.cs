using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ShopSphere.Domain.Entities;
using ShopSphere.Infrastructure.Identity;
using ShopSphere.Infrastructure.Persistence;

namespace ShopSphere.UnitTests.TestHelpers;

// A fresh, empty database for every test, kept in memory with SQLite.
// It is very fast and needs no SQL Server, so these tests can run anywhere (also in CI).
//
// Usage:
//   using var testDb = new TestDb();
//   var db = testDb.Context;
public class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;

    public AppDbContext Context { get; }

    public TestDb()
    {
        // ":memory:" = the database lives only while this connection is open.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        Context = new SqliteAppDbContext(options);
        Context.Database.EnsureCreated(); // create all tables from our model
    }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }

    // ---------------- small helpers to add test data ----------------

    public ApplicationUser AddUser(string email = "customer@test.com")
    {
        var user = new ApplicationUser { Email = email, UserName = email, FirstName = "Test", LastName = "User" };
        Context.Users.Add(user);
        Context.SaveChanges();
        return user;
    }

    public Category AddCategory(string name = "Mobiles")
    {
        var category = new Category { Name = name };
        Context.Categories.Add(category);
        Context.SaveChanges();
        return category;
    }

    public Product AddProduct(Category category, string sku = "TEST-001", decimal price = 500, int stock = 10, bool isActive = true)
    {
        var product = new Product
        {
            Name = "Product " + sku,
            Sku = sku,
            Price = price,
            StockQuantity = stock,
            IsActive = isActive,
            CategoryId = category.Id
        };
        Context.Products.Add(product);
        Context.SaveChanges();
        return product;
    }

    public Address AddAddress(int userId)
    {
        var address = new Address
        {
            UserId = userId,
            FullName = "Test User",
            Phone = "9999999999",
            Line1 = "1 Test Street",
            City = "Pune",
            State = "MH",
            PostalCode = "411001",
            IsDefault = true
        };
        Context.Addresses.Add(address);
        Context.SaveChanges();
        return address;
    }
}

// SQL Server fills "RowVersion" by itself. SQLite cannot do that,
// so for the tests we turn RowVersion into a normal column. Everything else stays the same.
public class SqliteAppDbContext : AppDbContext
{
    public SqliteAppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Product>()
            .Property(p => p.RowVersion)
            .ValueGeneratedNever()
            .IsConcurrencyToken(false);
    }
}

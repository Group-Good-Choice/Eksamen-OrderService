using MongoDB.Driver;
using OrderServiceAPI.Models;

namespace OrderServiceAPI.Repositories;

public class OrderRepository : IOrderRepository
{
    private readonly IMongoCollection<ShippingOrder> _orders;

    public OrderRepository(IConfiguration configuration)
    {
        var connectionString = Environment.GetEnvironmentVariable("MONGODB_CONNECTION_STRING")
                               ?? configuration["MONGODB_CONNECTION_STRING"]
                               ?? "mongodb://localhost:27017";
        var databaseName = Environment.GetEnvironmentVariable("MONGODB_DATABASE_NAME")
                           ?? configuration["MONGODB_DATABASE_NAME"]
                           ?? "OrderDb";

        var client = new MongoClient(connectionString);
        var database = client.GetDatabase(databaseName);
        _orders = database.GetCollection<ShippingOrder>("ShippingOrders");
    }

    public async Task<List<ShippingOrder>> GetAllAsync() =>
        await _orders.Find(_ => true).ToListAsync();

    public async Task<List<ShippingOrder>> GetByDateRangeAsync(DateTime from, DateTime to)
    {
        var filter = Builders<ShippingOrder>.Filter.And(
            Builders<ShippingOrder>.Filter.Gte(o => o.CreatedAt, from.ToUniversalTime()),
            Builders<ShippingOrder>.Filter.Lte(o => o.CreatedAt, to.ToUniversalTime()));
        return await _orders.Find(filter).ToListAsync();
    }

    public Task<List<ShippingOrder>> GetTodaysOrdersAsync()
    {
        var startOfDay = DateTime.UtcNow.Date;
        var endOfDay = startOfDay.AddDays(1);
        return GetByDateRangeAsync(startOfDay, endOfDay);
    }

    public async Task<ShippingOrder?> GetByIdAsync(Guid id) =>
        await _orders.Find(o => o.Id == id).FirstOrDefaultAsync();

    public async Task<ShippingOrder> CreateAsync(ShippingOrder order)
    {
        order.Id = Guid.NewGuid();
        order.CreatedAt = DateTime.UtcNow;
        await _orders.InsertOneAsync(order);
        return order;
    }

    public async Task<bool> UpdateAsync(Guid id, ShippingOrder order)
    {
        order.Id = id;
        var result = await _orders.ReplaceOneAsync(o => o.Id == id, order);
        return result.ModifiedCount > 0;
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var result = await _orders.DeleteOneAsync(o => o.Id == id);
        return result.DeletedCount > 0;
    }

    /// <summary>Sets UserId to null on all orders belonging to a deleted user.</summary>
    public async Task NullifyUserAsync(Guid userId)
    {
        var filter = Builders<ShippingOrder>.Filter.Eq(o => o.UserId, userId);
        var update = Builders<ShippingOrder>.Update.Set(o => o.UserId, (Guid?)null);
        await _orders.UpdateManyAsync(filter, update);
    }
}

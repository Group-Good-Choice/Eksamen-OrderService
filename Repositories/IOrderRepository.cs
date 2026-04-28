using OrderServiceAPI.Models;

namespace OrderServiceAPI.Repositories;

public interface IOrderRepository
{
    Task<List<ShippingOrder>> GetAllAsync();
    Task<List<ShippingOrder>> GetByDateRangeAsync(DateTime from, DateTime to);
    Task<List<ShippingOrder>> GetTodaysOrdersAsync();
    Task<ShippingOrder?> GetByIdAsync(Guid id);
    Task<ShippingOrder> CreateAsync(ShippingOrder order);
    Task<bool> UpdateAsync(Guid id, ShippingOrder order);
    Task<bool> DeleteAsync(Guid id);
    Task NullifyUserAsync(Guid userId);
}

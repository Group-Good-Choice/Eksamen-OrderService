using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using OrderServiceAPI.Models;
using OrderServiceAPI.Repositories;
using System.Diagnostics;
using System.Net.Http.Json;

namespace OrderServiceAPI.Controllers;

[ApiController]
[Route("[controller]")]
public class OrderServiceController : ControllerBase
{
    private readonly IOrderRepository _repo;
    private readonly IHttpClientFactory _httpFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<OrderServiceController> _logger;

    public OrderServiceController(
        IOrderRepository repo,
        IHttpClientFactory httpFactory,
        IMemoryCache cache,
        ILogger<OrderServiceController> logger)
    {
        _repo = repo;
        _httpFactory = httpFactory;
        _cache = cache;
        _logger = logger;
    }

    [Authorize(Roles = "staff,admin")]
    [HttpGet]
    public async Task<ActionResult<List<ShippingOrder>>> GetAll()
    {
        _logger.LogInformation("GetAll orders called");
        return Ok(await _repo.GetAllAsync());
    }

    [Authorize(Roles = "staff,admin")]
    [HttpGet("range")]
    public async Task<ActionResult<List<ShippingOrder>>> GetByRange(
        [FromQuery] DateTime from,
        [FromQuery] DateTime to)
    {
        _logger.LogInformation("GetByRange called: {From} to {To}", from, to);
        return Ok(await _repo.GetByDateRangeAsync(from, to));
    }

    [Authorize(Roles = "staff,admin")]
    [HttpGet("today")]
    public async Task<ActionResult<List<ShippingOrder>>> GetToday()
    {
        _logger.LogInformation("GetToday orders called");
        return Ok(await _repo.GetTodaysOrdersAsync());
    }

    [Authorize]
    [HttpGet("{id}", Name = "GetOrderById")]
    public async Task<ActionResult<ShippingOrder>> GetById(Guid id)
    {
        _logger.LogInformation("GetById called for order {Id}", id);
        var order = await _repo.GetByIdAsync(id);
        if (order is null) return NotFound();
        return Ok(order);
    }

    [Authorize]
    [HttpPost]
    public async Task<ActionResult<ShippingOrder>> Create(ShippingOrder order)
    {
        _logger.LogInformation("Creating new order for user {UserId}", order.UserId);
        var created = await _repo.CreateAsync(order);
        return CreatedAtRoute("GetOrderById", new { id = created.Id }, created);
    }

    [Authorize(Roles = "staff,admin")]
    [HttpPut("{id}")]
    public async Task<ActionResult<ShippingOrder>> Update(Guid id, ShippingOrder order)
    {
        _logger.LogInformation("Updating order {Id}", id);
        var success = await _repo.UpdateAsync(id, order);
        if (!success) return NotFound();
        order.Id = id;
        return Ok(order);
    }

    [Authorize(Roles = "admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        _logger.LogInformation("Deleting order {Id}", id);
        var success = await _repo.DeleteAsync(id);
        if (!success) return NotFound();
        return NoContent();
    }

    // ── Enrichment helpers ────────────────────────────────────────────────

    /// <summary>Returns a product from the CatalogService. Result is cached for 10 minutes.</summary>
    [Authorize]
    [HttpGet("product/{productId}")]
    public async Task<IActionResult> GetProduct(Guid productId)
    {
        var cacheKey = $"product:{productId}";
        if (_cache.TryGetValue(cacheKey, out object? cached))
        {
            _logger.LogInformation("Cache HIT for product {ProductId}", productId);
            return Ok(cached);
        }

        _logger.LogInformation("Cache MISS for product {ProductId} — fetching from CatalogService", productId);
        var client = _httpFactory.CreateClient("CatalogService");
        var response = await client.GetAsync($"/api/products/{productId}");

        if (!response.IsSuccessStatusCode)
            return StatusCode((int)response.StatusCode);

        var product = await response.Content.ReadFromJsonAsync<object>();
        _cache.Set(cacheKey, product, TimeSpan.FromMinutes(10));

        return Ok(product);
    }

    /// <summary>Returns a user from UserService.</summary>
    [Authorize]
    [HttpGet("user/{userId}")]
    public async Task<IActionResult> GetUser(Guid userId)
    {
        _logger.LogInformation("Fetching user {UserId} from UserService", userId);
        var client = _httpFactory.CreateClient("UserService");
        var response = await client.GetAsync($"/user/{userId}");
        if (!response.IsSuccessStatusCode)
            return StatusCode((int)response.StatusCode);

        return Ok(await response.Content.ReadFromJsonAsync<object>());
    }

    [HttpGet("version")]
    public async Task<Dictionary<string, string>> GetVersion()
    {
        var properties = new Dictionary<string, string>();
        properties.Add("service", "Good Choice Order Service");
        var ver = FileVersionInfo.GetVersionInfo(typeof(Program).Assembly.Location).ProductVersion ?? "N/A";
        properties.Add("version", ver);
        try
        {
            var hostName = System.Net.Dns.GetHostName();
            var ips = await System.Net.Dns.GetHostAddressesAsync(hostName);
            properties.Add("ip-address", ips.First().MapToIPv4().ToString());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex.Message);
            properties.Add("ip-address", "Could not resolve IP-address");
        }
        return properties;
    }
}

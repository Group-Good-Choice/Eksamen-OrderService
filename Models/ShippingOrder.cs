using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace OrderServiceAPI.Models;

public class ShippingOrder
{
    [BsonId]
    [BsonRepresentation(BsonType.String)]
    public Guid Id { get; set; }

    [BsonRepresentation(BsonType.String)]
    public Guid? UserId { get; set; }

    public List<OrderItem> Items { get; set; } = new();

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string Status { get; set; } = "pending";
}

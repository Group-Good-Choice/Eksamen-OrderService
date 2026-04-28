using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace OrderServiceAPI.Models;

public class OrderItem
{
    [BsonRepresentation(BsonType.String)]
    public Guid ProductId { get; set; }

    public int Quantity { get; set; }
}

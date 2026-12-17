using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace Lkd.BuildDependencias.Api.Domain;

/// <summary>
/// Entidade persistida na coleção <c>products</c> do banco <c>lkd</c>.
/// O formato no Mongo é IDÊNTICO ao do repo Java (lkd-build-dependencias-5-java):
/// <c>{ _id: ObjectId, name, sku, price: decimal128, stock: int32, createdAt: date (UTC) }</c>.
/// </summary>
/// <remarks>
/// <see cref="BsonIgnoreExtraElementsAttribute"/> deixa o .NET tolerar campos extras
/// (ex.: o <c>_class</c> que o Spring Data grava por padrão).
/// </remarks>
[BsonIgnoreExtraElements]
public sealed class Product
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }

    [BsonElement("name")]
    public string Name { get; set; } = string.Empty;

    [BsonElement("sku")]
    public string Sku { get; set; } = string.Empty;

    /// <summary>
    /// decimal128 no Mongo: sem erro de ponto flutuante, igual ao BigDecimal do Java. O <c>decimal</c> do .NET e o
    /// Decimal128 guardam a ESCALA: <c>199.90</c> grava e volta como <c>199.90</c> (não <c>199.9</c>).
    /// </summary>
    [BsonElement("price")]
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Price { get; set; }

    [BsonElement("stock")]
    public int Stock { get; set; }

    [BsonElement("createdAt")]
    [BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime CreatedAt { get; set; }
}

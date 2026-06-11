namespace BadApi.Models;

// Simple business entity for the demo domain (Orders & Inventory).
public class Order
{
    public int Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public string Status { get; set; } = string.Empty;
}

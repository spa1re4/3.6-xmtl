public class Order
{
    public string OrderNumber { get; set; } = "";
    public DateTime? AcceptedAt { get; set; }
    public string Status { get; set; } = "";
    public decimal? Amount { get; set; }
}
using CsvHelper.Configuration;

public sealed class OrderMap : ClassMap<Order>
{
    public OrderMap()
    {
        Map(m => m.OrderNumber).Name("Номер заказа");
        Map(m => m.AcceptedAt).Name("Принят в обработку");
        Map(m => m.Status).Name("Статус");
        Map(m => m.Amount).Name("Сумма отправления");
    }
}
namespace Orders.Api;

public sealed class OrderStore
{
    readonly Dictionary<int, Customer> _customers = new()
    {
        [1] = new(1, "Ava Thompson", "gold"),
        [2] = new(2, "Noah Patel", "standard"),
        [3] = new(3, "Mia Chen", "silver"),
    };

    readonly Dictionary<int, Order> _orders = new()
    {
        [1001] = new(1001, 2, [new("KB-101", 1, 129.00m), new("IMP-220", 2, 24.50m, GstExempt: true)]),
        [1002] = new(1002, 1, [new("MN-270", 1, 349.00m)]),
        [1003] = new(1003, 3, [new("HD-310", 3, 19.90m)]),
        [1004] = new(1004, 0, [new("HD-310", 5, 20.00m)]),
        [1005] = new(1005, 42, [new("KB-120", 2, 25.00m), new("IMP-220", 1, 40.00m, GstExempt: true)]),
    };

    public Order? FindOrder(int id) => _orders.GetValueOrDefault(id);

    static readonly Customer Guest = new(0, "Guest", "standard");

    public Customer FindCustomer(int id) => _customers.GetValueOrDefault(id, Guest);
}

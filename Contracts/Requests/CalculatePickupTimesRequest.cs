namespace Contracts.Requests;

public class CalculatePickupTimesRequest
{
    public int RestaurantId { get; set; }

    public List<PickupTimeItemRequest> Items { get; set; } = new();
}

public class PickupTimeItemRequest
{
    public int FoodItemId { get; set; }

    public int Quantity { get; set; }
}
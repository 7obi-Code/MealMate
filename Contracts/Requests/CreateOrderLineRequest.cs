namespace Contracts.Requests
{
    public class CreateOrderLineRequest
    {
        public int FoodItemId { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }
    }
}
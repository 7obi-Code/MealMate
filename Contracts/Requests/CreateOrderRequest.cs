namespace Contracts.Requests
{
    public class CreateOrderRequest
    {
        public int RestaurantId { get; set; }
        public DateTime? RequestedPickupTime { get; set; }

        public CreateCustomerRequest Customer { get; set; } = new();

        public List<CreateOrderLineRequest> OrderLines { get; set; } = new();
    }
}
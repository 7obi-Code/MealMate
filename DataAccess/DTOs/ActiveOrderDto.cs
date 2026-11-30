using System;
using System.Collections.Generic;
using System.Text;

namespace DataAccess.DTOs;

public class ActiveOrderDto
{
    public int OrderId { get; set; }
    public string OrderStatus { get; set; } = "";
    public DateTime? RequestedPickupTime { get; set; }
    public DateTime? EstimatedReadyTime { get; set; }

    public List<ActiveOrderLineDto> OrderLines { get; set; } = new();
}

public class ActiveOrderLineDto
{
    public string FoodItemName { get; set; } = "";
    public int Quantity { get; set; }
}

using System;
using System.Collections.Generic;
using DataAccess.Enums;

namespace DataAccess.Model;

public class Order
{
    public int OrderId { get; set; }

    // Hvilken kunde har afgivet ordren?
    public int? CustomerId { get; set; }

    // Hvilken restaurant skal lave maden?
    public int RestaurantId { get; set; }

    public OrderType OrderType { get; set; } 
    public OrderStatus OrderStatus { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? RequestedPickupTime { get; set; }
    public DateTime? EstimatedReadyTime { get; set; }

    public decimal Total { get; set; }

    public List<OrderLine> OrderLines { get; set; } = new();
}

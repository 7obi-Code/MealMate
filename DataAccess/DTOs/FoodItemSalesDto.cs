using System;
using System.Collections.Generic;
using System.Text;

namespace DataAccess.DTOs;

public class FoodItemSalesDto
{
    public int FoodItemId { get; set; }
    public string FoodItemName { get; set; } = string.Empty;
    public int QuantitySold { get; set; }
}

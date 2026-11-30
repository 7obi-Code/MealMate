using DataAccess.Model;

namespace BusinessLogic.Interfaces
{
    public interface IFOrderService
    {
        int CreateOrder(Order order, Customer? customer);
    }
}
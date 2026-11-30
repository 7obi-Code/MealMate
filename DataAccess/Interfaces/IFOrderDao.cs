using DataAccess.Model;

namespace DataAccess.Interfaces
{
    public interface IFOrderDao
    {
        int CreateOrder(Order order, Customer? customer);
    }
}
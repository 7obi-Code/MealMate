using DataAccess.Model;
using System;
using System.Collections.Generic;
using System.Text;
using System.Data;

namespace DataAccess.Interfaces
{
    public interface IFCustomerDao
    {
        int CreateCustomer(
            Customer customer,
            IDbConnection connection,
            IDbTransaction transaction);

        Customer? GetCustomerById(int customerId);

        PostalCode? GetPostalCodeByCode(string postalCode);
    }
}
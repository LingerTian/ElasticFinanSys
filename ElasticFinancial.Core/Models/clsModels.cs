using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ElasticFinancial.Core.Models
{
    public class TransactionRequest
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public Account? SourceAccount { get; set; }
        public Account? TargetAccount { get; set; }
        public decimal? Amount { get; set; }
        public List<Fee>? Fees { get; set; }
        public DateTime RequestedAt { get; set; } = DateTime.UtcNow;
        public string? Currency { get; set; } = "USD";
    }

    public class Account
    {
        public string? Number { get; set; }
        public Balance? CurrentBalance { get; set; }
        public User? AccountHolder { get; set; }
        public string? RoutingNumber { get; set; }
    }

    public class Balance
    {
        public decimal Available { get; set; }
        public decimal Ledger { get; set; }
        public DateTime LastUpdated { get; set; }
    }

    public class User
    {
        public string? Name { get; set; }
        public Contact? Contact { get; set; }
        public string? UserId { get; set; }
    }

    public class Contact
    {
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public Address? Address { get; set; }
    }

    public class Address
    {
        public string? Street { get; set; }
        public string? City { get; set; }
        public string? ZipCode { get; set; }
    }

    public class Fee
    {
        public string? Type { get; set; }
        public decimal? Amount { get; set; }
        public string? Description { get; set; }

        public FeeCalculation? Calculate()
        {
            if (Amount == null) return null;
            return new FeeCalculation { CalculatedAmount = Amount.Value * 1.1m };
        }
    }

    public class FeeCalculation
    {
        public decimal CalculatedAmount { get; set; }
    }
}

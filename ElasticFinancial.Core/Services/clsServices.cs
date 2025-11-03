using ElasticFinancial.Core.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ElasticFinancial.Core.Services
{
    public class RiskAssessment
    {
        public string? Level { get; set; } // LOW, MEDIUM, HIGH
        public decimal? RiskScore { get; set; }
        public string? Reason { get; set; }
        public bool? Approved { get; set; }
    }

    public interface IExternalRiskService
    {
        Task<RiskAssessment> CheckTransactionRiskAsync(TransactionRequest request);
        Task<bool> IsServiceHealthyAsync();
    }

    public interface IBalanceService
    {
        Task<decimal> GetAccountBalanceAsync(string accountNumber);
        Task<bool> VerifySufficientFundsAsync(string accountNumber, decimal amount);
        Task UpdateBalanceAsync(string accountNumber, decimal newBalance);
    }
}

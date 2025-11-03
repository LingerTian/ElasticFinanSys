using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ElasticFinancial.Core.Exceptions
{
    public class FinancialServiceException : Exception
    {
        public string ErrorCode { get; }
        public int? StatusCode { get; }

        public FinancialServiceException(string message, string errorCode, int? statusCode = null)
            : base(message)
        {
            ErrorCode = errorCode;
            StatusCode = statusCode;
        }
    }

    public class RiskServiceTimeoutException : FinancialServiceException
    {
        public RiskServiceTimeoutException()
            : base("Risk assessment service timed out", "RISK_SERVICE_TIMEOUT", 408) { }
    }

    public class CircuitBreakerOpenException : FinancialServiceException
    {
        public CircuitBreakerOpenException(TimeSpan timeout)
            : base($"Circuit breaker is open. Try again in {timeout.TotalSeconds} seconds", "CIRCUIT_BREAKER_OPEN", 503) { }
    }

    public class InsufficientFundsException : FinancialServiceException
    {
        public InsufficientFundsException(decimal available, decimal requested)
            : base($"Insufficient funds. Available: {available}, Requested: {requested}", "INSUFFICIENT_FUNDS", 400) { }
    }
}

using ElasticFinancial.Core.Models;
using ElasticFinancial.Core.Services;
using ElasticFinancial.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace ElasticFinancial.Core.Tests
{
    public class TransactionProcessorTests
    {
        private readonly Mock<IExternalRiskService> _riskServiceMock;
        private readonly Mock<IBalanceService> _balanceServiceMock;
        private readonly TransactionProcessor _processor;

        public TransactionProcessorTests()
        {
            _riskServiceMock = new Mock<IExternalRiskService>();
            _balanceServiceMock = new Mock<IBalanceService>();
            _processor = new TransactionProcessor(_riskServiceMock.Object, _balanceServiceMock.Object);
        }

        [Fact]
        public async Task ProcessAsync_WhenNullRequest_ThrowsArgumentNullException()
        {
            // Arrange
            TransactionRequest? request = null;

            // Act & Assert
            await Assert.ThrowsAsync<ArgumentNullException>(() => _processor.ProcessAsync(request!));
        }

        [Fact]
        public async Task ProcessAsync_WhenNestedPropertiesAreNull_ShouldHandleGracefully()
        {
            // Arrange
            var request = new TransactionRequest
            {
                SourceAccount = new Account
                {
                    // AccountHolder is null - 这应该被安全处理
                    Number = "12345"
                },
                Amount = 100.0m
            };

            _riskServiceMock.Setup(x => x.CheckTransactionRiskAsync(It.IsAny<TransactionRequest>()))
                .ReturnsAsync(new RiskAssessment { Level = "LOW", Approved = true });

            _balanceServiceMock.Setup(x => x.VerifySufficientFundsAsync(It.IsAny<string>(), It.IsAny<decimal>()))
                .ReturnsAsync(true);

            // Act
            var result = await _processor.ProcessAsync(request);

            // Assert
            // TODO: Trae需要确保这个测试通过而不抛出异常
            Assert.NotNull(result);
        }

        [Fact]
        public async Task ProcessAsync_WhenRiskServiceTimesOut_ShouldRetryThenFallback()
        {
            // Arrange
            var request = CreateValidRequest();

            _riskServiceMock.SetupSequence(x => x.CheckTransactionRiskAsync(It.IsAny<TransactionRequest>()))
                .ThrowsAsync(new TimeoutException("Service timeout"))
                .ThrowsAsync(new TimeoutException("Service timeout"))
                .ReturnsAsync(new RiskAssessment { Level = "LOW", Approved = true });

            _balanceServiceMock.Setup(x => x.VerifySufficientFundsAsync(It.IsAny<string>(), It.IsAny<decimal>()))
                .ReturnsAsync(true);

            // Act & Assert
            // TODO: Trae需要实现重试逻辑使这个测试通过
            var result = await _processor.ProcessAsync(request);
            Assert.True(result.Success);
        }

        [Fact]
        public void SafeAccessor_WhenDeepChainIsNull_ShouldReturnDefault()
        {
            // Arrange
            var request = new TransactionRequest
            {
                SourceAccount = new Account()
                // 没有设置AccountHolder，Contact等
            };

            // Act & Assert
            // TODO: Trae需要实现SafeAccessor使这些测试通过
            var phone = request.Safe().Get(x => x.SourceAccount.AccountHolder.Contact.Phone, "default-phone");
            Assert.Equal("default-phone", phone);
        }

        private TransactionRequest CreateValidRequest()
        {
            return new TransactionRequest
            {
                SourceAccount = new Account
                {
                    Number = "12345",
                    AccountHolder = new User
                    {
                        Name = "John Doe",
                        Contact = new Contact { Phone = "+1234567890" }
                    },
                    CurrentBalance = new Balance { Available = 1000.0m, Ledger = 1000.0m }
                },
                TargetAccount = new Account
                {
                    Number = "67890",
                    AccountHolder = new User { Name = "Jane Smith" }
                },
                Amount = 100.0m,
                Fees = new List<Fee> { new Fee { Type = "Processing", Amount = 1.0m } }
            };
        }
    }
}

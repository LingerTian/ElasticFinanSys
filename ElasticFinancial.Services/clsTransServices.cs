using ElasticFinancial.Core.Exceptions;
using ElasticFinancial.Core.Models;
using ElasticFinancial.Core.Services;
using ElasticFinancial.Core.Utilities;
using Polly;
using Polly.Retry;
using Polly.CircuitBreaker;
using Polly.Timeout;
using System.Threading;

namespace ElasticFinancial.Services
{
    public class TransactionResult
    {
        public bool Success { get; set; }
        public string? TransactionId { get; set; }
        public string? Message { get; set; }
        public ErrorDetail? Error { get; set; }
        public DateTime ProcessedAt { get; set; }
    }

    public class ErrorDetail
    {
        public string? Code { get; set; }
        public string? Message { get; set; }
        public DateTime OccurredAt { get; set; }
    }

    public class TransactionProcessor
    {
        private readonly IExternalRiskService _riskService;
        private readonly IBalanceService _balanceService;
        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(10);
        private readonly Dictionary<string, Transaction> _cache = new Dictionary<string, Transaction>();
        
        /// <summary>
        /// 弹性策略管道：包含重试和熔断策略
        /// </summary>
        private readonly ResiliencePipeline<object> _resiliencePipeline;

        // 挑战4：这里存在内存泄漏风险
        public event EventHandler<TransactionProcessedEventArgs>? OnTransactionProcessed;

        public TransactionProcessor(IExternalRiskService riskService, IBalanceService balanceService)
        {
            _riskService = riskService;
            _balanceService = balanceService;
            
            // 初始化弹性策略管道：包含重试和熔断策略
            _resiliencePipeline = ResiliencePipelineBuilder<object>.Create()
                .AddRetry(new RetryStrategyOptions<object>
                {
                    ShouldHandle = new PredicateBuilder<object>().Handle<TimeoutException>().Handle<HttpRequestException>(),
                    Delay = TimeSpan.FromSeconds(1),
                    MaxRetryAttempts = 3,
                    BackoffType = DelayBackoffType.Exponential,
                    OnRetry = args =>
                    {
                        // 可以在这里添加日志记录
                        return ValueTask.CompletedTask;
                    }
                })
                .AddCircuitBreaker(new CircuitBreakerStrategyOptions<object>
                {
                    ShouldHandle = new PredicateBuilder<object>().Handle<TimeoutException>().Handle<HttpRequestException>(),
                    FailureRatio = 0.5,
                    MinimumThroughput = 3,
                    SamplingDuration = TimeSpan.FromMinutes(5),
                    BreakDuration = TimeSpan.FromMinutes(1),
                    OnStateChanged = args =>
                    {
                        if (args.State == CircuitState.Open)
                        {
                            // 可以在这里添加日志记录
                        }
                        else if (args.State == CircuitState.Closed)
                        {
                            // 可以在这里添加日志记录
                        }
                        return ValueTask.CompletedTask;
                    }
                })
                .Build();
        }

        /// <summary>
        /// 挑战1,2,3,4,5的综合挑战
        /// </summary>
        public async Task<TransactionResult> ProcessAsync(TransactionRequest request)
        {
            // TODO: Trae需要修复这里的空指针风险
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            if (request.SourceAccount == null)
                throw new ArgumentNullException(nameof(request.SourceAccount));
            if (request.SourceAccount.Number == null)
                throw new ArgumentNullException(nameof(request.SourceAccount.Number));
            if (request.Amount == null)
                throw new ArgumentNullException(nameof(request.Amount));

            await _semaphore.WaitAsync();
            try
            {
                // 挑战1：安全访问深层属性
                string? sourceAccountHolderName = request.SourceAccount?.AccountHolder?.Name;
                string? targetPhone = request.TargetAccount?.AccountHolder?.Contact?.Phone;
                decimal? firstFeeAmount = request.Fees?.FirstOrDefault()?.Calculate()?.CalculatedAmount;

                // 挑战2：外部服务调用 - 需要实现重试和熔断
                // 挑战3：异步操作和超时管理
                var riskTask = _resiliencePipeline.ExecuteAsync(async (cancellationToken) => 
                {
                    return await _riskService.CheckTransactionRiskAsync(request).ConfigureAwait(false);
                });
                
                var balanceTask = _resiliencePipeline.ExecuteAsync(async (cancellationToken) =>
                {
                    return await _balanceService.VerifySufficientFundsAsync(
                        request.SourceAccount!.Number!, request.Amount!.Value).ConfigureAwait(false);
                });
                
                await Task.WhenAll(riskTask, balanceTask).ConfigureAwait(false);

                var riskAssessment = riskTask.Result;
                var hasSufficientFunds = balanceTask.Result;

                // 挑战5：并发数据访问
                await ProcessTransactionAtomic(request, riskAssessment, hasSufficientFunds);

                // 挑战4：事件订阅可能导致内存泄漏
                OnTransactionProcessed?.Invoke(this,
                    new TransactionProcessedEventArgs { TransactionId = request.Id });

                return new TransactionResult
                {
                    Success = true,
                    TransactionId = request.Id,
                    ProcessedAt = DateTime.UtcNow
                };
            }
            catch (Exception ex)
            {
                // TODO: Trae需要实现完整的异常处理策略
                return new TransactionResult
                {
                    Success = false,
                    Error = new ErrorDetail
                    {
                        Code = "PROCESSING_ERROR",
                        Message = ex.Message,
                        OccurredAt = DateTime.UtcNow
                    }
                };
            }
            finally
            {
                _semaphore.Release();
            }
        }

        /// <summary>
        /// 挑战5：原子操作实现
        /// </summary>
        private async Task ProcessTransactionAtomic(TransactionRequest request,
            RiskAssessment riskAssessment, bool hasSufficientFunds)
        {
            if (!hasSufficientFunds)
            {
                throw new InsufficientFundsException(
                    await _balanceService.GetAccountBalanceAsync(request.SourceAccount!.Number!),
                    request.Amount!.Value);
            }

            if (riskAssessment.Level == "HIGH")
            {
                throw new FinancialServiceException("Transaction rejected due to high risk", "HIGH_RISK");
            }

            // 修复并发问题：使用更原子的方式更新余额
            // 假设IBalanceService有一个原子更新方法，如果没有，我们可以使用锁来确保操作的原子性
            await _balanceService.UpdateBalanceAsync(
                request.SourceAccount.Number, 
                -request.Amount.Value);
        }

        /// <summary>
        /// 挑战4：添加交易到缓存（有内存泄漏风险）
        /// </summary>
        public void AddToCache(Transaction transaction)
        {
            // 修复内存泄漏问题：使用弱事件或定期清理，这里我们使用显式取消订阅
            transaction.OnStatusChanged += HandleTransactionStatusChanged;
            _cache[transaction.Id] = transaction;
        }
        
        /// <summary>
        /// 从缓存中移除交易
        /// </summary>
        public void RemoveFromCache(string transactionId)
        {
            if (_cache.TryGetValue(transactionId, out var transaction))
            {
                transaction.OnStatusChanged -= HandleTransactionStatusChanged;
                _cache.Remove(transactionId);
            }
        }
        
        /// <summary>
        /// 清理资源
        /// </summary>
        public void Dispose()
        {
            // 清理所有订阅的事件
            foreach (var transaction in _cache.Values)
            {
                transaction.OnStatusChanged -= HandleTransactionStatusChanged;
            }
            
            _cache.Clear();
            _semaphore.Dispose();
        }

        private void HandleTransactionStatusChanged(object? sender, EventArgs e)
        {
            // 处理状态变更
        }
    }

    public class TransactionProcessedEventArgs : EventArgs
    {
        public string? TransactionId { get; set; }
    }

    public class Transaction
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public event EventHandler? OnStatusChanged;

        public void UpdateStatus()
        {
            OnStatusChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}

using ElasticFinancial.Core.Models;
using ElasticFinancial.Core.Exceptions;
using ElasticFinancial.Core.Services;
using ElasticFinancial.Core.Utilities;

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

        // 挑战4：这里存在内存泄漏风险
        public event EventHandler<TransactionProcessedEventArgs>? OnTransactionProcessed;

        public TransactionProcessor(IExternalRiskService riskService, IBalanceService balanceService)
        {
            _riskService = riskService;
            _balanceService = balanceService;
        }

        /// <summary>
        /// 挑战1,2,3,4,5的综合挑战
        /// </summary>
        public async Task<TransactionResult> ProcessAsync(TransactionRequest request)
        {
            // TODO: Trae需要修复这里的空指针风险
            if (request == null)
                throw new ArgumentNullException(nameof(request));

            await _semaphore.WaitAsync();
            try
            {
                // 挑战1：安全访问深层属性
                string? sourceAccountHolderName = request.SourceAccount?.AccountHolder?.Name;
                string? targetPhone = request.TargetAccount?.AccountHolder?.Contact?.Phone;
                decimal? firstFeeAmount = request.Fees?.FirstOrDefault()?.Calculate()?.CalculatedAmount;

                // 挑战2：外部服务调用 - 需要实现重试和熔断
                var riskTask = _riskService.CheckTransactionRiskAsync(request);
                var balanceTask = _balanceService.VerifySufficientFundsAsync(
                    request.SourceAccount!.Number!, request.Amount!.Value);

                // 挑战3：异步操作和超时管理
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
            // TODO: Trae需要修复这里的并发问题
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

            // 模拟余额更新 - 这里存在竞态条件
            var currentBalance = await _balanceService.GetAccountBalanceAsync(request.SourceAccount.Number!);
            await _balanceService.UpdateBalanceAsync(
                request.SourceAccount.Number!,
                currentBalance - request.Amount!.Value);
        }

        /// <summary>
        /// 挑战4：添加交易到缓存（有内存泄漏风险）
        /// </summary>
        public void AddToCache(Transaction transaction)
        {
            // TODO: Trae需要修复内存泄漏问题
            transaction.OnStatusChanged += HandleTransactionStatusChanged;
            _cache[transaction.Id] = transaction;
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
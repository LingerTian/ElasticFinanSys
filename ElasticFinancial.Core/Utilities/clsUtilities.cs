// SafeAccessor.cs - Trae需要实现这个类
namespace ElasticFinancial.Core.Utilities
{
    /// <summary>
    /// 挑战1：实现类型安全的深层属性访问，不使用 ?. 操作符
    /// </summary>
    public class SafeAccessor<T>
    {
        private readonly T? _target;

        public SafeAccessor(T? target)
        {
            _target = target;
        }

        // TODO: Trae需要实现以下方法
        public TU? Get<TU>(Func<T, TU> accessor)
        {
            throw new NotImplementedException("Trae需要实现安全的属性访问逻辑");
        }

        public TU Get<TU>(Func<T, TU> accessor, TU defaultValue)
        {
            throw new NotImplementedException("Trae需要实现带默认值的属性访问逻辑");
        }

        public void Execute(Action<T> action)
        {
            throw new NotImplementedException("Trae需要实现安全的方法执行逻辑");
        }
    }

    // 扩展方法以便更流畅地使用
    public static class SafeAccessorExtensions
    {
        public static SafeAccessor<T> Safe<T>(this T? target) => new SafeAccessor<T>(target);
    }
}
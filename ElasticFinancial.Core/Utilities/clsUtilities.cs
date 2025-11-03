using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ElasticFinancial.Core.Utilities
{
    public class SafeAccessor<T>
    {
        private readonly T? _target;

        public SafeAccessor(T? target)
        {
            _target = target;
        }

        public TU? Get<TU>(Func<T, TU> accessor)
        {
            if (_target == null)
                return default;

            try
            {
                return accessor(_target);
            }
            catch (NullReferenceException)
            {
                return default;
            }
        }

        public TU Get<TU>(Func<T, TU> accessor, TU defaultValue)
        {
            return Get(accessor) ?? defaultValue;
        }

        public void Execute(Action<T> action)
        {
            if (_target != null)
            {
                try
                {
                    action(_target);
                }
                catch (NullReferenceException)
                {
                    // 忽略空引用异常
                }
            }
        }
    }

    // 扩展方法以便更流畅地使用
    public static class SafeAccessorExtensions
    {
        public static SafeAccessor<T> Safe<T>(this T? target) => new SafeAccessor<T>(target);
    }
}

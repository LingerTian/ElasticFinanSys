using Moq;

namespace ElasticFinancial.Core.Tests
{
    // 这个类只是为了兼容现有的测试代码，实际上应该直接使用Moq.Mock
    internal class Mock<T> : Moq.Mock<T> where T : class
    {
    }
}
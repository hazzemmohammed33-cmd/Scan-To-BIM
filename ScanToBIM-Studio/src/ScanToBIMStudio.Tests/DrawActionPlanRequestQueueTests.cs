using ScanToBIMStudio.Bridge;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class DrawActionPlanRequestQueueTests
    {
        [Fact]
        public void Queue_AllowsOnlyOnePendingOrExecutingRequest()
        {
            var queue = new DrawActionPlanRequestQueue();
            var first = new DrawActionPlanRequest { RequestId = "first" };
            var second = new DrawActionPlanRequest { RequestId = "second" };

            Assert.True(queue.TryEnqueue(first, out string firstRejection));
            Assert.Equal(string.Empty, firstRejection);
            Assert.False(queue.TryEnqueue(second, out string secondRejection));
            Assert.Contains("already queued", secondRejection);

            DrawActionPlanRequest? consumed = queue.TryConsume();

            Assert.Same(first, consumed);
            Assert.False(queue.TryEnqueue(second, out _));

            queue.Complete();

            Assert.True(queue.TryEnqueue(second, out _));
        }

        [Fact]
        public void Clear_RemovesPendingAndExecutingState()
        {
            var queue = new DrawActionPlanRequestQueue();

            Assert.True(queue.TryEnqueue(new DrawActionPlanRequest { RequestId = "first" }, out _));
            Assert.NotNull(queue.TryConsume());

            queue.Clear();

            Assert.True(queue.TryEnqueue(new DrawActionPlanRequest { RequestId = "second" }, out _));
        }
    }
}

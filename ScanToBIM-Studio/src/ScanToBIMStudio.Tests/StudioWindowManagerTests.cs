using ScanToBIMStudio.Services;
using Xunit;

namespace ScanToBIMStudio.Tests
{
    public sealed class StudioWindowManagerTests
    {
        [Fact]
        public void ShowOrFocus_ReusesExistingVisibleWindow()
        {
            var manager = new StudioWindowManager();
            var window = new FakeStudioWindow();

            IStudioWindow first = manager.ShowOrFocus(() => window);
            IStudioWindow second = manager.ShowOrFocus(() => new FakeStudioWindow());

            Assert.Same(first, second);
            Assert.Equal(2, window.ActivateCount);
            Assert.Equal(1, window.ShowCount);
            Assert.True(manager.IsOpen);
        }

        [Fact]
        public void Close_RemovesCurrentWindow()
        {
            var manager = new StudioWindowManager();
            var window = new FakeStudioWindow();

            manager.ShowOrFocus(() => window);
            manager.Close();

            Assert.False(manager.IsOpen);
            Assert.Equal(1, window.CloseCount);
        }

        private sealed class FakeStudioWindow : IStudioWindow
        {
            public bool IsVisible { get; private set; } = true;
            public int ShowCount { get; private set; }
            public int ActivateCount { get; private set; }
            public int CloseCount { get; private set; }

            public void Show()
            {
                ShowCount++;
                IsVisible = true;
            }

            public void Activate() => ActivateCount++;

            public void Close()
            {
                CloseCount++;
                IsVisible = false;
            }
        }
    }
}

namespace ScanToBIMStudio.Services
{
    public interface IStudioWindow
    {
        bool IsVisible { get; }
        void Show();
        void Activate();
        void Close();
    }

    public sealed class StudioWindowManager
    {
        private IStudioWindow? _window;

        public bool IsOpen => _window is { IsVisible: true };

        public IStudioWindow ShowOrFocus(Func<IStudioWindow> factory)
        {
            if (_window is { IsVisible: true })
            {
                _window.Activate();
                return _window;
            }

            _window = factory();
            _window.Show();
            _window.Activate();
            return _window;
        }

        public void Close()
        {
            if (_window is null)
            {
                return;
            }

            _window.Close();
            _window = null;
        }

        public void TryWithOpenWindow(Action<IStudioWindow> action)
        {
            if (_window is { IsVisible: true })
            {
                action(_window);
            }
        }
    }
}

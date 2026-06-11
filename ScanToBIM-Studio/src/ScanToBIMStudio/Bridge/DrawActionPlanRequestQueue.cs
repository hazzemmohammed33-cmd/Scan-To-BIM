using System;

namespace ScanToBIMStudio.Bridge
{
    public sealed class DrawActionPlanRequestQueue
    {
        private readonly object _gate = new object();
        private DrawActionPlanRequest? _request;
        private bool _executing;

        public bool TryEnqueue(DrawActionPlanRequest request, out string rejection)
        {
            lock (_gate)
            {
                if (_request != null || _executing)
                {
                    rejection = "A Revit draw request is already queued or executing.";
                    return false;
                }

                _request = request;
                rejection = string.Empty;
                return true;
            }
        }

        public DrawActionPlanRequest? TryConsume()
        {
            lock (_gate)
            {
                if (_request == null)
                {
                    return null;
                }

                DrawActionPlanRequest request = _request;
                _request = null;
                _executing = true;
                return request;
            }
        }

        public void Complete()
        {
            lock (_gate)
            {
                _executing = false;
            }
        }

        public void Clear()
        {
            lock (_gate)
            {
                _request = null;
                _executing = false;
            }
        }
    }
}

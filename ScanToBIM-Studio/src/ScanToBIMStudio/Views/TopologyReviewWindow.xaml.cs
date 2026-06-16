using System.Windows;

namespace ScanToBIMStudio.Views
{
    public enum TopologyReviewResult
    {
        Cancelled,
        ConfirmedForCreation,
        AddedToDrawQueue
    }

    public partial class TopologyReviewWindow : Window
    {
        public TopologyReviewWindow(TopologyReviewViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        public TopologyReviewResult ReviewResult { get; private set; } =
            TopologyReviewResult.Cancelled;

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureCanConfirm())
            {
                return;
            }
            ReviewResult = TopologyReviewResult.ConfirmedForCreation;
            DialogResult = true;
        }

        private void AddToQueue_Click(object sender, RoutedEventArgs e)
        {
            if (!EnsureCanConfirm())
            {
                return;
            }
            ReviewResult = TopologyReviewResult.AddedToDrawQueue;
            DialogResult = true;
        }

        private bool EnsureCanConfirm()
        {
            var viewModel = (TopologyReviewViewModel)DataContext;
            if (!viewModel.CanConfirm)
            {
                MessageBox.Show(
                    viewModel.StatusText,
                    "ScanToBIM Studio",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return false;
            }
            return true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            ReviewResult = TopologyReviewResult.Cancelled;
            DialogResult = false;
        }
    }
}

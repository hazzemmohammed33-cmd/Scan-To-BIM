using System.Windows;

namespace ScanToBIMStudio.Views
{
    public partial class TopologyReviewWindow : Window
    {
        public TopologyReviewWindow(TopologyReviewViewModel viewModel)
        {
            InitializeComponent();
            DataContext = viewModel;
        }

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            var viewModel = (TopologyReviewViewModel)DataContext;
            if (!viewModel.CanConfirm)
            {
                MessageBox.Show(
                    viewModel.StatusText,
                    "ScanToBIM Studio",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}

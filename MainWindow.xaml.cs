using ReHatsuonTool.Localization;
using ReHatsuonTool.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace ReHatsuonTool;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private FrameworkElement? _currentPageGrid;

    public MainWindow()
    {
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
        InitializeComponent();

        _currentPageGrid = SetupPage;
        SetupPage.Opacity = 1.0;

        // Manually trigger initial page after all controls are loaded
        NavSetup.IsChecked = true;
    }

    private void SwitchPage(FrameworkElement showPage)
    {
        if (_currentPageGrid == showPage)
            return;

        var hidePage = _currentPageGrid;

        if (hidePage != null)
        {
            var fadeOut = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(150));
            fadeOut.Completed += (_, _) =>
            {
                hidePage.Visibility = Visibility.Collapsed;

                showPage.Visibility = Visibility.Visible;
                showPage.Opacity = 0.0;
                var fadeIn = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(150));
                showPage.BeginAnimation(UIElement.OpacityProperty, fadeIn);
            };
            hidePage.BeginAnimation(UIElement.OpacityProperty, fadeOut);
        }
        else
        {
            showPage.Visibility = Visibility.Visible;
            showPage.Opacity = 1.0;
        }

        _currentPageGrid = showPage;
    }

    private void NavSetup_Checked(object sender, RoutedEventArgs e)
    {
        _viewModel.Navigate(PageType.Setup);
        SwitchPage(SetupPage);
    }

    private void NavAdd_Checked(object sender, RoutedEventArgs e)
    {
        _viewModel.Navigate(PageType.AddLines);
        SwitchPage(AddLinesPage);
    }

    private void NavSave_Checked(object sender, RoutedEventArgs e)
    {
        _viewModel.Navigate(PageType.Save);
        SwitchPage(SavePage);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!ConfirmClose())
        {
            e.Cancel = true;
            return;
        }

        base.OnClosing(e);
    }

    /// <summary>
    /// Asks before dropping lines that were typed but never written to a CSV or the project.
    /// Returns false when the user wants to keep editing. Defaults to "keep" so a stray Enter
    /// cannot throw the work away, and is skipped during a Windows shutdown where a modal
    /// dialog would hold the session up.
    /// </summary>
    private bool ConfirmClose()
    {
        if (App.IsSessionEnding || !_viewModel.HasUnsavedLines)
            return true;

        var result = MessageBox.Show(
            this,
            Texts.ExitUnsavedLinesMessage,
            Texts.ExitUnsavedLinesTitle,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        return result == MessageBoxResult.Yes;
    }

    private void VersionText_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_viewModel.HasUpdate)
            _viewModel.OpenReleasePageCommand.Execute(null);
    }
}

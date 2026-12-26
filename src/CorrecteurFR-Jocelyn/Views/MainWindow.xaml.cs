using System.Windows;
using System.Windows.Controls;
using CorrecteurFRJocelyn.ViewModels;

namespace CorrecteurFRJocelyn.Views;

public partial class MainWindow : Window
{
    private const double StackedBreakpointWidth = 820;
    private bool _isStacked;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) =>
        {
            ApplyResponsiveLayout(ActualWidth);
            OriginalTextBox.Focus();
        };
        SizeChanged += (_, e) => ApplyResponsiveLayout(e.NewSize.Width);
    }

    private void ApplyResponsiveLayout(double width)
    {
        bool shouldStack = width < StackedBreakpointWidth;
        if (shouldStack == _isStacked)
        {
            return;
        }

        _isStacked = shouldStack;

        if (_isStacked)
        {
            // Disposition verticale pour les fenêtres étroites
            SplitterCol.Width = new GridLength(0);
            RightCol.Width = new GridLength(0);
            RightCol.MinWidth = 0;

            TopRow.Height = new GridLength(1, GridUnitType.Star);
            MidRow.Height = new GridLength(14);
            BottomRow.Height = new GridLength(1, GridUnitType.Star);

            Grid.SetRow(OriginalCard, 0);
            Grid.SetColumn(OriginalCard, 0);

            Grid.SetRow(CorrectedCard, 2);
            Grid.SetColumn(CorrectedCard, 0);

            PanelSplitter.Visibility = Visibility.Collapsed;
        }
        else
        {
            // Disposition côte à côte pour les écrans larges
            LeftCol.Width = new GridLength(1, GridUnitType.Star);
            SplitterCol.Width = new GridLength(18);
            RightCol.Width = new GridLength(1, GridUnitType.Star);
            RightCol.MinWidth = 240;

            TopRow.Height = new GridLength(1, GridUnitType.Star);
            MidRow.Height = new GridLength(0);
            BottomRow.Height = new GridLength(0);

            Grid.SetRow(OriginalCard, 0);
            Grid.SetColumn(OriginalCard, 0);

            Grid.SetRow(CorrectedCard, 0);
            Grid.SetColumn(CorrectedCard, 2);

            PanelSplitter.Visibility = Visibility.Visible;
        }
    }
}

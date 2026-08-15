using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using InvoiceOcr.App.Models;
using InvoiceOcr.App.Services;

namespace InvoiceOcr.App;

public partial class PrintPreviewWindow : Window
{
    private const double MinimumZoom = 0.1;
    private const double MaximumZoom = 3.0;
    private const double ZoomStep = 0.15;
    private readonly IReadOnlyList<InvoiceRecord> _records;
    private readonly PrintPreviewSession _session;
    private BitmapSource? _currentImage;
    private double _zoom = 1;
    private bool _fitToWindow = true;

    public PrintPreviewWindow(IReadOnlyList<InvoiceRecord> records)
    {
        InitializeComponent();
        _records = records;
        _session = new PrintPreviewSession(records);
        Loaded += (_, _) => ShowCurrentPage();
    }

    private void PreviousButton_Click(object sender, RoutedEventArgs e)
    {
        _session.GoPrevious();
        ShowCurrentPage();
    }

    private void NextButton_Click(object sender, RoutedEventArgs e)
    {
        _session.GoNext();
        ShowCurrentPage();
    }

    private void ZoomOutButton_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom - ZoomStep);

    private void ZoomInButton_Click(object sender, RoutedEventArgs e) => SetZoom(_zoom + ZoomStep);

    private void FitButton_Click(object sender, RoutedEventArgs e)
    {
        _fitToWindow = true;
        FitPageToWindow();
    }

    private void PreviewScrollViewer_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_fitToWindow) FitPageToWindow();
    }

    private void PrintButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!BatchPrintService.ShowPrintDialogAndPrint(this, _records)) return;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"打印失败：{ex.Message}", "打印错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Left:
                PreviousButton_Click(sender, e);
                e.Handled = true;
                break;
            case Key.Right:
                NextButton_Click(sender, e);
                e.Handled = true;
                break;
            case Key.Add:
            case Key.OemPlus:
                ZoomInButton_Click(sender, e);
                e.Handled = true;
                break;
            case Key.Subtract:
            case Key.OemMinus:
                ZoomOutButton_Click(sender, e);
                e.Handled = true;
                break;
        }
    }

    private void ShowCurrentPage()
    {
        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            _currentImage = BatchPrintService.LoadPageBitmap(_session.CurrentRecord);
            PreviewImage.Source = _currentImage;
            FileNameTextBlock.Text = _session.CurrentRecord.FileName;
            PageNumberTextBlock.Text = $"{_session.CurrentPageNumber} / {_session.PageCount}";
            PreviousButton.IsEnabled = _session.CanGoPrevious;
            NextButton.IsEnabled = _session.CanGoNext;
            if (_fitToWindow) FitPageToWindow();
            else ApplyZoom();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"无法生成第 {_session.CurrentPageNumber} 页预览：{ex.Message}",
                "预览错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    private void FitPageToWindow()
    {
        if (_currentImage is null || PreviewScrollViewer.ActualWidth <= 80 || PreviewScrollViewer.ActualHeight <= 80) return;

        var availableWidth = PreviewScrollViewer.ActualWidth - 80;
        var availableHeight = PreviewScrollViewer.ActualHeight - 80;
        _zoom = Math.Clamp(
            Math.Min(availableWidth / _currentImage.Width, availableHeight / _currentImage.Height),
            MinimumZoom,
            MaximumZoom);
        ApplyZoom();
    }

    private void SetZoom(double zoom)
    {
        _fitToWindow = false;
        _zoom = Math.Clamp(zoom, MinimumZoom, MaximumZoom);
        ApplyZoom();
    }

    private void ApplyZoom()
    {
        if (_currentImage is null) return;
        PageBorder.Width = Math.Max(1, _currentImage.Width * _zoom) + PageBorder.Padding.Left + PageBorder.Padding.Right;
        PageBorder.Height = Math.Max(1, _currentImage.Height * _zoom) + PageBorder.Padding.Top + PageBorder.Padding.Bottom;
        ZoomTextBlock.Text = $"{_zoom:P0}";
    }
}

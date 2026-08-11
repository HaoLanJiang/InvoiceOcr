using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using InvoiceOcr.App.Models;
using InvoiceOcr.App.Services;
using Microsoft.Win32;

namespace InvoiceOcr.App;

public partial class MainWindow : Window
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".tif", ".tiff"
    };
    private readonly OcrService _ocrService = new();
    private readonly ExcelExportService _excelExportService = new();
    private CancellationTokenSource? _recognitionCancellation;

    public ObservableCollection<InvoiceRecord> Records { get; } = [];

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        Closed += (_, _) => _ocrService.Dispose();
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "选择发票图片所在文件夹", Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        FolderPathTextBox.Text = dialog.FolderName;
        LoadImages(dialog.FolderName);
    }

    private void LoadImages(string folderPath)
    {
        Records.Clear();
        var searchOption = IncludeSubfoldersCheckBox.IsChecked == true ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        try
        {
            foreach (var path in Directory.EnumerateFiles(folderPath, "*.*", searchOption)
                         .Where(path => SupportedExtensions.Contains(Path.GetExtension(path)))
                         .OrderBy(path => path, StringComparer.CurrentCultureIgnoreCase))
            {
                Records.Add(new InvoiceRecord(path));
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            MessageBox.Show($"部分目录无法访问：{ex.Message}", "读取提示", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        ImageCountTextBlock.Text = $"{Records.Count} 张";
        RecognizeAllButton.IsEnabled = Records.Count > 0;
        RecognizeSelectedButton.IsEnabled = false;
        ExportButton.IsEnabled = false;
        StatusTextBlock.Text = Records.Count == 0 ? "未找到支持的图片" : $"已载入 {Records.Count} 张图片";
        InvoiceGrid.SelectedIndex = Records.Count > 0 ? 0 : -1;
    }

    private void InvoiceGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (InvoiceGrid.SelectedItem is not InvoiceRecord record)
        {
            PreviewImage.Source = null;
            PreviewPlaceholder.Visibility = Visibility.Visible;
            DetailsPanel.DataContext = null;
            DetailsPanel.IsEnabled = false;
            RecognizeSelectedButton.IsEnabled = false;
            return;
        }
        DetailsPanel.DataContext = record;
        DetailsPanel.IsEnabled = true;
        RecognizeSelectedButton.IsEnabled = _recognitionCancellation is null;
        ShowPreview(record.FilePath);
    }

    private void ShowPreview(string path)
    {
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = stream;
            bitmap.EndInit();
            bitmap.Freeze();
            PreviewImage.Source = bitmap;
            PreviewPlaceholder.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex)
        {
            PreviewImage.Source = null;
            PreviewPlaceholder.Text = $"无法预览\n{ex.Message}";
            PreviewPlaceholder.Visibility = Visibility.Visible;
        }
    }

    private async void RecognizeSelectedButton_Click(object sender, RoutedEventArgs e)
    {
        if (InvoiceGrid.SelectedItem is InvoiceRecord record) await RecognizeAsync([record]);
    }

    private async void RecognizeAllButton_Click(object sender, RoutedEventArgs e) => await RecognizeAsync(Records.ToList());

    private async Task RecognizeAsync(IReadOnlyList<InvoiceRecord> records)
    {
        if (records.Count == 0 || _recognitionCancellation is not null) return;
        _recognitionCancellation = new CancellationTokenSource();
        SetBusy(true);
        ProgressBar.Maximum = records.Count;
        ProgressBar.Value = 0;
        try
        {
            for (var index = 0; index < records.Count; index++)
            {
                _recognitionCancellation.Token.ThrowIfCancellationRequested();
                var record = records[index];
                record.Status = "识别中";
                StatusTextBlock.Text = $"正在识别 {index + 1}/{records.Count}：{record.FileName}";
                try
                {
                    var result = await Task.Run(() => _ocrService.Recognize(record.FilePath, _recognitionCancellation.Token), _recognitionCancellation.Token);
                    record.Apply(result);
                    record.Status = "已完成";
                }
                catch (OperationCanceledException)
                {
                    record.Status = "已取消";
                    throw;
                }
                catch (Exception ex)
                {
                    record.Status = "失败";
                    record.ErrorMessage = ex.Message;
                }
                ProgressBar.Value = index + 1;
            }
            var successCount = records.Count(item => item.Status == "已完成");
            StatusTextBlock.Text = $"识别完成：成功 {successCount} 张，失败 {records.Count - successCount} 张";
        }
        catch (OperationCanceledException)
        {
            StatusTextBlock.Text = "识别任务已取消";
        }
        finally
        {
            _recognitionCancellation.Dispose();
            _recognitionCancellation = null;
            SetBusy(false);
            ExportButton.IsEnabled = Records.Any(item => item.Status == "已完成");
        }
    }

    private void SetBusy(bool busy)
    {
        BrowseButton.IsEnabled = !busy;
        RecognizeAllButton.IsEnabled = !busy && Records.Count > 0;
        RecognizeSelectedButton.IsEnabled = !busy && InvoiceGrid.SelectedItem is not null;
        ExportButton.IsEnabled = !busy && Records.Any(item => item.Status == "已完成");
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => _recognitionCancellation?.Cancel();

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        var completed = Records.Where(item => item.Status == "已完成").ToList();
        if (completed.Count == 0)
        {
            MessageBox.Show("请先完成至少一张图片的识别。", "导出提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var dialog = new SaveFileDialog
        {
            Title = "导出识别结果", Filter = "Excel 工作簿 (*.xlsx)|*.xlsx",
            FileName = $"发票识别结果_{DateTime.Now:yyyyMMdd_HHmm}.xlsx", DefaultExt = ".xlsx", AddExtension = true
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            _excelExportService.Export(dialog.FileName, completed);
            StatusTextBlock.Text = $"已导出 {completed.Count} 条记录：{dialog.FileName}";
            MessageBox.Show("Excel 导出完成。", "导出成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"导出失败：{ex.Message}", "导出错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

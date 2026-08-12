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
    private readonly OcrService _ocrService = new();
    private readonly ExcelExportService _excelExportService = new();
    private CancellationTokenSource? _recognitionCancellation;
    private bool _isBusy;

    public ObservableCollection<InvoiceRecord> Records { get; } = [];

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        Closed += (_, _) => _ocrService.Dispose();
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = "选择发票图片或 PDF 所在文件夹", Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        FolderPathTextBox.Text = dialog.FolderName;
        LoadDocuments(dialog.FolderName);
    }

    private void LoadDocuments(string folderPath)
    {
        Records.Clear();
        var searchOption = IncludeSubfoldersCheckBox.IsChecked == true ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
        try
        {
            foreach (var path in Directory.EnumerateFiles(folderPath, "*.*", searchOption)
                         .Where(DocumentFormatService.IsSupported)
                         .OrderBy(path => path, StringComparer.CurrentCultureIgnoreCase))
            {
                try
                {
                if (DocumentFormatService.GetFormat(path) == SupportedDocumentFormat.Pdf)
                    {
                        var pageCount = PdfRenderService.GetPageCount(path);
                        for (var pageIndex = 0; pageIndex < pageCount; pageIndex++) Records.Add(new InvoiceRecord(path, pageIndex));
                    }
                    else
                    {
                        Records.Add(new InvoiceRecord(path));
                    }
                }
                catch (Exception ex)
                {
                    Records.Add(new InvoiceRecord(path) { Status = InvoiceRecognitionStatus.Failed, ErrorMessage = ex.Message });
                }
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            MessageBox.Show($"部分目录无法访问：{ex.Message}", "读取提示", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        DocumentCountTextBlock.Text = $"{Records.Count} 个";
        RefreshCommandState();
        StatusTextBlock.Text = Records.Count == 0 ? "未找到支持的图片或 PDF" : $"已载入 {Records.Count} 个文件";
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
            RefreshCommandState();
            return;
        }
        DetailsPanel.DataContext = record;
        DetailsPanel.IsEnabled = true;
        RefreshCommandState();
        ShowPreview(record);
    }

    private void ShowPreview(InvoiceRecord record)
    {
        try
        {
            if (DocumentFormatService.GetFormat(record.FilePath) == SupportedDocumentFormat.Pdf)
            {
                PreviewImage.Source = PdfRenderService.RenderPreview(record.FilePath, record.PdfPageIndex ?? 0);
                PreviewPlaceholder.Visibility = Visibility.Collapsed;
                return;
            }
            using var stream = File.Open(record.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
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

    private void PrintAllButton_Click(object sender, RoutedEventArgs e)
    {
        if (Records.Count == 0) return;
        try
        {
            if (!BatchPrintService.ShowPrintDialogAndPrint(this, Records.ToList())) return;
            StatusTextBlock.Text = $"已提交 {Records.Count} 页发票到打印机";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"打印失败：{ex.Message}", "打印错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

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
                record.Status = InvoiceRecognitionStatus.Recognizing;
                StatusTextBlock.Text = $"正在识别 {index + 1}/{records.Count}：{record.FileName}";
                try
                {
                    var result = await Task.Run(() => _ocrService.Recognize(record.FilePath, record.PdfPageIndex, _recognitionCancellation.Token), _recognitionCancellation.Token);
                    record.Apply(result);
                    record.Status = InvoiceRecognitionStatus.Completed;
                }
                catch (OperationCanceledException)
                {
                    record.Status = InvoiceRecognitionStatus.Cancelled;
                    throw;
                }
                catch (Exception ex)
                {
                    record.Status = InvoiceRecognitionStatus.Failed;
                    record.ErrorMessage = ex.Message;
                }
                ProgressBar.Value = index + 1;
            }
            var successCount = records.Count(item => item.Status == InvoiceRecognitionStatus.Completed);
            StatusTextBlock.Text = $"识别完成：成功 {successCount} 个，失败 {records.Count - successCount} 个";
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
        }
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        RefreshCommandState();
    }

    private void RefreshCommandState()
    {
        BrowseButton.IsEnabled = !_isBusy;
        RecognizeAllButton.IsEnabled = !_isBusy && Records.Count > 0;
        PrintAllButton.IsEnabled = !_isBusy && Records.Count > 0;
        RecognizeSelectedButton.IsEnabled = !_isBusy && InvoiceGrid.SelectedItem is not null;
        ExportButton.IsEnabled = !_isBusy && Records.Any(item => item.Status == InvoiceRecognitionStatus.Completed);
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => _recognitionCancellation?.Cancel();

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        var completed = Records.Where(item => item.Status == InvoiceRecognitionStatus.Completed).ToList();
        if (completed.Count == 0)
        {
            MessageBox.Show("请先完成至少一个图片或 PDF 的识别。", "导出提示", MessageBoxButton.OK, MessageBoxImage.Information);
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

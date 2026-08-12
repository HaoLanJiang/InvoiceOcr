# 离线发票识别助手

基于 .NET 9 WPF 的本地桌面工具：选择文件夹后批量读取发票图片或 PDF，使用 Tesseract OCR 提取文字与常用发票字段，人工校对后导出 Excel。

## 功能

- 选择文件夹并可递归扫描子文件夹
- 支持 PDF、JPG、JPEG、PNG、BMP、TIF、TIFF
- 多页 PDF 会逐页离线预览与识别；优先读取 PDF 自带文本及坐标，扫描件自动回退到页面 OCR
- 图片预览、单张识别、批量识别与任务取消
- 使用 Windows 打印对话框批量打印当前列表中的图片和 PDF 页面
- 按电子发票版式及坐标区域提取票种、号码、日期、购销双方、项目明细、税率、金额、备注和开票人
- 图片发票会对小字号备注区域单独裁剪、放大并做第二次 OCR
- 识别结果与原始文字均可校对
- 导出带筛选、冻结表头和格式的 `.xlsx` 文件
- OCR 和 Excel 导出全程离线，不调用网络 API

## 开源组件

- [.NET / WPF](https://github.com/dotnet/wpf)（MIT）
- [Tesseract OCR](https://github.com/tesseract-ocr/tesseract)（Apache-2.0）
- [Docnet.Core / PDFium](https://github.com/GowenGit/docnet)（MIT / BSD-3-Clause）
- [PdfPig](https://github.com/UglyToad/PdfPig)（Apache-2.0）
- [tessdata_fast](https://github.com/tesseract-ocr/tessdata_fast)（Apache-2.0）
- [ClosedXML](https://github.com/ClosedXML/ClosedXML)（MIT）

语言模型位于 `src/InvoiceOcr.App/tessdata`，构建和发布时自动复制到输出目录，正式运行无需联网。

## 开发命令

```powershell
dotnet restore InvoiceOcr.slnx
dotnet build InvoiceOcr.slnx -c Release
dotnet test InvoiceOcr.slnx -c Release
dotnet run --project src/InvoiceOcr.App/InvoiceOcr.App.csproj
```

## 发布

```powershell
dotnet publish src/InvoiceOcr.App/InvoiceOcr.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o publish/win-x64
```

> OCR 准确率受图片分辨率、倾斜、压缩、印章遮挡和发票版式影响，导出数据请人工复核。

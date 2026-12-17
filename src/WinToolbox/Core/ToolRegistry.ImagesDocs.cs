using WinToolbox.Tools.Docs;
using WinToolbox.Tools.Images;

namespace WinToolbox.Core;

public static partial class ToolRegistry
{
    static partial void RegisterImageTools(List<ToolDefinition> list)
    {
        list.AddRange(new ToolDefinition[]
        {
            new("image-screenshot", "Screenshot", "Capture full screen, region, delayed, or scrolling screenshots.", ToolCategory.Images, "\uE722",
                new[] { "capture", "snip", "scrolling", "screen", "new" }, () => new ScreenshotTool(), IsNew: true),
            new("image-blur-faces", "Blur Faces", "Automatically detect and blur or pixelate faces offline.", ToolCategory.Images, "\uE77B",
                new[] { "privacy", "face", "blur", "censor" }, () => new BlurFacesTool()),
            new("image-beautify", "Beautify Screenshot", "Add gradients, rounded corners, shadows, and window frames.", ToolCategory.Images, "\uE790",
                new[] { "mockup", "gradient", "shadow", "frame", "pretty" }, () => new BeautifyScreenshotTool()),
            new("image-remove-bg", "Remove Background", "Create transparent PNGs with smart matting or color pick.", ToolCategory.Images, "\uE7A8",
                new[] { "transparent", "cutout", "bg", "png", "matting" }, () => new RemoveBackgroundTool()),
            new("image-convert", "Convert Images", "Batch convert PNG, JPG, WebP, HEIC, AVIF, RAW, BMP, ICO.", ToolCategory.Images, "\uE8AB",
                new[] { "heic", "webp", "jpg", "png", "ico", "convert" }, () => new ConvertImagesTool()),
            new("image-compress", "Compress Images", "Shrink JPG, PNG, and WebP file sizes with palette quantization.", ToolCategory.Images, "\uE73F",
                new[] { "optimize", "shrink", "compress", "size" }, () => new CompressImagesTool()),
            new("image-resize", "Resize Images", "Batch resize images by pixels, percentage, or presets.", ToolCategory.Images, "\uE740",
                new[] { "scale", "dimensions", "resize" }, () => new ResizeImagesTool()),
            new("image-rotate", "Rotate Images", "Batch rotate 90°/180° and flip horizontally or vertically.", ToolCategory.Images, "\uE7AD",
                new[] { "rotate", "flip", "orientation" }, () => new RotateImagesTool()),
            new("image-remove-metadata", "Remove Metadata", "Inspect and strip EXIF, GPS, and camera tags from photos.", ToolCategory.Images, "\uE74D",
                new[] { "exif", "gps", "privacy", "metadata" }, () => new RemoveMetadataTool()),
            new("image-color-picker", "Color Picker", "Pick colors from screen with zoom loupe and WCAG contrast.", ToolCategory.Images, "\uEF3C",
                new[] { "eyedropper", "hex", "rgb", "hsl", "contrast" }, () => new ColorPickerTool()),
            new("image-redact", "Redact Image", "Blur, pixelate, or black out sensitive areas in images.", ToolCategory.Images, "\uE8A7",
                new[] { "blur", "redact", "hide", "censor" }, () => new RedactImageTool()),
            new("image-annotate", "Annotate Screenshot", "Draw arrows, shapes, freehand, and numbered steps.", ToolCategory.Images, "\uE70F",
                new[] { "draw", "arrow", "markup", "annotate" }, () => new AnnotateScreenshotTool()),
            new("image-watermark", "Watermark", "Stamp custom text or logo watermarks onto photos.", ToolCategory.Images, "\uE8E5",
                new[] { "watermark", "copyright", "logo", "tile" }, () => new WatermarkTool())
        });
    }

    static partial void RegisterDocTools(List<ToolDefinition> list)
    {
        list.AddRange(new ToolDefinition[]
        {
            new("doc-scan", "Scan Document", "Scan from WIA scanner or enhance photos into crisp PDFs.", ToolCategory.Docs, "\uE8F3",
                new[] { "scan", "wia", "document", "pdf" }, () => new ScanDocumentTool()),
            new("doc-redact-pdf", "Redact PDF", "Permanently black out sensitive regions in PDF pages.", ToolCategory.Docs, "\uE8A7",
                new[] { "redact", "censor", "blackout", "pdf" }, () => new RedactPdfTool()),
            new("doc-fill-forms", "Fill & Flatten Forms", "Fill interactive PDF AcroForms and optionally flatten them.", ToolCategory.Docs, "\uE70F",
                new[] { "form", "acroform", "flatten", "fill" }, () => new FillFormsPdfTool()),
            new("doc-ocr-pdf", "Make PDF Searchable", "Add an offline Windows OCR text layer to scanned PDFs.", ToolCategory.Docs, "\uE8A5",
                new[] { "ocr", "searchable", "scan", "text" }, () => new MakePdfSearchableTool()),
            new("doc-pdf-to-word", "PDF to Word", "Extract PDF text and structure into editable .docx files.", ToolCategory.Docs, "\uE8A5",
                new[] { "docx", "word", "convert", "pdf" }, () => new PdfToWordTool()),
            new("doc-sign-pdf", "Sign PDF", "Draw or type your signature and place it on any PDF page.", ToolCategory.Docs, "\uE929",
                new[] { "signature", "sign", "pdf" }, () => new SignPdfTool()),
            new("doc-merge-pdf", "Merge PDFs", "Combine multiple PDF documents in custom order.", ToolCategory.Docs, "\uE898",
                new[] { "combine", "join", "merge", "pdf" }, () => new MergePdfsTool()),
            new("doc-split-pdf", "Split PDF", "Split a PDF by page count, custom ranges, or single pages.", ToolCategory.Docs, "\uE8C6",
                new[] { "split", "separate", "pages", "pdf" }, () => new SplitPdfTool()),
            new("doc-organize-pdf", "Organize PDF", "Visually reorder, rotate, or remove PDF pages.", ToolCategory.Docs, "\uE8B7",
                new[] { "reorder", "rotate", "thumbnails", "pdf" }, () => new OrganizePdfTool()),
            new("doc-delete-pages", "Delete Pages", "Remove specific page numbers or ranges from a PDF.", ToolCategory.Docs, "\uE74D",
                new[] { "delete", "remove", "pages", "pdf" }, () => new DeletePagesTool()),
            new("doc-extract-pages", "Extract Pages", "Save specific pages or ranges into a new PDF.", ToolCategory.Docs, "\uE8E5",
                new[] { "extract", "pages", "pdf" }, () => new ExtractPagesTool()),
            new("doc-images-to-pdf", "Images to PDF", "Combine JPG, PNG, WebP, or HEIC images into a PDF.", ToolCategory.Docs, "\uEB9F",
                new[] { "jpg to pdf", "images", "combine" }, () => new ImagesToPdfTool()),
            new("doc-crop-pdf", "Crop PDF", "Trim margins on PDF pages with custom point offsets.", ToolCategory.Docs, "\uE7A8",
                new[] { "crop", "margins", "trim", "pdf" }, () => new CropPdfTool()),
            new("doc-compress-pdf", "Compress PDF", "Reduce PDF file size with lossless or DPI optimization.", ToolCategory.Docs, "\uE73F",
                new[] { "shrink", "compress", "optimize", "pdf" }, () => new CompressPdfTool()),
            new("doc-add-password", "Add Password", "Encrypt a PDF with user/owner passwords and permissions.", ToolCategory.Docs, "\uE72E",
                new[] { "encrypt", "lock", "password", "pdf" }, () => new AddPdfPasswordTool()),
            new("doc-remove-password", "Remove Password", "Unlock a password-protected PDF into a decrypted copy.", ToolCategory.Docs, "\uE785",
                new[] { "decrypt", "unlock", "password", "pdf" }, () => new RemovePdfPasswordTool()),
            new("doc-pdf-to-images", "PDF to Images", "Render PDF pages as PNG, JPG, or WebP at custom DPI.", ToolCategory.Docs, "\uEB9F",
                new[] { "pdf to jpg", "png", "render", "export" }, () => new PdfToImagesTool()),
            new("doc-convert", "Convert Documents", "Convert between DOCX, PDF, HTML, Markdown, TXT, and RTF.", ToolCategory.Docs, "\uE8AB",
                new[] { "convert", "docx", "rtf", "html", "txt" }, () => new ConvertDocumentsTool()),
            new("doc-word-to-pdf", "Word to PDF", "Convert .docx documents to PDF preserving headings & tables.", ToolCategory.Docs, "\uE8A5",
                new[] { "docx", "word", "pdf" }, () => new WordToPdfTool()),
            new("doc-ppt-to-pdf", "PowerPoint to PDF", "Convert .pptx presentations into slide-paginated PDFs.", ToolCategory.Docs, "\uE8A5",
                new[] { "pptx", "slides", "powerpoint", "pdf" }, () => new PowerPointToPdfTool()),
            new("doc-excel-to-pdf", "Excel to PDF", "Convert .xlsx spreadsheets and CSVs to landscape PDF.", ToolCategory.Docs, "\uE8A5",
                new[] { "xlsx", "csv", "spreadsheet", "pdf" }, () => new ExcelToPdfTool()),
            new("doc-webpage-to-pdf", "Web Page to PDF", "Render any web URL or local HTML file to PDF via Edge.", ToolCategory.Docs, "\uE774",
                new[] { "url", "html", "webpage", "print", "pdf" }, () => new WebPageToPdfTool()),
            new("doc-markdown-to-pdf", "Markdown to PDF", "Write or load Markdown and export styled PDF or HTML.", ToolCategory.Docs, "\uE8A5",
                new[] { "markdown", "md", "html", "pdf" }, () => new MarkdownToPdfTool())
        });
    }
}

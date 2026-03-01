using DrawingStudio.Core.Models;
using DrawingStudio.Core.Services;

namespace DrawingStudio.Infrastructure.Services;

public class DocumentService : IDocumentService
{
    private DrawingDocument? _activeDocument;

    public DrawingDocument? ActiveDocument
    {
        get => _activeDocument;
        private set
        {
            if (_activeDocument == value) return;
            _activeDocument = value;
            ActiveDocumentChanged?.Invoke(this, value);
        }
    }

    public event EventHandler<DrawingDocument?>? ActiveDocumentChanged;

    public DrawingDocument NewDocument()
    {
        var doc = DrawingDocument.CreateNew();
        ActiveDocument = doc;
        return doc;
    }

    public async Task<DrawingDocument?> OpenDocumentAsync(string filePath)
    {
        // TODO: Step后期实现 DXF 解析
        await Task.Delay(1);
        throw new NotImplementedException("DXF 读取将在 IO 模块中实现");
    }

    public async Task<bool> SaveDocumentAsync(DrawingDocument document)
    {
        if (string.IsNullOrEmpty(document.FilePath))
            return false;
        return await SaveDocumentAsAsync(document, document.FilePath);
    }

    public async Task<bool> SaveDocumentAsAsync(DrawingDocument document, string filePath)
    {
        // TODO: 实现 DXF 写入
        await Task.Delay(1);
        document.FilePath = filePath;
        document.IsDirty  = false;
        return true;
    }

    public void CloseDocument(DrawingDocument document)
    {
        if (ActiveDocument == document)
            ActiveDocument = null;
    }
}

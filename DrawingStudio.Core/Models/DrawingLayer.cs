using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DrawingStudio.Core.Models;

/// <summary>图层模型</summary>
public class DrawingLayer : INotifyPropertyChanged
{
    private string _name = "Layer";
    private bool _isVisible = true;
    private bool _isLocked = false;
    private string _color = "#000000";
    private double _lineWidth = 1.0;

    public Guid Id { get; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    public bool IsVisible
    {
        get => _isVisible;
        set => SetField(ref _isVisible, value);
    }

    public bool IsLocked
    {
        get => _isLocked;
        set => SetField(ref _isLocked, value);
    }

    /// <summary>图层默认颜色（十六进制字符串，如 #FF0000）</summary>
    public string Color
    {
        get => _color;
        set => SetField(ref _color, value);
    }

    public double LineWidth
    {
        get => _lineWidth;
        set => SetField(ref _lineWidth, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

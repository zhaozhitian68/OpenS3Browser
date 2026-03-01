using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace S3Browser.Models;

/// <summary>
/// S3对象模型（文件或文件夹）
/// </summary>
public class S3Object : INotifyPropertyChanged
{
    private bool _isChecked;

    public string Key { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsFolder { get; set; }
    public long Size { get; set; }
    public DateTime? LastModified { get; set; }
    public List<S3Object> Children { get; set; } = new();

    /// <summary>
    /// 是否被勾选（用于下载多选）
    /// </summary>
    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            _isChecked = value;
            OnPropertyChanged();
        }
    }

    public string FormattedSize
    {
        get
        {
            if (IsFolder) return string.Empty;
            string[] sizes = { "B", "KB", "MB", "GB", "TB" };
            double len = Size;
            int order = 0;
            while (len >= 1024 && order < sizes.Length - 1)
            {
                order++;
                len = len / 1024;
            }
            return $"{len:0.##} {sizes[order]}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

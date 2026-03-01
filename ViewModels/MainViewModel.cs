using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using S3Browser.Models;
using S3Browser.Services;
using S3Browser.Utils;
using S3Browser.Views;

namespace S3Browser.ViewModels;

/// <summary>
/// 主窗口ViewModel
/// </summary>
public class MainViewModel : INotifyPropertyChanged
{
    private readonly ConfigService _configService;
    private readonly S3Service _s3Service;
    private S3Connection? _selectedConnection;
    private S3Connection? _activeConnection;
    private string _statusMessage = "就绪";
    private int _downloadProgress = -1;
    private string _filterText = string.Empty;

    public string FilterText
    {
        get => _filterText;
        set { _filterText = value; OnPropertyChanged(); }
    }

    public int DownloadProgress
    {
        get => _downloadProgress;
        set
        {
            _downloadProgress = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsDownloading));
        }
    }

    public bool IsDownloading => _downloadProgress >= 0;

    public string ActiveBucketName => _activeConnection?.BucketName ?? "";

    public MainViewModel()
    {
        _configService = new ConfigService();
        _s3Service = new S3Service();

        Connections = new ObservableCollection<S3Connection>(_configService.LoadConnections());
        Objects = new ObservableCollection<S3Object>();

        AddConnectionCommand = new RelayCommand(_ => AddConnection());
        EditConnectionCommand = new RelayCommand(_ => EditConnection(), _ => SelectedConnection != null);
        DeleteConnectionCommand = new RelayCommand(_ => DeleteConnection(), _ => SelectedConnection != null);
        OpenConnectionCommand = new AsyncRelayCommand(async _ => await OpenConnectionAsync(), _ => SelectedConnection != null);
        RefreshCommand = new AsyncRelayCommand(async _ => await RefreshAsync(), _ => _activeConnection != null);
        FilterCommand = new AsyncRelayCommand(async _ => await RefreshAsync(), _ => _activeConnection != null);
        DownloadCommand = new AsyncRelayCommand(async _ => await DownloadAsync(), _ => GetCheckedFiles().Any());
        DeleteCommand = new AsyncRelayCommand(async _ => await DeleteAsync(), _ => GetCheckedFiles().Any());
    }

    public ObservableCollection<S3Connection> Connections { get; }
    public ObservableCollection<S3Object> Objects { get; }

    public S3Connection? SelectedConnection
    {
        get => _selectedConnection;
        set { _selectedConnection = value; OnPropertyChanged(); }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set { _statusMessage = value; OnPropertyChanged(); }
    }

    public RelayCommand AddConnectionCommand { get; }
    public RelayCommand EditConnectionCommand { get; }
    public RelayCommand DeleteConnectionCommand { get; }
    public AsyncRelayCommand OpenConnectionCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand FilterCommand { get; }
    public AsyncRelayCommand DownloadCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }

    public async Task UploadFilesAsync(string targetPrefix)
    {
        if (_activeConnection == null) return;

        var openDialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择要上传的文件",
            Multiselect = true
        };

        if (openDialog.ShowDialog() != true) return;

        var files = openDialog.FileNames;
        var successCount = 0;

        for (int i = 0; i < files.Length; i++)
        {
            var localPath = files[i];
            var fileName = Path.GetFileName(localPath);
            var key = string.IsNullOrEmpty(targetPrefix)
                ? fileName
                : $"{targetPrefix.TrimEnd('/')}/{fileName}";

            try
            {
                DownloadProgress = 0;
                StatusMessage = $"[{i + 1}/{files.Length}] 正在上传: {fileName} (0%)";

                var progress = new Progress<int>(p =>
                {
                    DownloadProgress = p;
                    StatusMessage = $"[{i + 1}/{files.Length}] 正在上传: {fileName} ({p}%)";
                });

                await _s3Service.UploadFileAsync(_activeConnection.BucketName, localPath, key, progress);
                successCount++;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"上传失败 {fileName}: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        DownloadProgress = -1;
        StatusMessage = $"已上传 {successCount}/{files.Length} 个文件";
        await RefreshAsync();
    }

    private List<S3Object> GetCheckedFiles()
    {
        var result = new List<S3Object>();
        CollectChecked(Objects, result);
        return result;
    }

    private void CollectChecked(IEnumerable<S3Object> nodes, List<S3Object> result)
    {
        foreach (var node in nodes)
        {
            if (!node.IsFolder && node.IsChecked)
                result.Add(node);
            if (node.Children.Count > 0)
                CollectChecked(node.Children, result);
        }
    }

    private void AddConnection()
    {
        var dialog = new ConnectionDialog();
        if (dialog.ShowDialog() == true && dialog.Connection != null)
        {
            _configService.AddConnection(dialog.Connection);
            Connections.Add(dialog.Connection);
            StatusMessage = $"已添加: {dialog.Connection.BucketName}";
        }
    }

    private void EditConnection()
    {
        if (SelectedConnection == null) return;

        var dialog = new ConnectionDialog(SelectedConnection);
        if (dialog.ShowDialog() == true && dialog.Connection != null)
        {
            _configService.UpdateConnection(dialog.Connection);
            var index = Connections.IndexOf(SelectedConnection);
            Connections[index] = dialog.Connection;
            SelectedConnection = dialog.Connection;
            StatusMessage = $"已更新: {dialog.Connection.BucketName}";
        }
    }

    private void DeleteConnection()
    {
        if (SelectedConnection == null) return;

        var result = MessageBox.Show(
            $"确定要删除连接 '{SelectedConnection.BucketName}' 吗？",
            "确认删除",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question
        );

        if (result == MessageBoxResult.Yes)
        {
            // 如果删除的是当前激活的连接，清空对象列表
            if (_activeConnection?.Id == SelectedConnection.Id)
            {
                _activeConnection = null;
                _s3Service.Disconnect();
                Objects.Clear();
                OnPropertyChanged(nameof(ActiveBucketName));
            }
            _configService.DeleteConnection(SelectedConnection.Id);
            Connections.Remove(SelectedConnection);
            StatusMessage = "连接已删除";
        }
    }

    public async Task OpenConnectionAsync()
    {
        if (SelectedConnection == null) return;

        try
        {
            StatusMessage = $"正在连接 {SelectedConnection.BucketName}...";
            _s3Service.Connect(SelectedConnection);
            _activeConnection = SelectedConnection;
            OnPropertyChanged(nameof(ActiveBucketName));
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            _activeConnection = null;
            OnPropertyChanged(nameof(ActiveBucketName));
            var detail = ex.InnerException != null ? $"\n\n详细信息:\n{ex.InnerException.Message}" : string.Empty;
            MessageBox.Show($"{ex.Message}{detail}", "连接失败", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusMessage = "连接失败";
        }
    }

    public async Task RefreshAsync()
    {
        if (_activeConnection == null) return;

        try
        {
            var filterDesc = string.IsNullOrWhiteSpace(FilterText) ? "" : $" (过滤: {FilterText})";
            StatusMessage = $"正在加载 {_activeConnection.BucketName}{filterDesc}...";
            var objects = await _s3Service.ListObjectsAsync(_activeConnection.BucketName, FilterText);
            Objects.Clear();
            foreach (var obj in objects)
                Objects.Add(obj);
            StatusMessage = $"已加载 {objects.Count} 个对象{filterDesc}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"加载失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusMessage = "加载失败";
        }
    }

    private async Task DownloadAsync()
    {
        if (_activeConnection == null) return;

        var files = GetCheckedFiles();
        if (!files.Any())
        {
            MessageBox.Show("请勾选要下载的文件", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var folderDialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "选择下载目录"
        };

        if (folderDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var downloadPath = folderDialog.SelectedPath;
            var successCount = 0;

            foreach (var file in files)
            {
                try
                {
                    DownloadProgress = 0;
                    StatusMessage = $"[{successCount + 1}/{files.Count}] 正在下载: {file.DisplayName} (0%)";

                    var progress = new Progress<int>(p =>
                    {
                        DownloadProgress = p;
                        StatusMessage = $"[{successCount + 1}/{files.Count}] 正在下载: {file.DisplayName} ({p}%)";
                    });

                    var localPath = Path.Combine(downloadPath, file.DisplayName);
                    await _s3Service.DownloadFileAsync(_activeConnection.BucketName, file.Key, localPath, progress);
                    successCount++;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"下载失败 {file.DisplayName}: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }

            DownloadProgress = -1;
            StatusMessage = $"已下载 {successCount}/{files.Count} 个文件到: {downloadPath}";
        }
    }

    private async Task DeleteAsync()
    {
        if (_activeConnection == null) return;

        var files = GetCheckedFiles();
        if (!files.Any()) return;

        var result = MessageBox.Show(
            $"确定要删除选中的 {files.Count} 个文件吗？此操作不可撤销。",
            "确认删除",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning
        );

        if (result != MessageBoxResult.Yes) return;

        try
        {
            StatusMessage = $"正在删除 {files.Count} 个文件...";
            var keys = files.Select(f => f.Key).ToList();
            await _s3Service.DeleteFilesAsync(_activeConnection.BucketName, keys);
            StatusMessage = $"已删除 {files.Count} 个文件";
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"删除失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            StatusMessage = "删除失败";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

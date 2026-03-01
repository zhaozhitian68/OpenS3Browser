using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using S3Browser.Models;
using S3Browser.ViewModels;

namespace S3Browser;

public partial class MainWindow : Window
{
    private MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;
    }

    private async void ConnectionListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement fe && fe.DataContext is S3Connection)
        {
            await _viewModel.OpenConnectionAsync();
        }
    }

    private async void ClearFilter_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.FilterText = string.Empty;
        await _viewModel.RefreshAsync();
    }

    private void ObjectsTreeView_PreviewMouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var element = e.OriginalSource as DependencyObject;
        TreeViewItem? treeViewItem = null;

        while (element != null)
        {
            if (element is TreeViewItem tvi)
            {
                treeViewItem = tvi;
                break;
            }
            element = VisualTreeHelper.GetParent(element);
        }

        if (treeViewItem != null && treeViewItem.DataContext is S3Object obj && obj.IsFolder)
        {
            treeViewItem.IsExpanded = !treeViewItem.IsExpanded;
            e.Handled = true;
        }
    }

    /// <summary>
    /// TreeView 右键事件，动态创建并显示上下文菜单
    /// </summary>
    private void ObjectsTreeView_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // 从点击位置向上查找 TreeViewItem
        var element = e.OriginalSource as DependencyObject;
        TreeViewItem? treeViewItem = null;

        while (element != null)
        {
            if (element is TreeViewItem tvi)
            {
                treeViewItem = tvi;
                break;
            }
            element = VisualTreeHelper.GetParent(element);
        }

        // 创建上下文菜单
        var contextMenu = new ContextMenu();

        if (treeViewItem != null && treeViewItem.DataContext is S3Object obj)
        {
            // 点击在 TreeViewItem 上
            treeViewItem.IsSelected = true;

            if (obj.IsFolder)
            {
                // 文件夹：显示"上传到此文件夹"
                var menuItem = new MenuItem { Header = "上传文件到此文件夹" };
                menuItem.Click += async (s, args) => await _viewModel.UploadFilesAsync(obj.Key);
                contextMenu.Items.Add(menuItem);
            }
            else
            {
                // 文件：暂时不显示菜单（或者可以加"下载"等选项）
                return;
            }
        }
        else
        {
            // 点击在空白处：显示"上传到根目录"
            var menuItem = new MenuItem { Header = "上传文件到根目录" };
            menuItem.Click += async (s, args) => await _viewModel.UploadFilesAsync("");
            contextMenu.Items.Add(menuItem);
        }

        // 显示菜单
        contextMenu.PlacementTarget = ObjectsTreeView;
        contextMenu.IsOpen = true;
        e.Handled = true;
    }
}

using System;
using System.Windows;
using S3Browser.Models;
using S3Browser.Services;

namespace S3Browser.Views;

/// <summary>
/// 连接配置对话框
/// </summary>
public partial class ConnectionDialog : Window
{
    private readonly S3Connection? _originalConnection;
    private readonly S3Service _s3Service;

    public S3Connection? Connection { get; private set; }

    public ConnectionDialog(S3Connection? connection = null)
    {
        InitializeComponent();
        _originalConnection = connection;
        _s3Service = new S3Service();

        if (connection != null)
        {
            BucketNameTextBox.Text = connection.BucketName;
            EndpointTextBox.Text = connection.EndpointUrl;
            AccessKeyTextBox.Text = connection.AccessKey;
            SecretKeyPasswordBox.Password = connection.SecretKey;
        }
    }

    private async void TestButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateInput())
            return;

        var testConnection = new S3Connection
        {
            BucketName = BucketNameTextBox.Text,
            EndpointUrl = EndpointTextBox.Text,
            AccessKey = AccessKeyTextBox.Text,
            SecretKey = SecretKeyPasswordBox.Password
        };

        try
        {
            await _s3Service.TestConnectionAsync(testConnection);
            MessageBox.Show("连接测试成功！", "成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            var detail = ex.InnerException != null ? $"\n\n详细信息:\n{ex.InnerException.Message}" : string.Empty;
            MessageBox.Show($"{ex.Message}{detail}", "连接测试失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateInput())
            return;

        Connection = new S3Connection
        {
            Id = _originalConnection?.Id ?? Guid.NewGuid().ToString(),
            BucketName = BucketNameTextBox.Text,
            EndpointUrl = EndpointTextBox.Text,
            AccessKey = AccessKeyTextBox.Text,
            SecretKey = SecretKeyPasswordBox.Password
        };

        DialogResult = true;
        Close();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private bool ValidateInput()
    {
        if (string.IsNullOrWhiteSpace(BucketNameTextBox.Text))
        {
            MessageBox.Show("请输入Bucket名称", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            BucketNameTextBox.Focus();
            return false;
        }

        if (string.IsNullOrWhiteSpace(EndpointTextBox.Text))
        {
            MessageBox.Show("请输入Endpoint URL", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            EndpointTextBox.Focus();
            return false;
        }

        if (string.IsNullOrWhiteSpace(AccessKeyTextBox.Text))
        {
            MessageBox.Show("请输入Access Key", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            AccessKeyTextBox.Focus();
            return false;
        }

        if (string.IsNullOrWhiteSpace(SecretKeyPasswordBox.Password))
        {
            MessageBox.Show("请输入Secret Key", "验证失败", MessageBoxButton.OK, MessageBoxImage.Warning);
            SecretKeyPasswordBox.Focus();
            return false;
        }

        return true;
    }
}

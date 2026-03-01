using System;

namespace S3Browser.Models;

/// <summary>
/// S3连接配置模型
/// </summary>
public class S3Connection
{
    /// <summary>
    /// Bucket名称
    /// </summary>
    public string BucketName { get; set; } = string.Empty;

    /// <summary>
    /// 服务端点URL
    /// </summary>
    public string EndpointUrl { get; set; } = string.Empty;

    /// <summary>
    /// 访问密钥ID
    /// </summary>
    public string AccessKey { get; set; } = string.Empty;

    /// <summary>
    /// 访问密钥Secret
    /// </summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>
    /// 连接ID（用于唯一标识）
    /// </summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();
}

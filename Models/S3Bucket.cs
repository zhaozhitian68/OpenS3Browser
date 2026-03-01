using System;

namespace S3Browser.Models;

/// <summary>
/// S3 Bucket模型
/// </summary>
public class S3Bucket
{
    /// <summary>
    /// Bucket名称
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// 创建时间
    /// </summary>
    public DateTime? CreationDate { get; set; }
}

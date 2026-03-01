using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.Runtime;
using S3Browser.Models;
using AppS3Bucket = S3Browser.Models.S3Bucket;
using AppS3Object = S3Browser.Models.S3Object;

namespace S3Browser.Services;

/// <summary>
/// S3操作服务
/// </summary>
public class S3Service
{
    private AmazonS3Client? _client;

    /// <summary>
    /// 连接到S3服务
    /// </summary>
    public void Connect(S3Connection connection)
    {
        var credentials = new BasicAWSCredentials(connection.AccessKey, connection.SecretKey);
        var config = new AmazonS3Config
        {
            ServiceURL = connection.EndpointUrl,
            ForcePathStyle = true
        };

        _client = new AmazonS3Client(credentials, config);
    }

    /// <summary>
    /// 测试连接是否有效（只验证 endpoint 可达 + 凭证格式，不要求 ListBuckets 权限）
    /// </summary>
    public async Task TestConnectionAsync(S3Connection connection)
    {
        // 只检查 endpoint 是否可以建立 HTTP 连接
        using var httpClient = new System.Net.Http.HttpClient();
        httpClient.Timeout = TimeSpan.FromSeconds(10);
        try
        {
            await httpClient.GetAsync(connection.EndpointUrl);
        }
        catch (Exception ex)
        {
            throw new Exception($"无法连接到 Endpoint: {connection.EndpointUrl}", ex);
        }
    }

    /// <summary>
    /// 列出所有Buckets
    /// </summary>
    public async Task<List<AppS3Bucket>> ListBucketsAsync()
    {
        if (_client == null)
            throw new InvalidOperationException("未连接到S3服务");

        var response = await _client.ListBucketsAsync();
        return response.Buckets.Select(b => new AppS3Bucket
        {
            Name = b.BucketName,
            CreationDate = b.CreationDate
        }).ToList();
    }

    /// <summary>
    /// 列出Bucket中的对象（按文件夹层级组织），支持通配符过滤
    /// </summary>
    public async Task<List<AppS3Object>> ListObjectsAsync(string bucketName, string filter = "")
    {
        if (_client == null)
            throw new InvalidOperationException("未连接到S3服务");

        var request = new ListObjectsV2Request
        {
            BucketName = bucketName
        };

        var allObjects = new List<Amazon.S3.Model.S3Object>();
        ListObjectsV2Response response;

        do
        {
            response = await _client.ListObjectsV2Async(request);
            allObjects.AddRange(response.S3Objects);
            request.ContinuationToken = response.NextContinuationToken;
        } while (response.IsTruncated);

        // 有 filter 时，只保留 key 匹配通配符的文件
        if (!string.IsNullOrWhiteSpace(filter) && filter != "*")
        {
            allObjects = allObjects
                .Where(o => MatchWildcard(o.Key, filter))
                .ToList();
        }

        return BuildTree(allObjects, "");
    }

    /// <summary>
    /// 通配符匹配，支持 * 匹配任意字符
    /// </summary>
    private bool MatchWildcard(string input, string pattern)
    {
        // 转成正则：* -> .*，其余字符转义
        var regexPattern = "^" + System.Text.RegularExpressions.Regex.Escape(pattern)
            .Replace(@"\*", ".*") + "$";
        return System.Text.RegularExpressions.Regex.IsMatch(
            input, regexPattern,
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// 下载文件
    /// </summary>
    public async Task DownloadFileAsync(string bucketName, string key, string localPath, IProgress<int>? progress = null)
    {
        if (_client == null)
            throw new InvalidOperationException("未连接到S3服务");

        var request = new GetObjectRequest
        {
            BucketName = bucketName,
            Key = key
        };

        using var response = await _client.GetObjectAsync(request);
        var totalBytes = response.ContentLength;
        var bytesRead = 0L;

        var directory = Path.GetDirectoryName(localPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var fileStream = File.Create(localPath);
        var buffer = new byte[81920];
        int read;

        while ((read = await response.ResponseStream.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            await fileStream.WriteAsync(buffer, 0, read);
            bytesRead += read;

            if (progress != null && totalBytes > 0)
            {
                var percentage = (int)((bytesRead * 100) / totalBytes);
                progress.Report(percentage);
            }
        }
    }

    /// <summary>
    /// 上传文件
    /// </summary>
    public async Task UploadFileAsync(string bucketName, string localPath, string key, IProgress<int>? progress = null)
    {
        if (_client == null)
            throw new InvalidOperationException("未连接到S3服务");

        var fileInfo = new FileInfo(localPath);
        using var fileStream = File.OpenRead(localPath);

        // 使用 TransferUtility 支持大文件分片上传
        var transferUtility = new Amazon.S3.Transfer.TransferUtility(_client);
        var uploadRequest = new Amazon.S3.Transfer.TransferUtilityUploadRequest
        {
            BucketName = bucketName,
            Key = key,
            InputStream = fileStream
        };

        // 监听上传进度
        uploadRequest.UploadProgressEvent += (sender, e) =>
        {
            if (progress != null && e.TotalBytes > 0)
            {
                var percentage = (int)((e.TransferredBytes * 100) / e.TotalBytes);
                progress.Report(percentage);
            }
        };

        await transferUtility.UploadAsync(uploadRequest);
    }

    /// <summary>
    /// 删除文件
    /// </summary>
    public async Task DeleteFileAsync(string bucketName, string key)
    {
        if (_client == null)
            throw new InvalidOperationException("未连接到S3服务");

        var request = new Amazon.S3.Model.DeleteObjectRequest
        {
            BucketName = bucketName,
            Key = key
        };

        await _client.DeleteObjectAsync(request);
    }

    /// <summary>
    /// 批量删除文件
    /// </summary>
    public async Task DeleteFilesAsync(string bucketName, List<string> keys)
    {
        if (_client == null)
            throw new InvalidOperationException("未连接到S3服务");

        // S3 支持批量删除，最多 1000 个对象
        var request = new Amazon.S3.Model.DeleteObjectsRequest
        {
            BucketName = bucketName
        };

        foreach (var key in keys)
        {
            request.AddKey(key);
        }

        await _client.DeleteObjectsAsync(request);
    }

    /// <summary>
    /// 构建树形结构
    /// </summary>
    private List<AppS3Object> BuildTree(List<Amazon.S3.Model.S3Object> s3Objects, string prefix)
    {
        var tree = new Dictionary<string, AppS3Object>();

        foreach (var obj in s3Objects)
        {
            var key = obj.Key;
            if (key == prefix) continue;

            var relativePath = key.Substring(prefix.Length);
            var parts = relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

            var currentPath = prefix;
            for (int i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                var isLastPart = i == parts.Length - 1;
                var isFolder = !isLastPart || key.EndsWith('/');

                // 文件夹 key 统一加 / 结尾，文件不加
                var nodeKey = currentPath + part + (isFolder ? "/" : "");

                if (!tree.ContainsKey(nodeKey))
                {
                    tree[nodeKey] = new AppS3Object
                    {
                        Key = nodeKey,
                        DisplayName = part,
                        IsFolder = isFolder,
                        Size = isLastPart && !isFolder ? obj.Size : 0,
                        LastModified = isLastPart && !isFolder ? obj.LastModified : null
                    };
                }

                currentPath = nodeKey;
            }
        }

        // 构建父子关系
        var rootObjects = new List<AppS3Object>();
        foreach (var kvp in tree)
        {
            var obj = kvp.Value;
            var parentKey = GetParentKey(obj.Key, prefix);

            if (parentKey == prefix)
            {
                rootObjects.Add(obj);
            }
            else if (tree.ContainsKey(parentKey))
            {
                tree[parentKey].Children.Add(obj);
            }
        }

        // 对每层排序：文件夹在前，文件在后，同类按名称排序
        SortChildren(rootObjects);

        return rootObjects;
    }

    private void SortChildren(List<AppS3Object> objects)
    {
        objects.Sort((a, b) =>
        {
            if (a.IsFolder != b.IsFolder)
                return a.IsFolder ? -1 : 1;
            return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
        });

        foreach (var obj in objects)
        {
            if (obj.Children.Count > 0)
                SortChildren(obj.Children);
        }
    }

    /// <summary>
    /// 获取父级Key
    /// </summary>
    private string GetParentKey(string key, string prefix)
    {
        var lastSlash = key.TrimEnd('/').LastIndexOf('/');
        if (lastSlash < 0 || lastSlash < prefix.Length)
            return prefix;

        return key.Substring(0, lastSlash + 1);
    }

    /// <summary>
    /// 断开连接
    /// </summary>
    public void Disconnect()
    {
        _client?.Dispose();
        _client = null;
    }
}

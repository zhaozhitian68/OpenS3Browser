using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using S3Browser.Models;

namespace S3Browser.Services;

/// <summary>
/// 配置管理服务
/// </summary>
public class ConfigService
{
    private readonly string _configFilePath;

    public ConfigService()
    {
        var appDir = AppDomain.CurrentDomain.BaseDirectory;
        _configFilePath = Path.Combine(appDir, "connections.json");
    }

    /// <summary>
    /// 加载所有连接配置
    /// </summary>
    public List<S3Connection> LoadConnections()
    {
        if (!File.Exists(_configFilePath))
        {
            return new List<S3Connection>();
        }

        try
        {
            var json = File.ReadAllText(_configFilePath);
            return JsonConvert.DeserializeObject<List<S3Connection>>(json) ?? new List<S3Connection>();
        }
        catch
        {
            return new List<S3Connection>();
        }
    }

    /// <summary>
    /// 保存所有连接配置
    /// </summary>
    public void SaveConnections(List<S3Connection> connections)
    {
        var json = JsonConvert.SerializeObject(connections, Formatting.Indented);
        File.WriteAllText(_configFilePath, json);
    }

    /// <summary>
    /// 添加连接
    /// </summary>
    public void AddConnection(S3Connection connection)
    {
        var connections = LoadConnections();
        connections.Add(connection);
        SaveConnections(connections);
    }

    /// <summary>
    /// 更新连接
    /// </summary>
    public void UpdateConnection(S3Connection connection)
    {
        var connections = LoadConnections();
        var index = connections.FindIndex(c => c.Id == connection.Id);
        if (index >= 0)
        {
            connections[index] = connection;
            SaveConnections(connections);
        }
    }

    /// <summary>
    /// 删除连接
    /// </summary>
    public void DeleteConnection(string connectionId)
    {
        var connections = LoadConnections();
        connections.RemoveAll(c => c.Id == connectionId);
        SaveConnections(connections);
    }
}

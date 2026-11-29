using System.Text.Encodings.Web;
using System.Text.Json;
using DeskFolders.Core.Models;

namespace DeskFolders.Core.Services;

/// <summary>
/// 读写 config.json。写入先写临时文件再替换，避免断电/崩溃导致配置损坏；
/// <see cref="ScheduleSave"/> 会在 UI 线程立即序列化，再在后台防抖写盘。
/// </summary>
public sealed class ConfigStore : IDisposable
{
    public const string FileName = "config.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        // 中文名称直接以可读形式保存
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly object _lock = new();
    private readonly Timer _timer;
    private readonly TimeSpan _debounce;
    private string? _pendingJson;

    public ConfigStore(string directory, TimeSpan? debounce = null)
    {
        Directory = directory;
        _debounce = debounce ?? TimeSpan.FromMilliseconds(500);
        _timer = new Timer(_ => Flush(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public string Directory { get; }
    public string FilePath => System.IO.Path.Combine(Directory, FileName);

    /// <summary>配置文件是否已存在（用于判断首次运行）。</summary>
    public bool Exists => File.Exists(FilePath);

    /// <summary>
    /// 读取配置。文件不存在时返回默认配置；文件损坏时把它改名备份为 config.corrupt-*.json 并返回默认配置。
    /// </summary>
    public AppConfig Load()
    {
        if (!File.Exists(FilePath))
            return AppConfig.CreateDefault();

        try
        {
            var json = File.ReadAllText(FilePath);
            var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions)
                         ?? throw new JsonException("配置为空");
            Normalize(config);
            return config;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            BackupCorruptFile();
            return AppConfig.CreateDefault();
        }
    }

    /// <summary>立即序列化当前状态，并在防抖时间后写盘。线程安全。</summary>
    public void ScheduleSave(AppConfig config)
    {
        var json = Serialize(config);
        lock (_lock)
        {
            _pendingJson = json;
            _timer.Change(_debounce, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>立即同步写盘。</summary>
    public void Save(AppConfig config)
    {
        lock (_lock)
        {
            _pendingJson = Serialize(config);
        }
        Flush();
    }

    /// <summary>把挂起的保存立即写到磁盘。</summary>
    public void Flush()
    {
        string? json;
        lock (_lock)
        {
            json = _pendingJson;
            _pendingJson = null;
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
            if (json is null) return;
            WriteAtomic(json);
        }
    }

    public static string Serialize(AppConfig config) => JsonSerializer.Serialize(config, JsonOptions);

    private void WriteAtomic(string json)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, FilePath, overwrite: true);
    }

    private void BackupCorruptFile()
    {
        try
        {
            var backup = System.IO.Path.Combine(Directory, $"config.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Move(FilePath, backup, overwrite: true);
        }
        catch (IOException)
        {
            // 备份失败不影响启动
        }
    }

    /// <summary>修正缺失或越界的字段，保证后续代码不用到处判空。</summary>
    private static void Normalize(AppConfig config)
    {
        config.Groups ??= new List<FolderGroup>();
        config.Groups.RemoveAll(g => g is null);
        foreach (var g in config.Groups)
        {
            if (string.IsNullOrWhiteSpace(g.Id)) g.Id = Guid.NewGuid().ToString("N");
            g.Name ??= "";
            g.Items ??= new List<AppEntry>();
            g.Items.RemoveAll(i => i is null || string.IsNullOrWhiteSpace(i.Path));
            g.Columns = Math.Clamp(g.Columns, FolderGroup.MinColumns, FolderGroup.MaxColumns);
            if (double.IsNaN(g.X) || double.IsInfinity(g.X)) g.X = 0;
            if (double.IsNaN(g.Y) || double.IsInfinity(g.Y)) g.Y = 0;
            foreach (var i in g.Items)
            {
                if (string.IsNullOrWhiteSpace(i.Id)) i.Id = Guid.NewGuid().ToString("N");
                i.DisplayName ??= "";
            }
        }
    }

    public void Dispose()
    {
        Flush();
        _timer.Dispose();
    }
}

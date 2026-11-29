using DeskFolders.Core.Models;
using DeskFolders.Core.Services;

namespace DeskFolders.Core.Tests;

public sealed class ConfigStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "deskfolders-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Load_WhenMissing_ReturnsDefaultWithOneGroup()
    {
        using var store = new ConfigStore(_dir);
        Assert.False(store.Exists);
        var config = store.Load();
        Assert.Single(config.Groups);
        Assert.Equal("我的应用", config.Groups[0].Name);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsAllFields()
    {
        var config = new AppConfig
        {
            LockLayout = true,
            HideAll = true,
            Groups =
            {
                new FolderGroup
                {
                    Name = "办公", X = 120.5, Y = 300, Columns = 5,
                    Items =
                    {
                        new AppEntry { DisplayName = "记事本", Path = @"C:\Windows\notepad.exe" },
                        new AppEntry { DisplayName = "Chrome", Path = @"C:\Users\a\Desktop\Chrome.lnk",
                                       TargetPath = @"C:\Program Files\Google\Chrome\Application\chrome.exe", Arguments = "--x" },
                    },
                },
                new FolderGroup { Name = "游戏" },
            },
        };

        using (var store = new ConfigStore(_dir)) store.Save(config);

        using var store2 = new ConfigStore(_dir);
        Assert.True(store2.Exists);
        var loaded = store2.Load();
        Assert.Equal(ConfigStore.Serialize(config), ConfigStore.Serialize(loaded));
        // 中文应以原文保存，便于手动编辑
        Assert.Contains("记事本", File.ReadAllText(store2.FilePath));
        Assert.False(File.Exists(store2.FilePath + ".tmp"));
    }

    [Fact]
    public void Load_WhenCorrupt_BacksUpAndReturnsDefault()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, ConfigStore.FileName), "{ not json");

        using var store = new ConfigStore(_dir);
        var config = store.Load();

        Assert.Single(config.Groups);
        Assert.False(File.Exists(store.FilePath));
        var backup = Assert.Single(Directory.GetFiles(_dir, "config.corrupt-*.json"));
        Assert.Equal("{ not json", File.ReadAllText(backup));
    }

    [Fact]
    public void Load_NormalizesBadValues()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, ConfigStore.FileName), """
            { "Groups": [ { "Id": "", "Name": null, "Columns": 99, "Items": [ { "Path": "" }, { "Path": "a.exe", "DisplayName": null } ] }, null ] }
            """);

        using var store = new ConfigStore(_dir);
        var g = Assert.Single(store.Load().Groups);
        Assert.False(string.IsNullOrEmpty(g.Id));
        Assert.Equal("", g.Name);
        Assert.Equal(FolderGroup.MaxColumns, g.Columns);
        var item = Assert.Single(g.Items);
        Assert.Equal("a.exe", item.Path);
        Assert.Equal("", item.DisplayName);
    }

    [Fact]
    public void ScheduleSave_IsDebouncedAndKeepsLatest()
    {
        using var store = new ConfigStore(_dir, TimeSpan.FromMilliseconds(200));
        var config = AppConfig.CreateDefault();

        config.Groups[0].Name = "first";
        store.ScheduleSave(config);
        config.Groups[0].Name = "second";
        store.ScheduleSave(config);

        Assert.False(store.Exists); // 防抖期间尚未写盘

        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!store.Exists && DateTime.UtcNow < deadline) Thread.Sleep(20);

        Assert.True(store.Exists);
        Assert.Equal("second", store.Load().Groups[0].Name);
    }

    [Fact]
    public void Dispose_FlushesPendingSave()
    {
        var store = new ConfigStore(_dir, TimeSpan.FromMinutes(10));
        store.ScheduleSave(AppConfig.CreateDefault());
        store.Dispose();
        Assert.True(File.Exists(Path.Combine(_dir, ConfigStore.FileName)));
    }
}

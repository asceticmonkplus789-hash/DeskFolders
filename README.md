# DeskFolders 桌面文件夹

在 Windows 桌面上放置像手机一样的"应用文件夹"：平时显示为九宫格缩略图，单击展开显示全部图标，单击图标即可启动应用。

- **嵌在桌面层**：始终在其他窗口下方，按 Win+D 显示桌面时仍然可见，不出现在任务栏和 Alt+Tab 中
- **拖入即添加**：`.exe`、快捷方式（`.lnk`）、网址快捷方式（`.url`）、文件夹或任意文件
- **多个文件夹**：分别命名，拖到桌面任意位置；图标可以拖动排序、在文件夹之间移动
- **系统托盘**：新建文件夹、隐藏/显示、锁定布局、开机自启

> 状态：1.0.0 首个版本，代码已编译并通过单元测试，界面部分还在 Windows 上测试中。

## 快速开始

1. 在 **Releases** 页面下载 `DeskFolders-win-x64.zip`（自带 .NET，无需另外安装）。
2. 解压，把 `DeskFolders.exe` 放到固定位置（例如 `D:\Tools\DeskFolders\`），双击运行。
   SmartScreen 提示时点击 **更多信息 → 仍要运行**。
3. 桌面左上角会出现 **"我的应用"**。把桌面上的快捷方式拖到它上面。
4. 单击它展开，再单击图标启动应用。
5. 右键任务栏右下角的托盘图标 → 勾选 **开机自动启动**。

系统要求：Windows 10 / 11（x64），不需要管理员权限。

## 文档

| 文档 | 内容 |
| --- | --- |
| [安装、升级与卸载](docs/INSTALL.md) | 下载哪个版本、开机自启、升级、备份迁移、完整卸载 |
| [使用说明](docs/USAGE.md) | 添加应用、整理图标、管理文件夹、托盘菜单、常见问题 |
| [AGENTS.md](AGENTS.md) | 给开发者和构建 Agent：构建命令、项目结构、实现说明、验证清单 |

## 常用操作

| 操作 | 方式 |
| --- | --- |
| 添加应用 | 把文件拖到桌面上的磁贴上 |
| 展开 / 折叠 | 单击磁贴；点击外部、按 Esc 或再次单击磁贴折叠 |
| 启动应用 | 在展开面板中单击图标 |
| 排序 / 换文件夹 | 在展开面板中按住图标拖动 / 拖到另一个磁贴上 |
| 移动磁贴 | 按住磁贴拖动 |
| 更多 | 右键图标、右键磁贴、右键托盘图标 |

## 从源码构建

需要 [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)：

```bash
dotnet test tests/DeskFolders.Core.Tests -c Release
```

```bash
dotnet publish src/DeskFolders -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist/self-contained
```

在 Windows 上调试运行：

```bash
dotnet run --project src/DeskFolders
```

推送到 GitHub 后，GitHub Actions 会在 Windows 上测试并打包；推送 `v*` 标签（如 `v1.0.0`）会自动创建 Release。详细说明（包括在 Linux 上交叉编译的注意事项）见 [AGENTS.md](AGENTS.md)。

# 安装、升级与卸载

## 系统要求

- Windows 10 或 Windows 11，64 位（x64）
- 不需要管理员权限

## 下载

在仓库的 **Releases** 页面下载最新版本（每次推送 `v*` 标签时由 GitHub Actions 自动生成）：

| 文件 | 大小 | 适用情况 |
| --- | --- | --- |
| `DeskFolders-win-x64.zip` | 约 60 MB | **推荐**。自带 .NET 运行时，解压即可运行 |
| `DeskFolders-win-x64-framework-dependent.zip` | 约 0.3 MB | 电脑上已安装 [.NET 8 桌面运行时（Windows Desktop Runtime x64）](https://dotnet.microsoft.com/download/dotnet/8.0) |

还没有 Release 时，可以在 **Actions** 页面打开最近一次成功的 `build` 运行，下载 `DeskFolders-win-x64` 构建产物。

## 安装

1. 解压 zip，把 `DeskFolders.exe` 放到一个**固定位置**，例如 `D:\Tools\DeskFolders\DeskFolders.exe`。
   不建议直接从"下载"文件夹或压缩包里运行，因为开机自启会记住 exe 所在的路径。
2. 双击 `DeskFolders.exe`。
3. 如果出现 **"Windows 已保护你的电脑"**（SmartScreen）：点击 **更多信息** → **仍要运行**。这是因为程序没有代码签名。
4. 桌面左上角出现 **"我的应用"** 文件夹，任务栏右下角的系统托盘出现 DeskFolders 图标，说明安装成功。
   托盘图标可能被收进 `^` 隐藏区域，可以把它拖到任务栏上常驻显示。

### 开机自动启动

右键托盘图标 → 勾选 **开机自动启动**。

这会写入当前用户的启动项（`HKCU\Software\Microsoft\Windows\CurrentVersion\Run\DeskFolders`），不需要管理员权限。也可以在 **任务管理器 → 启动应用** 中查看或关闭。

### 不要以管理员身份运行

请以普通方式运行 DeskFolders。如果以管理员身份运行，Windows 会阻止从资源管理器或桌面把文件拖进来。需要管理员权限的程序，可以右键它的图标 → **以管理员身份运行**。

## 升级

1. 右键托盘图标 → **退出**。
2. 用新版本的 `DeskFolders.exe` 覆盖旧文件（放在同一位置）。
3. 重新运行。

文件夹、图标和位置都保存在 `%APPDATA%\DeskFolders\config.json`，升级不会丢失。如果新 exe 放到了别的位置，运行一次后开机自启的路径会自动更新。

## 备份与迁移

所有数据都在 `%APPDATA%\DeskFolders\`（右键托盘图标 → **打开配置目录**）：

| 文件 | 内容 |
| --- | --- |
| `config.json` | 文件夹、图标入口、位置、设置。**只需要备份这个文件** |
| `icons\` | 图标缓存，删除后会自动重新生成 |
| `error.log` | 错误日志，反馈问题时请附上 |
| `config.corrupt-*.json` | 配置损坏时自动保留的备份 |

迁移到另一台电脑：先退出 DeskFolders，把 `config.json` 复制到新电脑的同一目录，再启动。如果新电脑上程序路径不同，图标会显示红色 `!`，右键 → 移除后重新拖入即可。

## 卸载

1. 右键托盘图标 → 取消勾选 **开机自动启动**（如果之前开启过）。
2. 右键托盘图标 → **退出**。
3. 删除 `DeskFolders.exe`。
4. （可选）删除数据目录：在资源管理器地址栏输入 `%APPDATA%\DeskFolders` 并删除该文件夹。

如果忘了第 1 步就删除了 exe，可以在 **任务管理器 → 启动应用** 中禁用 DeskFolders，或者在注册表中删除 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 下的 `DeskFolders` 值。

DeskFolders 不会修改你的程序、快捷方式或桌面文件，卸载后它们都保持原样。

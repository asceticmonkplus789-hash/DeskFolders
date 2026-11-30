# AGENTS.md — 给构建 / 开发 Agent 的说明

本文件写给帮忙构建、测试、修改本项目的 AI Agent（以及人类开发者）。用户文档见 [README.md](README.md)、[docs/INSTALL.md](docs/INSTALL.md)、[docs/USAGE.md](docs/USAGE.md)。

## 项目概况

DeskFolders 是一个 Windows 桌面工具：在桌面上放置类似手机文件夹的磁贴，点击展开后单击图标启动应用。

- 语言 / 框架：C# 12、.NET 8、WPF（另用 WinForms 的 `NotifyIcon` 做托盘图标）
- 目标平台：Windows 10/11 x64
- 无第三方 NuGet 依赖（测试项目除外：xUnit）

## 当前状态

- 全部代码可以编译，`DeskFolders.Core` 的 18 个单元测试通过，GitHub Actions 在 Windows 上构建通过。
- 已在 Windows（26H2，单屏 150% 缩放）上确认程序能启动、磁贴能正常加载（PR #1）。
- 用户实测结果：
  - **Win+D：通过**，磁贴一直可见。
  - **重启资源管理器：磁贴能保留**。资源管理器退出期间屏幕会黑几秒（壁纸由资源管理器绘制，属正常现象），磁贴留在黑屏上是预期行为，之后桌面恢复、磁贴仍在。已加固重新挂接逻辑（每秒重试 + 看门狗），**恢复后再按 Win+D 仍需复测**。
- 下面的"手动验证清单"**还没有完整跑过**。仍待验证的风险点：
  1. 图标透明边缘是否正确（无黑边 / 白边）—— `src/DeskFolders/Services/IconService.cs` 中 `FromHBitmapWithAlpha`
  2. 资源管理器重启、桌面恢复后，磁贴是否重新挂到新的桌面（再按 Win+D 仍可见、仍在其他窗口下方）—— `DesktopAttacher.IsAttached` / `AppController` 中的重试与看门狗
  3. 多显示器拔插后磁贴是否移回可用屏幕并保存位置 —— `FolderTileWindow.KeepInWorkingArea`

## 目录结构

```
DeskFolders.sln
Directory.Build.props              公共属性：Nullable、ImplicitUsings、EnableWindowsTargeting
src/DeskFolders.Core/              net8.0，与平台无关：模型、配置读写、布局计算
  Models/                          AppConfig / FolderGroup / AppEntry（即 config.json 的结构）
  Services/ConfigStore.cs          JSON 读写：原子写入、防抖保存、损坏备份
  Services/LayoutHelper.cs         窗口位置限制在屏幕内
  Services/EntryNaming.cs          由路径生成默认显示名
src/DeskFolders/                   net8.0-windows，WPF 应用
  App.xaml(.cs)                    单实例、异常处理、启动 AppController
  AppController.cs                 核心：分组、磁贴窗口、展开面板、拖放、启动、对话框
  Interop/NativeMethods.cs         P/Invoke 声明
  Interop/DesktopAttacher.cs       把窗口钉在桌面层
  Interop/ShellLink.cs             IShellLinkW COM 接口
  Services/                        IconService、ShortcutResolver、AppLauncher、AutoStartService、TrayIconService、AppPaths
  ViewModels/                      AppEntryViewModel、FolderGroupViewModel
  Views/                           FolderTileWindow（磁贴）、FolderPopupWindow（展开面板）、AppIconControl、InputDialog
  Themes/Styles.xaml               颜色、字体、控件样式
  Resources/app.ico                应用 / 托盘图标
tests/DeskFolders.Core.Tests/      xUnit，只测试 Core（可在任何系统上运行）
.github/workflows/build.yml        CI：Windows 上测试 + 发布；推送 v* 标签时创建 Release
```

## 构建命令

需要 .NET 8 SDK（8.0.x）。所有命令在仓库根目录执行。

```bash
dotnet restore
```

```bash
dotnet build -c Release
```

```bash
dotnet test tests/DeskFolders.Core.Tests -c Release
```

发布自带运行时的单文件 exe（约 66 MB，推荐分发）：

```bash
dotnet publish src/DeskFolders -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o dist/self-contained
```

发布依赖 .NET 8 桌面运行时的单文件 exe（约 0.4 MB）：

```bash
dotnet publish src/DeskFolders -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist/framework-dependent
```

在 Windows 上直接运行调试版：

```bash
dotnet run --project src/DeskFolders
```

预期结果：构建 0 警告 0 错误；测试 18/18 通过；`dist/*/DeskFolders.exe` 只有这一个文件。

## 在 Linux / macOS 上构建

`Directory.Build.props` 已设置 `EnableWindowsTargeting=true`，所以可以在非 Windows 系统上编译和发布 exe，**但无法运行 WPF 界面**。

注意：**Ubuntu 官方源里的 `dotnet-sdk-8.0`（源码构建版）不包含 WindowsDesktop SDK**，构建会报错：

```
error MSB4019: The imported project ".../Sdks/Microsoft.NET.Sdk.WindowsDesktop/targets/Microsoft.NET.Sdk.WindowsDesktop.targets" was not found.
```

请使用微软官方构建的 SDK：

- `dotnet-install.sh --channel 8.0`（来自 `dot.net`），或
- 微软的软件包源 `packages.microsoft.com`。Ubuntu 24.04 的微软源里没有 8.0，可以下载 22.04 源中的 `dotnet-sdk-8.0`、`dotnet-runtime-8.0`、`dotnet-hostfxr-8.0`、`dotnet-host`、`dotnet-targeting-pack-8.0`、`dotnet-apphost-pack-8.0`、`aspnetcore-runtime-8.0`、`aspnetcore-targeting-pack-8.0`、`netstandard-targeting-pack-2.1` 的 `.deb`，用 `dpkg -x` 解压到同一目录，再把 `DOTNET_ROOT` 和 `PATH` 指向其中的 `usr/share/dotnet`。

检查方法：`ls $(dirname $(readlink -f $(which dotnet)))/sdk/*/Sdks` 里应该有 `Microsoft.NET.Sdk.WindowsDesktop`。

还需要能访问 `api.nuget.org`（下载 Windows 目标包和运行时包）。

## 发布 Release

CI 会在每次推送和 PR 时运行测试并上传构建产物 `DeskFolders-win-x64`。推送 `v` 开头的标签时会自动创建 GitHub Release，并附上两个 zip：

```bash
git tag v1.0.0
```

```bash
git push origin v1.0.0
```

版本号同时修改 `src/DeskFolders/DeskFolders.csproj` 中的 `<Version>`。

## 手动验证清单（必须在 Windows 上进行）

1. 运行 exe：桌面左上角出现"我的应用"磁贴，托盘出现图标并弹出提示；任务栏和 Alt+Tab 中没有 DeskFolders。
2. 从桌面 / 资源管理器拖入几个快捷方式、一个 exe 和一个文件夹：显示清晰的图标（边缘无黑边 / 白边）和正确的名称。
3. 单击磁贴展开：单击图标能启动应用，面板自动折叠；右键"以管理员身份运行"、"打开文件所在的位置"正常。
4. 打开其他窗口：磁贴在它们下方；按 Win+D：磁贴仍然可见。
5. 托盘 →"新建文件夹"，拖动它的位置，把图标从第一个文件夹拖到它上面；退出并重新打开后，布局和内容不变。
6. 在任务管理器中重启"Windows 资源管理器"：几秒后磁贴和托盘图标恢复。
7. 勾选"开机自动启动"，注销并重新登录后自动运行。
8. 在 150% 缩放和多显示器下显示清晰、位置正确；拔掉副屏后，原本在副屏上的磁贴会移回可见区域。

出错时查看 `%APPDATA%\DeskFolders\error.log`。

## 关键实现说明

### 桌面层（`DesktopAttacher`）

- 加上 `WS_EX_TOOLWINDOW`、去掉 `WS_EX_APPWINDOW`：不出现在任务栏 / Alt+Tab。
- 用 `SetWindowLongPtr(GWLP_HWNDPARENT)` 把**所有者**设为 `Progman`：Win+D 会把桌面提到前面，它拥有的窗口也跟着显示。
- 钩住 `WM_WINDOWPOSCHANGING`，把 `hwndInsertAfter` 改成 `HWND_BOTTOM`，始终在其他窗口之下；桌面（`Progman` / `WorkerW`）处于前台时不干预。
- 收到 `TaskbarCreated` 广播（资源管理器重启）后，每秒对所有可见磁贴调用 `Reattach()`，直到都找到新的 Progman 为止（最多 30 秒）。
- 看门狗：每 10 秒检查一次 `DesktopAttacher.IsAttached`（`GetWindow(GW_OWNER)` 是否等于当前 Progman），没挂上的就重新挂接。用于资源管理器崩溃后没发出 `TaskbarCreated` 等情况。
- 磁贴窗口如果被系统销毁，`AppController.OnTileClosed` 会在 2 秒后重建（最多 20 次）。实测中资源管理器重启时磁贴没有被销毁。

**如果 Win+D 后磁贴消失**，备选方案是把窗口 `SetParent` 到桌面的 `WorkerW`（Windows 11 24H2 起，`SHELLDLL_DefView` 和 `WorkerW` 都在 `Progman` 下面，需要分别处理）。注意：子窗口形式的分层窗口（`AllowsTransparency=True`）需要 manifest 声明 Windows 8 及以上（已声明 Win10）。

### 图标（`IconService`）

- 优先使用 `IShellItemImageFactory.GetImage(96px, SIIGBF_ICONONLY)`，失败时退回 `SHGetFileInfo`。
- 不使用 `Imaging.CreateBitmapSourceFromHBitmap`（会丢失 alpha），而是用 `GetDIBits` 拷贝像素；根据"颜色分量是否都不大于 alpha"自动判断是否为预乘 alpha。
- 缓存：内存字典 + `%APPDATA%\DeskFolders\icons\{SHA1(路径|尺寸|修改时间)}.png`。

### 显示器布局

- 收到 `SystemEvents.DisplaySettingsChanged` 后在 WPF UI 线程关闭已展开的面板，并检查所有可见磁贴的位置。
- 磁贴首次显示、从托盘重新显示、拖动结束或显示配置变化时，用 Win32 的窗口像素矩形和最近显示器的工作区限制位置。调整时保持窗口层级和焦点，位置变化后保存配置。

### 数据与保存

- `ConfigStore.ScheduleSave` 在 UI 线程上立即序列化，500 ms 防抖后由后台线程写盘；先写 `.tmp` 再 `File.Move(overwrite)`。退出时 `Dispose` 会同步写盘。
- `AppController` 订阅每个分组的 `PropertyChanged` 和 `Items.CollectionChanged` 自动保存，大部分修改不需要手动调用 `Save()`。
- `FolderGroupViewModel` 在集合变化时把顺序同步回 `FolderGroup.Items`。

### 拖放

- 外部文件：`DataFormats.FileDrop`，效果按拖动源允许的效果选择（Link > Copy > Move，见 `AppController.ChooseFileDropEffect`）。
- 应用内拖动图标：自定义格式 `DeskFolders.AppEntry`，数据是 `AppEntryViewModel` 实例（只在本进程内有效）。
- 展开面板中拖动经过某个图标时，立即调用 `MoveEntry` 实时让位。

## 编码约定

- 代码注释和界面文字使用简体中文。
- 开启了 Nullable；不要引入新的警告。
- 同时引用了 WPF 和 WinForms：WinForms 的全局 using 已在 csproj 中移除，使用 WinForms 类型时请写 `using Forms = System.Windows.Forms;`。`DeskFolders.Core.Services.Rect` 与 `System.Windows.Rect` 同名，需要时用别名 `using CoreRect = DeskFolders.Core.Services.Rect;`。
- 与平台无关的逻辑尽量放进 `DeskFolders.Core` 并补充单元测试。
- 在 XAML 中新增 `StaticResource` 时，请在 `Themes/Styles.xaml` 中定义；资源缺失只会在 Windows 运行时报错，编译时发现不了。

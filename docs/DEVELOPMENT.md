# freeworker 开发记录与架构指南

freeworker 把 Windows 桌面上的项目整理到可移动、可折叠的分区里。设计时首先确定了一条规则，**用户拖动的是图标的归属和顺序，磁盘上的文件保持原位**。这条规则也决定了自动归类如何处理手动操作、关联目录断开时显示什么，以及退出时怎样恢复原桌面。

本文按版本回顾主要改动，再以 1.5 的源码说明各部分如何配合。想先看运行效果，可以直接从下面的构建与测试开始。

## 从源码构建

准备一台装有 .NET Framework 4.8 的 Windows 电脑，在仓库根目录打开 Windows PowerShell 或 PowerShell 7。完整测试需要能显示窗口、访问 Windows Shell 的交互式桌面会话。

```powershell
# 仅编译，生成 build\freeworker.exe
.\build.ps1

# 编译主程序和所有测试，逐个运行测试
.\build.ps1 -Test

# 也可以把测试和预览图放在独立的目录
.\build.ps1 -Output .\build-check -Test
```

[构建脚本](../build.ps1) 优先查找系统的 `Framework64\v4.0.30319\csc.exe`，缺少时再找 32 位 Framework 目录。代码使用 C# 5 兼容写法。脚本将 `src` 下的 C# 文件编译为 AnyCPU 窗口程序，嵌入图标和 [应用清单](../src/freeworker.manifest)，无需还原 NuGet 包。清单中的 `asInvoker` 让程序以当前调用者的权限启动。

**运行主程序会读取真实桌面。** 默认启用自动整理和「只显示分区」。当分区可见且其中有项目时，程序会尝试暂时隐藏 Windows 原图标。只想查看示例效果时，可先运行 `-Test`，然后打开输出目录中的 `preview.png`、`appearance.png` 和 `rename.png`。界面测试使用样例目录和模拟的图标开关。

要体验实际桌面，双击 `build\freeworker.exe`。按 `Ctrl + Alt + Q` 切换显示状态。关闭管理窗口后程序留在托盘，选择托盘菜单中的「退出 freeworker」才会结束进程。若要覆盖同一路径的 EXE，请先退出正在运行的那一份。

## 从 1.0 到 1.5

| 版本 | 使用中需要解决的问题 | 实现与验证重点 |
| --- | --- | --- |
| 1.0 | 文件散落在桌面，部分工作目录需要随时查看，还希望保留壁纸 | 实现自动归类、手动固定、关联文件夹、拖放排序、布局保存和透明度预览。最初默认保留 Windows 原图标，允许手动隐藏。 |
| 1.0.1 | 标题旁的竖条、项目数和滚动条占用空间 | 精简分区标题、管理列表和外观预览。隐藏纵向滚动条，保留滚轮浏览，检查小窗口内容溢出时能否滚到底部。 |
| 1.1 | 同一文件在原桌面和分区重复显示，隐藏原图标又会让回收站难找 | 默认开启「只显示分区」，用独立状态记录恢复责任。新增「系统」类别，支持回收站和此电脑，并验证原先已隐藏、切换失败与重新启动等情况。 |
| 1.2 | 只能从右下角调大小，所有分区共用一种图标尺寸 | 增加四边和四角拖动，支持分区单独设置图标大小。把边界算法拆出来，用负坐标和小屏幕样例验证，再从 WPF 控件验证八个拖动区域。 |
| 1.3 | 改名需要打开对话框，双击标题原来用于折叠 | 双击标题栏或按 F2 原地编辑，折叠保留在箭头按钮。把编辑框与刷新的标题内容分离，验证输入中文后刷新、取消、提交和重新读取布局。 |

## 1.4 和 1.5 的实现

1.4 将系统菜单交给 [NativeMenu.cs](../src/NativeMenu.cs)。图标获取鼠标焦点时拦截自动滚动请求，避免图标在两次点击之间移位。列表内容和尺寸不变时保留原控件。

1.5 在 ZoneWindow 中把临时预览和持久化的 Collapsed 字段分开。进入和离开分别等待 180 和 280 毫秒。编辑、菜单与拖动期间延后收回。Ui.ApplyFonts 从本机可用字体里选择中英文字体，标题默认继承界面设置。界面测试覆盖临时展开时的布局保持、单击与双击、字体切换和保存。

## 程序如何组织

### 启动和窗口生命周期

[Program.cs](../src/Program.cs) 在 STA 主线程启动 WPF。会话内的命名互斥量保证单实例，重复运行时通过事件通知现有进程打开管理窗口。登录启动会传入 `--background`，首次没有可用布局时仍显示管理窗口。

[Host.cs](../src/Host.cs) 管理应用生命周期、托盘、快捷键、扫描和保存。WPF 负责绘制管理窗口与各个分区。Windows Forms 提供托盘图标、屏幕工作区和文件夹选择器。两者都能通过系统自带的程序集使用。

| 需要改动的功能 | 阅读入口 |
| --- | --- |
| 管理窗口、偏好设置、外观示例 | [Hub.cs](../src/Hub.cs)、[Ui.cs](../src/Ui.cs)、[WallpaperSample.cs](../src/WallpaperSample.cs) |
| 新建分区、右键菜单、布局导入导出、登录启动 | [Commands.cs](../src/Commands.cs)，与 `Host.cs` 共同组成 `Host` |
| 文件发现、布局结构、归类和排列 | [Model.cs](../src/Model.cs)、[Organizer.cs](../src/Organizer.cs) |
| 分区绘制、拖放、标题编辑、缩放和透明度 | [ZoneWindow.cs](../src/ZoneWindow.cs)、[PinDrop.cs](../src/PinDrop.cs)、[InlineTitle.cs](../src/InlineTitle.cs)、[ResizeBounds.cs](../src/ResizeBounds.cs)、[ZoneGlass.cs](../src/ZoneGlass.cs) |
| 系统图标、文件打开与定位、窗口层级 | [Shell.cs](../src/Shell.cs)、[SystemItems.cs](../src/SystemItems.cs)、[DesktopMode.cs](../src/DesktopMode.cs) |

每个 `Zone` 对应一个 `ZoneWindow`。`Host.Update` 对照当前布局新建、刷新或关闭窗口。管理窗口可以独立隐藏。`Host` 只在显式退出时关闭应用，并在退出前停止扫描计时器、写入待保存的布局、尝试恢复图标、释放热键和托盘资源。

### 一份文件从发现到移除

假设桌面新出现一份「会议记录.pdf」。下面这条路径最适合用来跟踪整理逻辑。

1. `Host.Scan` 启动后台任务，`DesktopScan.Files` 读取用户桌面和公共桌面的第一层，跳过隐藏项、系统属性项、`desktop.ini` 和 `Thumbs.db`。计时器约每 3 秒触发一次，上一轮未完成时跳过重复扫描。
2. 结果经 WPF `Dispatcher` 回到界面线程。若期间导入了新布局或关闭了自动整理，旧结果会被丢弃。`Organizer.Sync` 按路径忽略大小写去重，跳过已收录或已排除的项目，将 PDF 加入「文档」并记录到 `Layout.Managed`。
3. 把它拖到「本周项目」时，`Organizer.Pin` 从其他普通分区和 `Managed` 中移除这条引用，再加入目标分区。下一次扫描看到已有归属，会保留手动选择。拖到某个图标上时，`Host.Pin` 还会把它排在该图标之前。
4. 选择「从分区移除」后，`Organizer.Unpin` 将路径加入 `Layout.Excluded`，避免下一轮又把它收回来。手动重新固定会清除该路径的排除记录。「恢复收录」会清空整个排除列表并开启自动整理。

这里有两个容易忽略的细节。第一，类别由 `CategoryId` 标识，给「文档」改名不会改变归类规则。第二，只有 `Managed` 中的引用会因桌面项目消失而被自动清理。手动固定依赖路径，外部移动或重命名文件后，旧引用需要手动更新。

拖放协议也体现了这条规则。外部 `FileDrop` 优先接受链接效果，其次接受复制效果，只读取路径。只有进程内正在进行的拖动才能使用移动效果。关联文件夹拒绝接收拖放，从目录中拖到普通分区只会增加固定引用。

### 空目录和读取失败要分开

早期的目录枚举在读取失败时也会得到空列表。若把这份结果交给归类逻辑，暂时断开的目录就会被当成已经清空。当前 `DesktopScan.TryRead` 用空列表表示读取成功但没有可见项目，用 `null` 表示无法读取。

- 用户桌面或需要读取的公共桌面失败时，跳过本次合并，保留上次布局。
- 关联文件夹由 `Host.ReadFolder` 单独读取。`Zone.Folder` 保存目录路径，`Host.mirrors` 在内存中保留本次运行最后读到的项目。读取失败时显示离线，重连后再更新。
- 关闭自动整理只影响桌面扫描。关联文件夹仍会刷新。分区已删除或已更换源目录时，旧任务的结果会被忽略。

### 桌面层级和原图标恢复

分区使用独立的透明工具窗口。`Shell.Attach` 设置窗口扩展样式，`PlaceGroup` 通常将分区放到普通窗口下方。Windows 切换到桌面时，Explorer 可能再次调整窗口顺序。程序监听前台变化，在相关切换后延迟约 180 毫秒重新检查，把分区排在桌面窗口上方。这个机制依赖 Explorer 的实际窗口顺序。

隐藏原图标和调整窗口层级分别处理。`Host.SyncDesktop` 检查「只显示分区」、分区可见性和是否有内容。`DesktopMode` 读取当前图标状态，按下表处理。

| 原图标状态 | 接管时 | 隐藏分区或正常退出时 |
| --- | --- | --- |
| 可见 | 启动恢复进程，临时隐藏桌面图标层 | 尝试恢复可见，成功后清除窗口属性 |
| 已隐藏 | 保留原状态，不创建恢复标记 | 保持隐藏 |
| 无法读取 | 放弃切换并提示 | 不猜测原状态 |

[DesktopLayer.cs](../src/DesktopLayer.cs) 不再将隐藏偏好写入系统。辅助进程等待主进程退出，仅尝试恢复本次接管的图标层。两个进程同时被强制结束时可能需要注销再登录。若图标未恢复，可以在 Windows 桌面空白处右键，选择「查看 → 显示桌面图标」。

回收站和此电脑没有普通文件路径。`SystemItems` 只识别这两个虚拟对象，默认收录回收站，根据 Windows 的单独显示设置决定是否加入此电脑。`Shell.Open` 对它们使用固定的资源管理器参数。移除回收站图标只改变分区记录。

### 图标、透明度和鼠标输入

图标读取可能涉及磁盘或 Shell 扩展。`IconLoader` 在单独的 STA 线程上读图标，同一路径的请求共用一次读取。`Shell.FileIcon` 先向 `IShellItemImageFactory` 请求图标，失败时尝试 `SHGetFileInfo`。返回的图像经过 `Freeze()` 再交给界面线程。F5 可清空缓存并重新扫描。

分区每页最多创建 96 个图标。纵向滚动条设置为 `Hidden`，保留滚动响应。横向使用 `Disabled`，让 `WrapPanel` 按可用宽度换行。两者都改成 `Hidden` 可能使面板按无限宽度测量，出现图标只排一行的情况。

`ZoneGlass` 分别绘制背景、图标文字和鼠标感应层。外观页显示透明度，布局保存不透明度，两者之和为 100。默认移开时透明 85%，对应 `Opacity = 15`。悬停时透明 0%，对应 `HoverOpacity = 100`。完全淡出时仍保留 Alpha 为 1/255 的感应层，让鼠标移回后能唤起分区。其代价是分区仍会占用点击区域。需要操作下方桌面时可临时隐藏分区。程序直接透出当前桌面，设置页使用本地绘制的壁纸示例。

### 缩放与标题编辑

拖动左边或上边会改变窗口原点。若持续累加相对窗口的位移，固定的对边也可能漂移。`ZoneWindow.AddGrip` 在拖动开始时保存屏幕指针坐标、窗口矩形和变换矩阵。后续每次都用相对起点的总位移，转换为 WPF 设备无关单位后交给 `ResizeBounds.Compute`。展开时最小尺寸为 244 × 160，工作区更小时以实际可用空间为限。折叠高度为 48，只保留左右两个拖动区域。

普通滚轮用于浏览。单区图标大小通过三横菜单的「视图」调整，每档 8 个单位，范围为 24 到 64。`IconSizeOverride = 0` 表示跟随全局尺寸。全局设置有 32、40、48 三档。

标题栏的单击、双击与拖动共用同一块区域。`InlineTitle.cs` 先记录按下位置，移动超过系统阈值才调用 `DragMove`。双击名称进入编辑，双击空白处收放，按钮和输入框不触发标题拖动。编辑框始终保留在窗口的可视树中，目录刷新重建普通标题时，编辑中的草稿仍然存在。编辑期间暂停窗口级快捷键，回车提交，Esc 取消，空白名称保留原名。提交只修改分区标题。

## 布局与故障恢复

布局位于 `%LOCALAPPDATA%\freeworker`。`Host.Schedule` 将连续修改合并，在最后一次调度约 420 毫秒后保存。`LayoutStore` 使用 UTF-8 JSON，写入同目录临时文件并刷新到磁盘。首次保存用 `File.Move`，已有文件用 `File.Replace` 替换。

| 文件 | 用途 |
| --- | --- |
| `layout.json` | 当前布局、路径、归类状态、外观和窗口位置 |
| `layout.json.bak` | 上一次替换时保留的布局。主文件缺失或损坏时尝试读取 |
| `layout.json.corrupt-*` | 主文件读取失败后再次保存时保留的损坏版本，避免覆盖可用备份 |
| `before-import.json` | 确认导入后、替换布局前保存的原布局 |
| `restore-desktop.flag` | 仅用于迁移旧版本的恢复标记 |
| `last-error.txt` | 程序入口捕获异常时尝试写入的错误记录 |

布局保存路径，不打包文件内容。导入可能读取所引用的图标或网络目录，只导入来源可信的布局。提交问题报告前请检查布局、日志和图片中的本机路径。登录启动默认关闭，启用后会在当前用户的 `Run` 项中记录带 `--background` 的程序路径，移动 EXE 后需要更新该选项。

## 测试和调试

`build.ps1 -Test` 会查找 `tests\*Tests.cs`。每个测试文件提供独立入口，和除 `Program.cs` 以外的应用源码一起编译，定义 `TESTING`，再传入 `--background` 运行。任何编译或运行返回非零退出码时，脚本都会停止。新增测试可沿用这一结构。

| 测试 | 主要检查 |
| --- | --- |
| [ModelTests](../tests/ModelTests.cs) | 中文路径、字段默认值、重复记录、JSON 往返、备份恢复、可见目录项 |
| [OrganizerTests](../tests/OrganizerTests.cs) | 重复扫描、手动固定优先级、排除与恢复、负坐标、排列容量和重叠 |
| [DesktopTests](../tests/DesktopTests.cs) | 用模拟读写函数检查图标状态恢复、重复调用、失败分支和系统项目 |
| [ResizeTests](../tests/ResizeTests.cs) | 四边、四角、固定对边、极端偏移、小工作区和分数坐标 |
| [ShellTests](../tests/ShellTests.cs) | 读取系统图标状态、检查图像和隐藏窗口样式，验证不存在的文件被拒绝 |
| [UiTests](../tests/UiTests.cs) | 样例桌面、目录断开与重连、透明命中、滚动、缩放、标题草稿和保存 |

测试生成后，可以从仓库根目录单独重跑某组。以下命令使用默认输出目录。

```powershell
.\build\OrganizerTests.exe
.\build\ResizeTests.exe
.\build\ShellTests.exe --icons-only
.\build\UiTests.exe --background
```

`UiTests` 会短暂创建透明窗口和托盘图标，并尝试注册快捷键。它通过模拟指针位置和 WPF 路由事件验证拖动，不移动真实鼠标。预览图由测试窗口内容渲染。`DesktopTests` 和 `UiTests` 都使用模拟的图标开关，`ShellTests` 只查询实际图标状态。自动化结果无法覆盖真实 Explorer 的所有切换行为。

**排查问题时先缩小范围。** 文件被重复收录时，先在 `Organizer.Sync` 检查 `Managed`、`Excluded` 和各分区的 `Paths`。缩放异常时，先运行 `ResizeTests` 排查几何计算，再看 `UiTests.cs` 中的 `VerifyGrips` 如何检查命中区域和坐标换算。改名时丢字可从 `VerifyInlineTitle` 入手，它会在输入后主动刷新窗口，并检查提交前后的标题。

正常构建直接嵌入 `src/freeworker.ico`。若修改了 [图标绘制代码](../tools/MakeIcon.cs)，可在默认构建完成后生成一个单独的候选文件和预览图。

```powershell
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
& $compiler /nologo /r:System.Drawing.dll /out:build\MakeIcon.exe tools\MakeIcon.cs
if ($LASTEXITCODE -eq 0) {
    .\build\MakeIcon.exe build\candidate.ico build\icon-preview.png
}
```

## 兼容性与手动验证

现有验证环境为 Windows 10 22H2。Windows 11 和 Wallpaper Engine 的播放、暂停、交互策略尚未实机联测。程序使用系统 DPI 感知，多屏缩放比例不同时可能出现清晰度差异。关联文件夹采用定时读取，大目录和网络盘的更新延迟可能超过一个扫描周期。

建议在独立的测试桌面上补充以下操作，并记录系统版本、显示器缩放和复现步骤。

- 分别从原图标可见和已隐藏两种状态启动，切换「只显示分区」，再从托盘正常退出，检查原状态是否保留。
- 在副屏上调整窗口，按 Win + D、切换显示器后检查层级和位置。若分区未返回，可通过托盘隐藏再显示。
- 在关联文件夹分区内用中文输入法改名，同时让样例目录出现新文件。确认候选词、输入草稿和提交结果符合预期。
- 把透明度调至 100%，分别测试仅背景淡出和内容一起淡出。确认悬停能恢复图标，隐藏分区后能操作下方桌面。

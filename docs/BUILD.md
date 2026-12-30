# freeworker 2.0.5

中文 Windows 桌面分区工具。功能与用户数据说明见「使用说明.txt」。

## 编译

在 Windows 10 或 Windows 11 上使用 .NET Framework 4.8、Windows PowerShell 或 PowerShell 7。
无需 NuGet 包。解压后在源码根目录运行以下 PowerShell 命令。

    .\build.ps1

输出位于 build\freeworker.exe。可通过 -Output 指定其他目录。脚本使用系统内置的 C# 编译器，以 AnyCPU 构建 WPF 桌面应用，嵌入清单和图标。登录启动使用 --background 参数。

## 可选安装包

在 Windows 上准备带 msilib 的 Python 3.10 至 3.12。先运行 build.ps1，再执行以下命令。便携版不需要 Python。

    python tools/build_msi.py build/freeworker.exe

生成 build/freeworker-2.0.5-setup.msi。安装包为当前用户创建程序目录和开始菜单快捷方式，默认关闭登录启动。制作新版安装包时须同步程序、清单、安装脚本中的版本号，并为新版本分配新的 ProductCode，保留 UpgradeCode。

## 验证

    .\build.ps1 -Test

测试需要交互式 Windows 会话。数据和布局测试在构建目录内创建临时样本。Shell 测试只读取系统图标显示状态、图标和窗口样式，未调用系统图标开关。界面测试使用模拟图标开关，会短暂创建透明窗口和托盘图标，运行后退出。DisplayTests 验证 DPI 感知、双屏坐标换算、两份自动备份上限和全局热键移除。

StabilityTests 使用 56 个临时目录验证监听，模拟缓冲溢出、断线与桌面切换，并检查诊断日志轮转。

UiTests 还会模拟不同点击间隔，验证快速打开、稍停改名、取消编辑、更新说明排版和稍后提醒。

UiTests 用样例目录替代实际桌面，验证归类、移除排除、离线恢复、文件夹更新、布局持久化、透明度滑杆、淡化和恢复，以及 WPF 鼠标命中区域。在构建目录输出界面预览。测试不控制用户鼠标，不会启动第三方壁纸程序或写入登录项。

UpdateTests 使用临时可执行副本验证替换、重启和回滚，同时验证检查日期、关闭开关、校验失败和预发布过滤。测试不访问 GitHub。

## 结构

- CheckVersion.cs 检查版本，UpdateDialog.cs 负责显示更新内容，Upgrade.cs 下载、校验和替换程序。
- Program.cs 和 Host.cs 负责单实例、启动、托盘、窗口和后台刷新。
- Model.cs 与 Organizer.cs 管理布局、文件引用、分类规则和屏幕边界。
- ZoneWindow.cs、ZoneTiles.cs、InlineTitle.cs、ResizeBounds.cs、PinDrop.cs、ZoneGlass.cs 处理分区、标题栏改名、边缘缩放、拖放和透明度切换。
- Hub.cs、Ui.cs、Commands.cs 和 WallpaperSample.cs 提供设置窗口、交互与本地矢量壁纸示例。
- Shell.cs 和 SystemItems.cs 负责 Windows 图标、系统虚拟项、定位及窗口层级。DesktopMode.cs 和 DesktopLayer.cs 只临时隐藏图标层，恢复进程随主程序退出。NativeMenu.cs 调用系统右键菜单。
- tools\MakeIcon.cs 用于重新生成图标，正常编译使用 src 目录中的 freeworker.ico、freeworker.ink.ico 和 freeworker.silver.ico。

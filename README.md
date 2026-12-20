# freeworker

**给 Windows 桌面分区，文件留在原处。** 可以让新文件自动归类，也可以自己拖放，或把常用文件夹的内容放在桌面上。鼠标移开时分区淡出，移回来就能看清图标和名称。

[**官网与交互演示**](https://starlight020126.github.io/freeworker/)　·　[**下载 Windows 版 EXE**](https://github.com/starlight020126/freeworker/releases/latest/download/freeworker.exe)　·　[发行包与校验值](https://github.com/starlight020126/freeworker/releases/latest)　·　[使用说明](使用说明.txt)　·　[完整制作过程](docs/DEVELOPMENT.md)　·　[反馈问题](https://github.com/starlight020126/freeworker/issues)

![freeworker 管理窗口与桌面分区示例。文档、图片与影音、系统图标分开显示。](docs/images/desktop.png)

## 1.9.3 · Delete 与回收站

**Delete 的行为已改变。** 在 freeworker 中选中项目后按 Delete 会请求 Windows 将原文件送入回收站。系统可能不再询问。删除快捷方式仅回收快捷方式本身。

- 支持分区内单选、多选，以及桌面散放图标的框选。
- 支持本地固定磁盘上的普通文件、文件夹和快捷方式。选中项包含系统图标时不会执行删除。
- 编辑名称时保留文本删除功能。freeworker 不提供 Shift+Delete 永久删除。

## 拖入文件夹与文件改名

- 同一分区或跨分区拖到实际文件夹图标上，松手会移动原文件。支持多选。开始拖动后按住 Ctrl 再松手可复制。快捷方式只移动或复制快捷方式本身。
- 拖到普通分区的空白处仍只调整归属，文件留在原位置。
- 双击图标下的名称或选中后按 F2 改名，回车保存，Esc 取消。文件扩展名保留。双击图案仍可打开项目。

## 软件内更新

**1.8.5 及更早版本请先从托盘退出，手动替换原位置的 freeworker.exe，再启动一次。** 从 1.9.0 开始，后续正式版可在软件内更新。

- 每天首次启动时自动查询 GitHub 正式版。可在「偏好设置」关闭，也可通过托盘或偏好设置手动检查。
- 发现新版会显示更新说明。可以立即更新、稍后提醒或跳过此版本。只有选择立即更新才下载。
- 下载后核对文件大小、SHA-256 和版本，再保存布局、替换并重启。新版无法启动或在就绪前退出时尝试恢复旧版。

## 分区对齐与渐显

- 调整中间分区宽度时，下方分区保持原宽。调整整列顶部的右边框时，紧邻且左边对齐的下方分区可跟随调整。
- 拖动右边框靠近正上方分区时实时吸附。双击右边框，或选「☰ → 视图 → 与上方右边对齐」，即可直接对齐。按住 Alt 拖动可自由调整。
- 上下吸附间距缩至 4，分区最低高度降至 128。缩小圆角，鼠标移入时用 300 毫秒渐显，移出时用 360 毫秒渐隐。

升级前请从托盘退出旧版，再替换原位置的 freeworker.exe。已有分区和偏好设置会保留。

## 多选文件，一起拖走

- 在同一分区内，按住 Ctrl 逐个点选，按住 Shift 选择连续项目。Ctrl+A 全选，Esc 取消。选好后可一起拖到其他分区。
- 桌面框选优先选中分区外的文件。框内没有图标时才提示新建分区。要在有图标的位置建分区，可从管理窗口选择「框选新建」。
- 在「只显示分区」模式下，原本位于桌面的文件可以从普通分区拖回桌面空白处。
- 支持向接受 Windows 文件拖放的应用传递文件和文件夹。快捷方式传递 .lnk 文件本身，接收方决定是否支持文件夹。右键菜单仍针对单项。

将选中的文件拖到回收站会触发系统回收操作，可能不会再次询问。

## 桌面空白处建分区

在桌面空白处按住左键拖动，避开图标，松手后点「在此新建分区」。点其他位置或按 Esc 取消。如果动态壁纸拦截了鼠标，使用管理窗口的「框选新建」。拖动分区时松手对齐，按住 Alt 可跳过吸附。

首次运行会整理已有桌面项目。**之后下载到桌面的文件默认留在分区外**，可以直接双击打开，也可以拖进已有分区。

> 将文件拖到回收站图标会触发 Windows 回收操作，系统可能不再询问。仅想整理时，请拖到普通分区的空白处。


鼠标停在收起的分区上即可临时展开，移开自动收回。双击空白处可固定展开。进入「壁纸与外观」，可分别选择标题和界面的中英文字体。

![悬停时显示居中的名称和两侧操作按钮](docs/images/hover.png)

## 第一次使用

1. 下载 `freeworker.exe`，保存到你准备长期保留的目录，双击运行。程序免安装，使用普通用户权限，需要 .NET Framework 4.8。
2. 桌面项目会自动分组。拖标题移动，拖四条边或四个角调整尺寸。双击图标即可打开原文件。
3. 双击居中的名称改名，按回车保存，按 Esc 取消。分区名和磁盘上的文件夹名相互独立。

> **刚打开，原来的桌面图标去哪了？** 默认开启「只显示分区」，有内容的分区显示时会暂时收起 Windows 原图标。按 **Ctrl + Alt + Q** 切回原桌面，再按一次返回分区。在「偏好设置」里关闭该选项，可以同时显示两者。程序不会为整理桌面而搬移或删除你的原文件。

**关闭管理窗口后，程序仍在运行。** 双击托盘图标可回到管理界面。需要完全退出时，右键托盘图标，选择「退出 freeworker」。程序会尝试恢复运行前的图标显示状态。

## 三种整理方式可以混用

| 想做什么 | 操作 |
| --- | --- |
| 新文件自动归位 | 打开「自动归类新桌面项目」后，按快捷方式与程序、文档、图片与影音、文件夹、其他和系统归类。回收站和已启用的此电脑也会收录。 |
| 为一个项目建立专属分区 | 点击「新建分区」，从资源管理器或其他分区拖入项目。手动固定的归属优先，自动扫描不会把它移回去。 |
| 随时查看某个目录 | 选择「关联文件夹」，约每 3 秒更新第一层可见项目。关联区不接收文件写入，可以从中把项目固定到其他分区。 |

若只想调整分区归属，请把图标拖到另一个普通分区的空白处。**右键打开的是 Windows 系统菜单，其中的删除、剪切等操作会直接作用于原文件。**想重新归类已移除的桌面项目，可以使用「偏好设置 → 恢复收录」。手动固定的文件如果在其他程序中移动或改名，需要重新固定。

## 保留壁纸，也看得清图标

在「壁纸与外观」分别设置移开和悬停时的透明度。默认值是 85% 和 0%。想让分区在闲置时完全隐去，将移开透明度设为 100%，再开启「图标和文字一起淡出」。移回原位置即可唤出分区。透明区域仍响应鼠标，操作下层桌面时可暂时隐藏分区。

![独立调节两种透明度，并在右侧小分区中预览](docs/images/appearance.png)

| 操作 | 效果 |
| --- | --- |
| 双击名称或按 F2 | 原地修改分区名称 |
| 双击分区空白处 | 折叠或展开 |
| 左上角三横菜单 → 视图 → 图标大小 | 六档可选，也可跟随全局 |
| 普通滚轮、Page Up / Page Down | 滚动浏览、超过 96 项时翻页 |
| F5 | 刷新图标和目录 |
| Ctrl + Alt + Q | 切换分区与原桌面。快捷键被占用时可用托盘菜单 |

![直接编辑分区标题](docs/images/rename.png)

## 更新、订阅和卸载

- **订阅新版本**　登录 GitHub，在本仓库右上角选择 **Watch → Custom → Releases** 并保存。也可以订阅 [Releases Atom 源](https://github.com/starlight020126/freeworker/releases.atom)。[GitHub 通知设置说明](https://docs.github.com/en/subscriptions-and-notifications/get-started/configuring-notifications)
- **手动更新**　可以先导出布局备份。通过托盘正常退出后，用新 EXE 替换旧文件，再启动。1.9.0 起也可以直接在托盘里选择「检查更新」。
- **移除程序**　登录启动默认关闭。如果开启过，先在「偏好设置」关闭，再退出并删除 EXE。只有确定不再需要布局和备份时，才删除 `%LOCALAPPDATA%\freeworker`。
- **恢复原图标**　异常结束后如图标没有回来，可在 Windows 桌面空白处右键，勾选「查看 → 显示桌面图标」。再次启动 freeworker 时，如需一直看见原图标，请关闭「只显示分区」。

程序只临时隐藏当前会话的图标层。任务管理器中可能会出现第二个 freeworker 进程，它负责主程序意外结束后的恢复，不另设启动项。如果两个进程都被强制结束，可能需要注销再登录。

布局和备份保存在 `%LOCALAPPDATA%\freeworker`，其中包含文件路径。请只导入可信的布局，反馈问题时先遮盖用户名、路径和个人文件名。

## 下载校验与兼容性

当前 EXE 未进行代码签名。在下载目录打开 PowerShell，运行以下命令，把结果与[对应发行页](https://github.com/starlight020126/freeworker/releases/tag/v1.7.4)的 `SHA256SUMS.txt` 对照。源码自行编译的二进制文件可能有不同的哈希值。

```powershell
Get-FileHash .\freeworker.exe -Algorithm SHA256
```

已在 Windows 10 22H2 测试。Windows 11 和 Wallpaper Engine 的实际播放与交互尚未联测。混合缩放的多屏环境可能有清晰度差异。若按 Win + D 或重启资源管理器后看不到分区，可通过托盘隐藏再显示一次。

## 从源码构建

在 Windows 上解压源码，进入仓库根目录打开 PowerShell。使用 .NET Framework 自带的 C# 编译器，不需要下载 NuGet 依赖。

```powershell
.\build.ps1
.\build.ps1 -Test
```

程序输出到 `build\freeworker.exe`。测试需要交互式 Windows 桌面，会短暂出现托盘图标。请先阅读[构建与测试说明](docs/BUILD.md)。

- [从 1.0 到 1.7.4 的完整制作过程](docs/DEVELOPMENT.md)记录了技术选择、归类规则、桌面图标恢复、透明窗口命中、拖动和中文改名的实现与调试。
- [版本记录](CHANGELOG.md)列出各版本改动。早期提交按保存下来的五份源码快照整理，提交时间代表归档入库时间。
- [MIT 许可证](LICENSE)允许使用、修改和分发，包括商用。请保留版权和许可声明。欢迎通过 Issues 和 Pull Requests 反馈或贡献。

---

**English** · A portable Windows desktop organizer with automatic grouping, manual pinning, live folder views and hover transparency. The current interface is in Simplified Chinese. [Download freeworker](https://github.com/starlight020126/freeworker/releases/latest) or build with Windows PowerShell and .NET Framework 4.8. Press **Ctrl + Alt + Q** to switch back to the original desktop. Exit from the system tray to restore the previous icon visibility.

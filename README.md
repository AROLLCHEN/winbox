<p align="center">
  <img src="assets/WinBox.svg" width="104" alt="WinBox 图标">
</p>
<h1 align="center">WinBox</h1>
<p align="center">把桌面文件分组，把常用文件夹放到手边。</p>
<p align="center">
  <a href="https://github.com/AROLLCHEN/winbox/releases/latest/download/WinBox.exe">下载 Windows x64 版</a>
  · <a href="https://github.com/AROLLCHEN/winbox/releases">更新记录</a>
</p>

## 开始使用

将 `WinBox.exe` 放在固定目录，双击运行。发布版已包含 .NET 运行环境。首次启动会在桌面上创建「文件夹」「应用与快捷方式」「桌面文件」三个盒子。

多屏使用时，盒子会跟随所在显示器的 Windows 缩放比例调整。把盒子拖到另一块屏幕，图标、文件名、菜单和操作区域会一起缩放，无需手动修改设置。

单屏和双屏分别记住盒子的位置与尺寸。断开显示器时，WinBox 会优先保留仍在屏幕内的盒子，把其余盒子放进空白区域。空间不足时会缩小盒子或改用网格排列。恢复相同的屏幕排列、工作区和缩放比例后，会自动还原之前的布局。

拖动时，标题和文件名保持原来的颜色。松开鼠标后，文字会根据落点的背景明暗调整。靠近屏幕边缘或其他盒子时会逐渐吸附。

| 想做什么 | 操作 |
| --- | --- |
| 整理桌面 | 把桌面项目拖到盒子空白处，保留原文件路径 |
| 新建盒子 | 点击「···」→「新建盒子」，可以直接选择映射文件夹，也可以留空用于桌面分组 |
| 查看其他目录 | 点击「···」→「映射文件夹」→「选择文件夹」。点击左上角文件夹图标或按 Ctrl + Enter 在资源管理器中打开当前目录 |
| 查找文件 | 按 Ctrl + F 在当前盒子内按名称筛选，Enter 打开第一项，Esc 退出查找。宽盒子也可直接点放大镜 |
| 浏览文件夹 | 双击进入，Alt + 左右方向键或鼠标侧键后退和前进。Page Up、Page Down 翻页 |
| 切换显示方式 | 使用 Ctrl + 1 切为图标，Ctrl + 2 切为详细信息。也可用「查看」菜单，点击列标题排序 |
| 调整布局 | 拖动标题栏移动盒子，拖动边缘缩放，按住 Alt 暂停吸附 |
| 调整外观 | 在「···」→「外观」中选择配色，调整透明度、模糊和圆角，或启用液态玻璃 |
| 切换显卡渲染 | 点击「···」→「设置」→「GPU 加速」，悬停可查看显卡或回退提示 |
| 设置开机启动 | 右键系统托盘中的 WinBox 图标，打开「设置」→「开机启动」 |

右键标题栏可管理盒子，右键空白区域可操作当前目录，右键文件可操作选中项。按住 Shift 右键文件可直接调用系统菜单。

开机启动优先使用当前用户的 Windows 登录任务，程序会在界面就绪后恢复正常优先级。已启用的旧版启动项会在同一路径升级时迁移。任务不可用时使用当前用户的启动项。移动程序前请先关闭开机启动，再从新位置启用。

**文件操作会影响磁盘上的内容。** 映射目录中支持进入子文件夹、框选、复制、粘贴、重命名和删除。把文件拖进实际文件夹时可能触发移动或复制。删除盒子只移除分区和分组，保留磁盘文件。

液态玻璃默认使用 Direct3D 11 硬件加速，处理背景混色、折射、高光和阴影。显卡不可用或盒子没有对应的完整壁纸时自动使用 CPU。关闭液态玻璃或 GPU 加速会释放显卡资源。

## 更新与退出

右键托盘图标，选择「退出 WinBox」后替换程序。布局与设置保存在 `%LOCALAPPDATA%\WinBox\boxes.json`。如果移动了程序位置，请在新位置重新设置开机启动。

## 从源码构建

在 Windows 上安装 .NET 10 SDK，在仓库根目录运行以下命令。

```powershell
dotnet build WinBox.csproj -c Release
dotnet run --project tests/Regression.csproj -c Release
```

在支持 Direct3D 11 的显卡上运行 `dotnet run --project tests/Regression.csproj -c Release -- --gpu`，可对比 CPU 和 GPU 的玻璃画面与拖动耗时。

使用 `--drag` 检查拖动时的画面同步、跨屏缩放和字体颜色，使用 `--motion` 测量从计算位置到提交窗口画面的耗时，并检查吸附和松手位置。两项测试会移动临时窗口，保留现有桌面布局。

使用 `--displays` 模拟单屏和双屏切换，检查盒子是否越界、重叠，以及切回原配置后能否恢复位置。连接多台显示器时还会用临时窗口核对实际位置和缩放比例。

使用 `--interactions` 检查查找、导航、快捷键、菜单、表单和工具栏自适应。后接已有目录的绝对路径可保存原生窗口截图。使用 `--bench` 测量临时文件夹中的加载、刷新与绘制耗时。

生成自包含的 Windows x64 单文件版。

```powershell
dotnet publish WinBox.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -o obj/release-win-x64
```

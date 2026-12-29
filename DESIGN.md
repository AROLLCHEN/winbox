# WinBox 桌面交互

采用 Apple HIG 的内容层级和渐进显示原则，保留 Windows 文件操作、系统图标和快捷键。布局以 96 DPI 为基准，实际像素统一经 `Dpi.Px` 换算。

## 盒子

- `Style.Header` 为 52，`Style.Button` 为 32，工具栏距右侧 `Style.ToolbarInset` 为 12。标题与副标题从左侧 52 开始，长文本省略，悬停可查看完整路径。计数在空间不足时隐藏。
- 普通宽度只保留更多操作和折叠按钮。宽度达到 `Style.SearchWidth` 332 时增加查找，达到 `Style.ViewWidth` 424 时增加视图切换。所有宽度都能通过菜单和快捷键访问相同功能。
- 详细视图左右留白 12，`Style.ColumnBar` 为 30，`Style.Row` 为 32。按内容宽度显示大小、修改日期和类型，大小靠右。图标视图每列至少预留约 82，按可用宽度平分，行距 76 至 88。
- 标题 11 pt 加粗，副标题 8.25 pt，列标题 8.5 pt，正文 9 pt。使用 Microsoft YaHei UI、Segoe UI 与系统图标。字号随所在屏幕缩放。
- 拖动时保持整盒字色一致，释放后按背景亮度调整。透明度达到 60% 时增强字缘对比。选中用半透明灰色底和轮廓，拖入文件夹时强调目标。

## 菜单与表单

- `Style.Panel` 定义浅色和深色面板，`Style.Accent` 表示主操作和焦点，`Style.Destructive` 标记删除。更多菜单管理盒子，空白右键管理文件夹，文件右键管理选中项。
- `Style.MenuWidth` 为 196，`Style.MenuPad` 为 6，`Style.MenuRow` 为 39，`Style.SliderHeight` 为 58。菜单按可用工作区调整方向。新建和重命名共用 `BoxDialog`，支持 Enter 提交、Esc 取消。

## 渲染验收

使用 `--interactions` 查看 260、331/332/333、423/424/425、650 宽度的原生窗口。核对浅色和深色、长标题、查找、文件夹及文件右键、二级菜单与表单。常规回归覆盖 96 至 240 DPI，`--displays` 检查单屏和多屏布局。

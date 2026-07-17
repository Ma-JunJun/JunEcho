# 纯回声 (JunEcho)

Windows 桌面效率工具，基于 WinUI 3 + .NET 10 构建。

## 现有功能

### 脚本页面 (ScriptPage)

- 多脚本标题管理，支持新增、编辑、删除
- 树形聊天节点，无限层级嵌套
- 外部文本拖入自动创建聊天节点
- 树内拖放重排节点层级
- 右键菜单（编辑/新增/删除节点）
- 吸附模式下点击节点将随机叶子内容发送到目标窗口
- InfoBar 消息反馈 + ProgressRing 加载状态
- SQLite 持久化存储

### 表情页面 (EmojiPage)

- 分组管理：新建组、编辑标签、删除组（含递归清理）
- SemanticZoom 分组视图（缩略视图 / 详细视图）
- 从 Explorer 拖入导入图片（支持 jpg / png / gif / bmp / webp / svg）
- 跨组拖放移动表情项
- 拖出到外部应用（Explorer、聊天软件等）
- WebP 格式自动转换（静图 -> PNG，动图 -> GIF）
- 懒加载缓存压缩（ImageSharp 异步转 JPG 缩略图）
- 吸附模式下发送表情到目标窗口（剪贴板备份 / 模拟粘贴 / 自动恢复）
- 右键 Flyout 菜单（组操作 / 单项标签编辑 / 删除）
- 悬浮预览（Tags 文本 + 原图大图）

### 其他页面

- **File 页面**: 文件浏览
- **Photo 页面**: 图片管理
- **Video 页面**: 视频管理
- **Translate 页面**: 翻译功能

> File / Photo / Video / Translate 当前为占位状态，功能开发中。

### 窗口吸附

- 监听输入焦点 -> 自动吸附到目标窗口边缘
- 跟踪目标窗口移动 / 缩放 / 最大化 / 最小化 / 关闭事件
- 支持白名单 / 黑名单进程过滤
- 吸附模式下将窗口隐藏/显示与目标窗口联动
- 可配置吸附宽度与开关

## 技术栈

- WinUI 3 + Windows App SDK（.NET 10）
- CommunityToolkit.Mvvm（源码生成 MVVM）
- SQLite (Microsoft.Data.Sqlite) WAL 模式
- SixLabors.ImageSharp（图片压缩 / WebP 转换）
- Microsoft.Extensions.DependencyInjection
- H.NotifyIcon（系统托盘）
- WinUIEx（窗口管理增强）
- MVVM 架构

## 架构设计

`

JunEcho/              <- 主程序 (Views + ViewModels + Services)

  Views/              <- XAML 页面 & 样式资源

  ViewModel/          <- CommunityToolkit.Mvvm 源码生成 VM

  Services/           <- 接口 + 实现

    IWindowAdsorptionService / WindowAdsorptionService

    INavigationService / NavigationService

    IScriptService / ScriptService

    IEmojiService / EmojiService

    IAdsorptionSettings / AdsorptionSettings

    IDispatcherService / DispatcherService

  Model/

    Entities/         <- ResultMessage, AdsorptionTargetInfo

    Utility/          <- ClipboardSender（剪贴板发送 / 恢复）

  Converters/         <- 数据转换器（Bitmap / StringToBool / ObjectToBool）

CommonModel/          <- 共享实体 / 枚举 / 导航模型

  Common/             <- Enums, AppDataPaths, Messages, Tokens

  Entities/           <- EmojiItem, EmojiItemGroup, User, NavigationItem

  Utility/            <- ImageExtensions (ImageSharp), DebounceTimer

SqlClient/            <- SQLite 数据访问层 (SqliteHelper CRUD)

Win32Library/         <- Win32 P/Invoke 封装

  Window/             <- WindowHelper (SendText / SendKey / GetWindowRECT)

  WindowTools/        <- InputWindowWatcher, WindowRectWatcher

PageModel/            <- 页面级模型 & NavigationDataTemplateSelector

Test/                 <- 测试项目

`

## 关键模块

| 模块 | 说明 |
| --- | --- |
| WindowAdsorptionService | 单例吸附服务，InputWindowWatcher + WindowRectWatcher 双监听器 |
| ClipboardSender | 剪贴板发送工具：备份原内容 -> 写文件 -> 模拟粘贴 -> 自动恢复 |
| SqliteHelper | SQLite CRUD，WAL 模式，SemaphoreSlim 异步锁 |
| ImageExtensions | ImageSharp 扩展：WebP 转换、格式检测、异步压缩为 JPG 缩略图 |
| AppDataPaths | 集中路径管理：%LocalAppData%/JunEcho/{DB,Emoji,Files,Videos,Photos} |
| ResultMessage | 统一消息模型，驱动 InfoBar 显示 |

## 未来计划

- [ ] File / Photo / Video / Translate 页面完善
- [ ] 脚本搜索与过滤
- [ ] 聊天节点批量导入/导出
- [ ] 富文本聊天内容支持
- [ ] 深色模式
- [ ] 多语言支持
- [ ] 云端同步
- [ ] 插件系统


注：本软件大部分需要拖拽来进行添加。如果您无法启用拖拽功能，请访问：https://zhuanlan.zhihu.com/p/1954947216935481346查看最新教程。

# PC 软件使用时长统计（C# WinForms）

Windows 桌面计时工具：每秒采样当前前台窗口进程，统计今日各软件使用时长。

## 已实现功能

- 托盘模式
- 最小化到托盘，关闭窗口默认也隐藏到托盘
- 托盘右键菜单：开始/暂停、今日统计、打开主界面、退出
- 可选托盘提示：当前前台进程 + 今日累计

- 开机自启 + 静默启动
- 支持写入当前用户启动项（注册表 `HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run`）
- 支持 `--silent` 启动参数，后台启动不弹主界面

- 空闲检测（防挂机误计时）
- 可设置空闲阈值（分钟）
- 空闲时可选：不计时 / 计入 `__IDLE__` 分类
- 恢复使用后自动继续统计

- 排除/白名单管理
- 排除列表：进程名、可执行文件路径
- 白名单模式：仅统计白名单进程
- 一键导入系统噪音进程排除项

- 数据持久化
- 每 10 秒自动保存 + 退出时保存
- 每日文件，按月归档

## 运行环境

- Windows 10/11
- .NET 8 SDK（开发构建）或 .NET 8 Runtime（仅运行）

## 构建与运行

```powershell
cd e:\计时器
dotnet restore
dotnet run
```

静默启动（不显示主窗口）：

```powershell
dotnet run -- --silent
```

## 生成安装包（EXE）

```powershell
cd e:\计时器
dotnet publish .\UsageTracker.csproj -c Release -o .\publish\portable --ignore-failed-sources
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-installer.ps1 -PublishDir .\publish\portable
```

安装包输出：

- `dist\UsageTracker-Setup.exe`

安装器特性：

- 单窗口安装向导界面（路径、选项、进度）
- 图形化选择安装目录
- 可选创建桌面快捷方式
- 可选安装完成后立即启动
- 自动注册卸载入口（应用和功能 + 开始菜单卸载快捷方式）
- 卸载入口支持独立 EXE
- 安装目录内提供 `UsageTracker.Uninstaller.exe`

联网后可生成自包含（无需预装 .NET Runtime）：

```powershell
dotnet publish .\UsageTracker.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o .\publish\win-x64-self
powershell -NoProfile -ExecutionPolicy Bypass -File .\build-installer.ps1 -PublishDir .\publish\win-x64-self
```

## 文件位置

- 设置文件：`<程序目录>\\PcUsageTracker\\settings.json`
- 统计文件：`<程序目录>\\PcUsageTracker\\data\\YYYY-MM\\usage-YYYY-MM-DD.json`

## 使用建议

- 首次运行后点击“设置”，开启你需要的：开机自启、静默启动、空闲策略、排除/白名单。
- 若托盘提示过长，系统会自动截断（Windows 限制）。

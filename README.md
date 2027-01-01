# TaskMgr

[![Latest Release](https://img.shields.io/github/v/release/yumiqiye/TaskMgr)](https://github.com/yumiqiye/TaskMgr/releases/latest) [![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**下载：**[GitHub Releases 最新版本](https://github.com/yumiqiye/TaskMgr/releases/latest)（下载 `TaskMgr.exe` 直接运行）

![TaskMgr 界面截图](docs/screenshot.png)

装逼模拟器：一个用来“晒配置 / 整活”的 Windows 11 任务管理器模拟器。

界面按 Windows 11 24H2 任务管理器复刻，包含进程、性能、应用历史记录、启动应用、用户、详细信息、服务和设置页面，但**完全不读取真实硬件**：CPU 型号、核心数、内存容量、显卡、磁盘、网卡、NPU 等规格全部由你手动填写，想写成什么高端配置就写成什么配置，专门用来装逼、截图、演示。

## 功能

- 高保真复刻 Windows 11 24H2 任务管理器性能页：CPU、运行内存、存储、显卡、网络、扩展设备（NPU 等）；GPU 详情页大显存/大共享内存数值保持统一大号字体，信息列按实际宽度自动右移避免重叠
- 新增 Windows 11 24H2 风格“进程”页（左侧导航第二项）：应用 / 后台进程 / Windows 进程分组、真实应用图标、资源列热力图、表头排序、展开应用子项、右键菜单、挂起 / 效率模式 / 结束任务 / 运行新任务；结束“服务主机: DCOM 服务器进程启动器”等核心进程时进入 Windows 11 24H2 风格的极简黑屏停止屏幕（`CRITICAL_PROCESS_DIED (0xEF)`，进度走到 100%，按 ESC 退出，不会真的关机），全部为假数据假交互，不触碰真实系统进程
- 补齐其余 Windows 11 24H2 页面并保持统一导航与命令栏：应用历史记录（打开应用）、启动应用（启用 / 禁用 / 属性）、用户（断开连接 / 管理用户账户、可展开当前用户应用）、详细信息（20 列完整进程数据、结束任务 / 重启任务、右键菜单）、服务（启动 / 停止 / 重启 / 打开服务 / 转到详细信息、状态与 PID 联动）；左下角齿轮打开设置页，可切换应用主题、默认起始页、实时更新速度与窗口 / 转储选项，支持重置设置
- 所有硬件规格手动填写，支持添加多个 CPU / 磁盘 / 显卡 / 网卡 / 扩展设备
- 每台设备都有独立的波动范围设置，动态曲线和数值按范围做平滑随机游走，看起来像真的在跑
- 数值项留空（例如剩余显存、可用内存、缓存、GPU 显存/共享内存范围）时按当前硬件参数自动计算合理默认值，并随参数联动
- 内置 120+ 硬件预设：处理器、运行内存、存储、显卡、网络、扩展设备，以及 21 套品牌机整机方案（含 RTX PRO 6000 工作站）、6 套服务器整机预设（Supermicro EPYC 9996 / 9686F、Dell EPYC 9965 / 9754、浪潮 EPYC 9755、联想 Xeon 6980P）和 7 套全家桶方案（ROG / 微星 MPG / 海盗船 iCUE / 拯救者 / 联力 O11D / ProArt 等）
- 服务器整机预设点击“配置”会弹出二级窗口，先选择内存容量（256 / 512 / 768 / 1024 / 4096 GB），再选择显卡数量（1 / 2 / 4 / 8 张 RTX PRO 6000 96 GB），确认后整套套用（独立 CPU、DDR5 ECC RDIMM、服务器系统/磁盘/25GbE 网卡与对应数量 GPU 页面）
- 添加硬件默认覆盖同类已有配件，支持追加新设备；支持按公司 / 系列筛选和跨类别全局搜索
- 支持保存 / 切换 / 删除多套配置方案；支持重命名、排序、设为启动默认、导入导出配置（JSON 文件 / 剪贴板）
- 场景负载模式：主窗口齿轮菜单（或标题栏右键）→“场景负载”，可一键切换 自定义 / 空闲 / 办公 / 游戏 / 渲染 / 满载 / 下载；按当前 CPU 核心与频率、内存总量、显存、SSD/HDD 类型、网卡速率自动生成整套设备范围，并用 12 秒平滑过渡，曲线与数值自然爬升或回落。场景选择随配置保存，重启后保持；手动修改任意波动范围会自动切回“自定义”
- 支持缩放与高 DPI 自适应（PerMonitorV2），窗口四边/四角全区域可拖动缩放、最大化自动切直角贴靠工作区；标题栏双击最大化/还原、拖动到屏幕顶部自动最大化、从最大化标题栏拖下还原并移动，记住上次窗口位置；支持托盘图标与开机自启开关
- 浅色 / 深色 / 跟随系统三种外观，在编辑窗口“系统”页、设置页或主窗口左下角齿轮菜单切换，即时生效并自动保存；跟随系统时实时响应系统浅色/深色切换（含主窗、编辑窗与 DWM 圆角/深色属性）
- 编辑窗口快捷键：`F2`、`Ctrl+Alt+M`、`Ctrl+Shift+M`；左下角齿轮打开设置页，主窗口右键可打开场景负载、外观与启动设置菜单，主窗口标题栏右键同菜单
- 自动记住编辑窗口上次关闭时停留的页面；主窗口自动记住上次页面（进程 / 性能 / 应用历史记录 / 启动应用 / 用户 / 详细信息 / 服务 / 设置）、上次选中的设备与 CPU 图表模式（总体利用率 / 逻辑处理器 / 内核时间 / 图形摘要视图），下次启动自动恢复，切换配置后设备不存在时安全回退到 CPU
- 不弹窗、不置顶、不抢焦点，启动后直接进入主窗口

## 使用提示

- 左下角齿轮打开**设置**页（主题 / 起始页 / 更新速度 / 窗口选项等）；齿轮或标题栏右键 → **场景负载**：快速切换整机负载氛围（自定义不改变当前范围）。
- `F2` / `Ctrl+Alt+M` / `Ctrl+Shift+M` 打开系统规格编辑器；左侧“添加硬件”可选择预设或手动添加，保存后点右下角“保存并应用”。
- 配置与窗口状态保存在 `%LOCALAPPDATA%\TaskMgrProfile`（`profile.json`、`settings.json`、`schemes.json`、`editor_section.txt`），删除该目录可恢复首次启动状态。

## 构建

需要 .NET 10 SDK（Windows）：

```powershell
dotnet build TaskMgr.csproj -c Release
dotnet publish TaskMgr.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist
```

## 目录说明

- `*.cs`：程序源码（WinForms 自绘界面）
- `TaskMgr.csproj` / `app.manifest` / `app.ico`：工程与清单、图标
- `Resources/`：内嵌图片资源
- `docs/screenshot.png`：README 界面截图
- 生成物 `bin/`、`obj/`、`dist/` 不入库

## 版权与许可

本项目基于 [MIT License](LICENSE) 开源。

Copyright (c) 2026 yumiqiye

本项目仅用于学习、整活与界面演示，与 Microsoft 无关；Windows、Windows 11、任务管理器等名称/图标为 Microsoft 的商标或作品，相关权利归其所有。
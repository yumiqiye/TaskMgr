# TaskMgr

装逼模拟器：一个用来“晒配置 / 整活”的 Windows 11 任务管理器性能页模拟器。

界面按 Windows 11 24H2 任务管理器“性能”页复刻，但**完全不读取真实硬件**：CPU 型号、核心数、内存容量、显卡、磁盘、网卡、NPU 等规格全部由你手动填写，想写成什么高端配置就写成什么配置，专门用来装逼、截图、演示。

## 功能

- 高保真复刻 Windows 11 24H2 任务管理器性能页：CPU、运行内存、存储、显卡、网络、扩展设备（NPU 等）
- 所有硬件规格手动填写，支持添加多个 CPU / 磁盘 / 显卡 / 网卡 / 扩展设备
- 每台设备都有独立的波动范围设置，动态曲线和数值按范围做平滑随机游走，看起来像真的在跑
- 内置硬件预设库：处理器、运行内存、存储、显卡、网络、扩展设备，以及 17 套品牌机整机方案（含 RTX PRO 6000 工作站）
- 添加硬件默认覆盖同类已有配件，支持追加新设备；支持按公司 / 系列筛选和跨类别全局搜索
- 支持保存 / 切换 / 删除多套配置方案
- 编辑窗口快捷键：`F2`、`Ctrl+Alt+M`、`Ctrl+Shift+M`
- 自动记住编辑窗口上次关闭时停留的页面
- 不弹窗、不置顶、不抢焦点；离屏截图自检：`TaskMgr.exe --shots=<输出目录>`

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
- 生成物 `bin/`、`obj/`、`dist/` 不入库

## 版权与许可

本项目基于 [MIT License](LICENSE) 开源。

Copyright (c) 2026 yumiqiye

本项目仅用于学习、整活与界面演示，与 Microsoft 无关；Windows、Windows 11、任务管理器等名称/图标为 Microsoft 的商标或作品，相关权利归其所有。
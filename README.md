# TaskMgr

仿 Windows 11 任务管理器“性能”页的 C# WinForms 桌面程序（仅做性能页，不读取真实硬件，不弹窗、不置顶）。

## 功能

- 高保真复刻 Windows 11 24H2 任务管理器性能页：CPU、内存、磁盘、GPU、网络与扩展设备（NPU 等）
- 所有硬件规格手动填写，支持多个 CPU / 磁盘 / 显卡 / 网卡 / 扩展设备
- 动态曲线与数值按各设备自己的波动范围做平滑随机游走
- 编辑窗口快捷键：`F2`、`Ctrl+Alt+M`、`Ctrl+Shift+M`
- 记住编辑窗口上次关闭时停留的页面
- 离屏截图自检：`TaskMgr.exe --shots=<输出目录>`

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

## 版权

Copyright © 2026 yumiqiye. All rights reserved.

本项目仅用于学习与界面演示，与 Microsoft 无关；Windows、Windows 11、任务管理器等名称/图标为 Microsoft 的商标或作品，相关权利归其所有。
# AppLauncher 应用库

Windows 桌面快捷方式和文件收纳工具，支持拖入移出、分类、命名分组，以及收回应用更新后重新创建的重复快捷方式。

![分类内分组示例](docs/groups.png)

从桌面拖入会移动原文件，向外拖动时按 Ctrl 可复制。重复快捷方式自动收回可在设置中开启。

## 构建

在装有 .NET Framework 4.8 的 Windows 上，从项目目录运行以下 PowerShell 命令。

```powershell
.\build.ps1
```

构建后运行 AppLibrary.exe。详细操作见[使用说明](使用说明.md)。

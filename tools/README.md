# 工具脚本

- env.ps1：在当前 PowerShell 会话配置本地工具链（请用点源加载：. .\tools\env.ps1）。优先使用已有的 GODOT_EXE / DOTNET_ROOT / NUGET_PACKAGES，未设置时自动查找本机 Godot 4.8 .NET 与缓存路径；只影响当前进程。
- verify.ps1：依次执行核心测试、构建游戏工程与 Godot headless 冒烟测试；全部通过输出 VERIFY OK。支持 -SkipTests。
- export.ps1：导出 Windows x64 Release 包到 export/builds/win-x64/，并把运行时数据文件复制到导出目录旁；需要 Godot 4.8 .NET 导出模板。
- probe/：命令行探针工程 BastionDuel.Probe.csproj，用于批量对局矩阵与统计输出。

## 常用命令

~~~powershell
. .\tools\env.ps1
.\tools\verify.ps1
.\tools\verify.ps1 -SkipTests
.\tools\export.ps1
dotnet run --project .\tools\probe\BastionDuel.Probe.csproj -c Release
~~~

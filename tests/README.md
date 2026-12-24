# 测试说明

tests/BastionCore.Tests 使用 xUnit 对 BastionCore（纯 .NET 战斗模拟核心）进行回归测试，覆盖数据加载与 schema 校验、六族预设与覆盖层、伤害矩阵、护甲公式、建筑放置与升级、经济与 AI 决策、技能与道具、核战模式与财宝箱、机械机制、獸人技能机制、北方功能建筑与技能、精靈技能与功能建筑、科技节奏 AI 等内容。

## 运行

~~~powershell
. .\tools\env.ps1
dotnet test .\tests\BastionCore.Tests\BastionCore.Tests.csproj --nologo -v minimal
~~~

测试会从仓库 data/ 目录加载数据（通过 TestData.cs 自动定位），并在临时目录中复制数据用于构造变体用例，不会修改仓库内的数据文件。

## 约定

- 新增或修改核心规则时，请在 tests/BastionCore.Tests 中添加对应的回归测试。
- 测试项目同时链接 src/CastleGame/PerfAnalyzer.cs 与 tools/probe/MatrixCatalog.cs 以覆盖纯逻辑辅助代码。

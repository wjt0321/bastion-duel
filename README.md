# BastionDuel · 堡垒对决

BastionDuel（堡垒对决）是一款原创的 1v1 单路中央战线城堡对线策略游戏：玩家与 AI 各自经营人族或夜精靈的经济线，沿中央战线持续出兵，摧毁敌方主堡获胜。

项目使用 Godot 4.8（.NET / C#）作为表现层，核心战斗模拟位于独立的纯 .NET 类库 BastionCore，以 25 Hz 固定步长确定性运行，不依赖 Godot。

## 玩法概览

- 对局：1 人 vs AI，所有单位沿单路中央战线出兵、索敌并攻击敌方主堡；摧毁敌方主堡即获胜。主菜单可分别选择我方 / 敌方种族（人族、夜精靈），默认人族镜像。
- 内容：人族 17 项建筑/升级、夜精靈 13 项建筑/升级，两族各 13 个产兵单位、4 座功能建筑；战场逻辑宽 2880，上下两张己方建造区共 15 个自由布防槽位（上半区 9 槽、下半区 6 槽）；主堡 5,000 HP，开局 10 秒保护。
- 经济：开局 500 金 / 125 木，基础每 5 秒 +5 金；建筑计入每 5 秒收入并在完工时返木；收入按 25 金逐档加税；中央战线（x 1440 ± 700）由一方地面单位独占时，该方下一次收入 +5%。
- 出兵节奏：7 座基础产兵建筑每 10 秒出兵，6 座升级产兵建筑周期 16–28 秒；新兵出生后 1.5 秒内停在出生点并显示蓝色保护光环（不可选中、免伤且不行动）；同时在场单位上限 16，达到上限时冻结出兵计时；单位互伤武器伤害 ×0.6。
- 远程攻城：远程与攻城单位推进到自身武器最大射程后停下攻击敌方主堡；最小射程单位过近时只退到最小射程边缘。
- 功能建筑：守护塔（多目标攻击）、加速号角（攻速光环）、远程火炮（越线炮击主堡）、英雄神殿（概率复制新兵）。
- 升级：资源足够且来源建筑已建成即可直接升级，无需先关闭自动出兵；升级取消当前出兵读条，已在场单位保留；新建与升级完工后，首兵均要训练完整周期。
- 道具商店：人族 16 项（含财宝箱 h012），夜精靈 15 项（不含人族专属财宝箱）；含治疗卷轴、闪电球、神奇法珠、双倍/四倍攻击、攻击战鼓、加速号角、法力恢复符文、血月之心、修理之歌、爆破法杖合成链（I001/I002/I00H）、地雷、RS-魔法、核弹发射器。卷轴选中友军后扣费；法杖和修理之歌在己方半场选点，合成品在最后确认的位置生效；闪电球与法珠首次购买后可免费再用。
- 模式：主菜单可切换科技模式（tec1–3 逐级研究）与核战模式（解锁 I00B 核弹发射器）；另有显示设置与图鉴占位页。
- 界面：底部升级链底栏按建筑家族分三行排列（3+ 节点家族、2 节点家族、独立建筑），带罗马数字等级徽标、分支 A/B 与 → 连接符；悬浮 HUD 显示造价、收入、兵种属性、技能与不可下单原因；顶部 HUD 显示双方人口存活/上限，满员时资源行与收入行高亮并提示“人口已满，出兵计时暂停”，场上产兵建筑卡同步显示“满员暂停”；道具商店可购买项亮蓝、不可购买项灰显并显示资源差额；玩法说明为 6 张速查卡；图鉴当前为占位页。
- 画面：全部界面与战斗表现采用程序化绘制，无需外置贴图、模型或音频资源。

## 操作

| 操作 | 说明 |
| --- | --- |
| 1–9 / 0 / F1–F7 | 人族：选择对应建筑或升级（夜精靈为 1–9 / 0 / F1–F3） |
| 鼠标左键 | 在己方建造区落点；选择升级来源；点击建筑切换自动出兵；商店选点确认 |
| 鼠标悬停 | 查看建筑格/工具格的悬浮 HUD 详情 |
| 拖动已建建筑 | 在己方建造区内改位（所有建筑共用中央战线） |
| 鼠标右键 / Esc | 取消当前选点或返回 |
| 空格 | 暂停 / 继续 |
| R | 重新开始 |
| T | 科技模式下推进科技研究 |
| 主菜单 | 选择我方/敌方种族、科技模式、核战模式、图鉴（占位）、玩法说明、显示设置、退出 |

## 快速开始

环境要求：Windows x64、.NET 10 SDK、Godot 4.8 .NET（mono）版。

~~~powershell
. .\tools\env.ps1          # 配置当前会话的 GODOT_EXE / DOTNET_ROOT / NUGET_PACKAGES
dotnet build .\BastionDuel.csproj
& $env:GODOT_EXE --path .
~~~

常规启动进入主菜单；headless 冒烟测试可使用：

~~~powershell
& $env:GODOT_EXE --headless --path . --quit-after 10 -- --smoke
~~~

## 验证

~~~powershell
.\tools\verify.ps1
~~~

verify.ps1 依次执行：

1. dotnet test tests/BastionCore.Tests/BastionCore.Tests.csproj（xUnit 核心规则与模拟回归）
2. dotnet build BastionDuel.csproj
3. Godot headless smoke（默认人族，以及夜精靈 vs 人族、人族 vs 夜精靈、夜精靈 vs 夜精靈三组种族组合；检查 [BastionDuel] bootstrap ok、ticks=25 siege_fort=1.60、[BastionDuel] slice loaded，并排除 SCRIPT ERROR）

全部通过后输出 VERIFY OK。可用 -SkipTests 跳过测试步骤。

## 工程结构

~~~text
BastionDuel.csproj            Godot C# 游戏工程（BastionDuel）
BastionDuel.sln               解决方案，包含核心库、测试与游戏工程
project.godot                 Godot 项目配置（主场景 src/CastleGame/main.tscn）
src/BastionCore/              纯 .NET 战斗模拟核心（数据加载、规则、模拟、AI）
src/CastleGame/               Godot 表现层与界面（主菜单、战斗视图、HUD、商店等）
tests/BastionCore.Tests/      xUnit 回归测试
tools/                        环境脚本、验证脚本、导出脚本与命令行探针
data/                         游戏数据 JSON（技能/建筑/单位/道具/科技/伤害矩阵/预设）
assets/                       资源说明（当前无外置资源）
~~~

## 数据

data/ 目录下为游戏数据：abilities.json、buildings.json、units.json、items.json、races.json、technologies.json、damage_matrix.json、human_production.json、nightelf_production.json 与 m1/human_mirror.json。所有 schema 使用 bastionduel.* 命名空间。详见 data/README.md。

## 构建发布包

~~~powershell
. .\tools\env.ps1
.\tools\export.ps1
~~~

需要本机已安装 Godot 4.8 .NET 导出模板（4.8.stable.mono）。输出目录为 export/builds/win-x64/，运行时数据文件会复制到可执行文件旁的 data/ 目录。

## 当前阶段与限制

- 已实现人族与夜精靈两族的 1v1 对抗 AI；其他种族、多人联机、存档与音频尚未实现。
- 图鉴为占位页，完整建筑/兵种/道具/机制资料后续接入。
- 战斗画面为几何图形与程序化特效，不含外置美术资源。
- 道具与部分机制采用本作统一的简化口径，具体数值与规则以游戏内悬浮 HUD、玩法说明和数据文件为准。

# 数据说明

本目录是 BastionDuel 的全部运行时游戏数据，JSON 编码为 UTF-8，schema 字段统一使用 bastionduel.* 命名。

| 文件 | 内容 | schema |
| --- | --- | --- |
| abilities.json | 技能定义与参数 | bastionduel.canonical.abilities.v2 |
| buildings.json | 建筑定义 | bastionduel.canonical.buildings.v1 |
| units.json | 单位定义（含武器、护甲与战斗属性） | bastionduel.canonical.units.v2 |
| items.json | 道具定义 | bastionduel.canonical.items.v1 |
| races.json | 种族定义 | bastionduel.canonical.races.v1 |
| technologies.json | 科技定义 | bastionduel.canonical.technologies.v1 |
| damage_matrix.json | 攻击类型 × 护甲类型伤害矩阵 | bastionduel.canonical.damage_matrix.v1 |
| human_production.json | 正式生产人族预设（17 项建筑/升级、13 个产兵单位、15 个建筑位等） | bastionduel.production.human.v1 |
| nightelf_production.json | 正式生产夜精靈预设（13 项建筑/升级、13 个产兵单位、共享科技链与 scripted_casts 等） | bastionduel.production.race.v1 |
| mech_production.json | 正式生产機械预设（17 项建筑/升级：13 条产兵线 + 4 座功能建筑、13 个产兵单位、专属商店与 mechanical_rules） | bastionduel.production.race.v1 |
| orc_production.json | 正式生产獸人预设（13 项建筑/升级、13 个产兵单位、狂暴/妖术/结界等技能规则与 scripted_casts） | bastionduel.production.race.v1 |
| north_production.json | 正式生产北方预设（19 项建筑/升级：15 条产兵线 + 4 座功能建筑、15 个产兵单位、north_rules 与技能规则） | bastionduel.production.race.v1 |
| elf_production.json | 正式生产精靈预设（16 项建筑/升级：13 条产兵线 + 3 座功能建筑、13 个产兵单位、elf_rules 与技能规则） | bastionduel.production.race.v1 |
| naga_production.json | 正式生产納迦预设（16 项建筑/升级：13 条产兵线 + 3 座功能建筑、naga_rules） | bastionduel.production.race.v1 |
| chaos_production.json | 正式生产混亂预设（16 项建筑/升级：13 条产兵线 + 3 座功能建筑、chaos_rules） | bastionduel.production.race.v1 |
| undead_production.json | 正式生产不死预设（16 项建筑/升级：13 条产兵线 + 3 座功能建筑、undead_rules） | bastionduel.production.race.v1 |
| fallen_production.json | 正式生产墮落预设（16 项建筑/升级：13 条产兵线 + 3 座功能建筑、fallen_rules） | bastionduel.production.race.v1 |
| m1/human_mirror.json | 人类镜像 MVP 预设（历史兼容切片） | bastionduel.mvp.human.v2 |

说明：

- 伤害矩阵与技能/单位/建筑/道具数据由核心库直接加载；修改 schema 或字段前请同步检查 src/BastionCore 与 tests/BastionCore.Tests。
- human_production.json 及其余九份 *_production.json 为默认正式生产预设（人類 / 夜精靈 / 機械 / 獸人 / 北方 / 精靈 / 納迦 / 混亂 / 不死 / 墮落十族），共享 15 个建筑位、主堡与科技链；m1/human_mirror.json 保留给历史回归测试使用。
- 十族数值平衡可通过 production_rules（combat_tuning、gate_wave、technology.chain、spawn_interval_seconds_by_building_id 等）与顶层 building_overrides / unit_overrides 调整；生成的数据 JSON 保持导入结果。
- 预设顶层可选 tech_mode_overrides（building_overrides / spawn_interval_seconds_by_building_id），仅在科技限制开启时叠加到该族数据切片；关闭时完全不生效。
- 夜精靈建筑 h028（暗影庭園）、北方 h021、h02G、h03O 与精靈 h00X、h02D、h059 在 buildings.json 中标记为传说建筑（is_p_flagged=true），用于食物占用判定。
- 运行测试与游戏时请保持本目录文件完整，不要删除 m1/human_mirror.json。

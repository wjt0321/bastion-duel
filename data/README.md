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
| m1/human_mirror.json | 人类镜像 MVP 预设（历史兼容切片） | bastionduel.mvp.human.v2 |

说明：

- 伤害矩阵与技能/单位/建筑/道具数据由核心库直接加载；修改 schema 或字段前请同步检查 src/BastionCore 与 tests/BastionCore.Tests。
- human_production.json 与 nightelf_production.json 为默认正式生产预设，两族共享 15 个建筑位、主堡与科技链；m1/human_mirror.json 保留给历史回归测试使用。
- 夜精靈建筑 h028（暗影庭園）在 buildings.json 中标记为传说建筑（is_p_flagged=true），用于食物占用判定。
- 运行测试与游戏时请保持本目录文件完整，不要删除 m1/human_mirror.json。

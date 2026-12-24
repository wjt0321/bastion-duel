# assets/

本目录存放本项目的原创美术资源与字体、音频资源（如有）。

## `pixel/`：HD 像素美术与 UI 图标

- 全部由本项目通过 AI 文生图配合 3D 参考姿态自产制作，不含任何第三方游戏的美术素材。
- `units/`：26 个兵种各 4 帧行走与 4 帧攻击序列（96×96 RGBA，透明底）。
- `buildings/`：33 个卡片与战场建筑贴图（128×128 RGBA）；`castles/`：双方主堡（256×256 RGBA）。
- `icons/`：功能建筑徽章；`ui_icons/`：主菜单、六族徽章、显示设置与暂停菜单像素图标（64×64 RGBA）。
- `backgrounds/lane_bright.png`：明亮黄绿草地与土路跑道背景（1920×1080）。
- `manifest.json`：资产索引（画布尺寸、脚底锚点与相对路径）。
- 游戏默认从 `res://assets/pixel` 加载；窗口/开发参数 `--pixel-art=off` 可切回程序化绘制，`--card-hud=compact` 或 `--card-hud=off` 可切换底栏样式。

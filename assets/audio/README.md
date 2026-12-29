# 音频资产目录（assets/audio）

本目录包含 4 首无缝循环史诗奇幻管弦 BGM（`Menu` / `March` / `Battle` / `Endgame`，44.1 kHz 立体声 OGG Vorbis）与 16 类共 38 个变体音效（44.1 kHz 16-bit PCM WAV，其中 `Victory` / `Defeat` 为立体声管弦短曲，其余为单声道）。

- **生产与质检口径**：全部音频由本地离线 AI 音频模型（ACE-Step 1.5 + Stable Audio 3 Small SFX）生成，经逐轨听感试听把关、等功率 4 秒无缝循环交叉淡化、起始静音精确裁切与响度归一（BGM RMS 约 -16 dBFS / 峰值 ≤ -1.5 dBFS，SFX 峰值 -1 dBFS，UI 点击 -6 dBFS）。
- **版权许可**：`CC0-1.0`，零第三方采样，逐文件 SHA-256 与电平指标登记于 `SOURCES.json`。
- **导入约定**：Godot 导出版与源码运行均通过 `ResourceLoader` 加载导入资源（`FileAccess` 读取源文件字节仅作未导入兜底），WAV `.import` 统一保持无损 PCM（`compress/mode=0`、`edit/normalize=false`、`force/8_bit=false`、`force/mono=false`）。

# 音频资产（原创程序化合成）

本目录的全部音频均为程序化合成后一次性烘焙生成，**不要手工编辑或替换任何文件**。

- 全部采样由 numpy 合成：无第三方采样、无下载素材、无既有旋律；许可 CC0-1.0（见 `SOURCES.json`）。
- BGM：44.1 kHz 立体声 OGG（libvorbis q5），整轨按环绕折叠渲染，首尾无缝循环；
  解码采样数与渲染长度严格相等（menu 3,024,000；battle / endgame 2,688,000）。
- SFX：44.1 kHz 16-bit WAV，16 个 cue 共 38 个变体；Victory / Defeat 立体声，其余单声道。
- 电平：BGM RMS −16 dBFS（±1.5）、峰值 ≤ −1.5 dBFS；SFX 峰值 −1 dBFS（UiClick −6 dBFS）。
- `manifest.json` 供 `src/CastleGame/AudioEngine.cs` 读取（cue 参数 + 文件列表）。
- 引擎加载：优先 `ResourceLoader`（导出版会把已导入的源文件重映射为导入资源，**源文件字节不会进包**），
  只有未导入的源码树才回退到 `FileAccess` 读取源文件字节。因此 **WAV 的 Godot 导入参数必须保持
  `compress/mode=0`（无损 PCM）与 `edit/normalize=false`**，否则导出版的音效会被 QOA 压缩或改电平。
- 质量口径：只做数值质检（采样数、峰值、RMS、直流、循环接缝、哈希一致性），**未经人耳试听**。

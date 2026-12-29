# GameChatTranslator — 游戏聊天翻译姬 (｡•̀ᴗ-)✧

极致轻量化、零第三方 NuGet 依赖的 C# (.NET 8 WPF) 游戏内交流翻译工具，专为 **守望先锋 2 等跨服联机游戏（韩语 / 英语）** 设计。

采用 **「按键触发 → 本地离线 OCR → 智能极速免费路由 → 像素级淡白失焦原位覆盖」** 方案，平时 0% 后台轮询占用，完全不读取游戏内存、不注入 DLL。

## 核心特性

- **像素级等大原位覆盖**：严格锁定 `Windows.Media.Ocr` 返回的每行原文包围盒 (`PixelBounds`)，叠加真实屏幕裁剪的高斯失焦模糊 + 淡白柔光磨砂遮罩，译文框内等比自适应缩放，绝不遮挡邻行或其他界面。
- **韩语 + 英语专项优化**：
  - 内置常见韩/英游戏黑话与缩写 **0ms 本地秒翻缓存**（如 `gg`、`nt`、`tank diff`、`ㄱㅅ`、`ㅈㅅ`、`ㄴㅇㅅ`、`탱차이`、`힐좀`、`모이세요` 等）。
  - 自动跳过纯中文消息及游戏系统提示（加入/离开游戏、切换英雄、语音频道提示等）。
  - 支持整行翻译（包含韩文/英文玩家 ID）。
- **智能极速免费路由（`SmartFree`）**：
  - 英文优先走 **网易有道**（实测 ~70–160ms，国内直连极快）。
  - 韩文 / 日文 / 俄文 / 中外混排直走 **GoogleClient5**（无 `429` 限流，质量优秀）。
  - 异常自动兜底 **MyMemory**；亦支持切换为可选的 **OpenAI 兼容 API**（如 DeepSeek）。
- **多机型分辨率自适应**：聊天区域按屏幕归一化比例（`0.0 ~ 1.0`）存储，自动换算真实物理像素，适配 1080p / 2K / 4K 及不同 DPI 缩放。
- **B 站风圆角卡片 UI**：粉蓝渐变头图 + 颜文字状态反馈，干净直观。

## 全局快捷键

| 快捷键 | 功能 |
| :--- | :--- |
| `F8` | 拖拽框选自定义游戏聊天区域（按屏幕比例保存） |
| `F9` | 立即读屏识别并在原位覆盖译文（默认 6 秒后自动隐藏） |
| `F10` | 立即隐藏译文覆盖 |

## 使用方法

1. 将游戏显示模式设置为 **无边框窗口化（Borderless Windowed）**。
2. 如需识别韩语 / 英语，请在 **Windows 设置 → 时间和语言 → 语言和区域** 中添加对应语言包并勾选 **光学字符识别 (OCR)** 组件。
3. 运行 `GameChatTranslator.exe`，在主界面选择预设（默认已内置 **守望先锋 2 左侧聊天框**）、OCR 语种和翻译引擎（默认 `SmartFree`）。
4. 游戏中看到韩语或英语消息时，按 **`F9`** 即可在原文原位覆盖淡白失焦译文。

## 从源码构建

环境要求：Windows 10/11、[.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
dotnet build -c Release
```

发布独立单文件版本（无需目标电脑预装 .NET Runtime）：

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## 反作弊安全说明

本工具不与游戏进程进行任何交互：
1. **截图**：通过 Win32 `BitBlt` 从桌面缓冲区复制指定区域的像素（原理同 OBS 屏幕采集）。
2. **OCR**：调用 Windows 系统原生 `Windows.Media.Ocr` 纯离线识别。
3. **悬浮窗**：WPF 置顶透明窗口 + `WS_EX_TRANSPARENT` 鼠标穿透，不拦截游戏输入、不抢焦点。

## 开源许可

本项目采用 [MIT License](LICENSE) 开源。参考并致敬了 [hzh1117/OWgametrans](https://github.com/hzh1117/OWgametrans)、[ramjke/Translumo](https://github.com/ramjke/Translumo) 等优秀开源项目的思路。

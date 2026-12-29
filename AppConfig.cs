using System.IO;
using System.Text.Json;
using System.Windows;

namespace GameChatTranslator;

/// <summary>
/// 归一化百分比坐标（0.0 ~ 1.0），自动适配 1080p / 2K / 4K / 带鱼屏 / 不同 DPI 缩放机型
/// </summary>
public sealed class CaptureRegionConfig
{
    public double RatioX { get; set; } = 0.01;
    public double RatioY { get; set; } = 0.40;
    public double RatioWidth { get; set; } = 0.22;
    public double RatioHeight { get; set; } = 0.22;

    public Int32Rect ToPixelRect(int screenWidth, int screenHeight)
    {
        int x = Math.Clamp((int)Math.Round(RatioX * screenWidth), 0, Math.Max(0, screenWidth - 1));
        int y = Math.Clamp((int)Math.Round(RatioY * screenHeight), 0, Math.Max(0, screenHeight - 1));
        int w = Math.Clamp((int)Math.Round(RatioWidth * screenWidth), 10, screenWidth - x);
        int h = Math.Clamp((int)Math.Round(RatioHeight * screenHeight), 10, screenHeight - y);
        return new Int32Rect(x, y, w, h);
    }

    public static CaptureRegionConfig FromPixelRect(Int32Rect rect, int screenWidth, int screenHeight)
    {
        if (screenWidth <= 0 || screenHeight <= 0)
            return new CaptureRegionConfig();

        return new CaptureRegionConfig
        {
            RatioX = Math.Round(Math.Clamp((double)rect.X / screenWidth, 0, 1), 4),
            RatioY = Math.Round(Math.Clamp((double)rect.Y / screenHeight, 0, 1), 4),
            RatioWidth = Math.Round(Math.Clamp((double)rect.Width / screenWidth, 0.01, 1), 4),
            RatioHeight = Math.Round(Math.Clamp((double)rect.Height / screenHeight, 0.01, 1), 4)
        };
    }
}

public static class GamePresets
{
    public static readonly Dictionary<string, CaptureRegionConfig> All = new()
    {
        ["守望先锋 2 (左侧聊天框)"] = new() { RatioX = 0.01, RatioY = 0.40, RatioWidth = 0.22, RatioHeight = 0.22 },
        ["通用左下角 (CS / LOL / Apex)"] = new() { RatioX = 0.01, RatioY = 0.62, RatioWidth = 0.26, RatioHeight = 0.24 },
        ["自定义框选"] = new() { RatioX = 0.01, RatioY = 0.40, RatioWidth = 0.22, RatioHeight = 0.22 }
    };
}

public sealed class TranslationConfig
{
    /// <summary>
    /// 轻量翻译源（已移除 Ollama）：
    /// - "SmartFree" : 智能极速免费路由（英文走有道~70ms，韩/日/混排走 GoogleClient5，失败降级 MyMemory）
    /// - "Google"    : GoogleClient5（无 429，韩/日/英质量优秀）
    /// - "Youdao"    : 网易有道（极速，非英文自动回退 Google5）
    /// - "MyMemory"  : MyMemory 备用源
    /// - "OpenAI"    : 可选在线 API（DeepSeek / Gemini / OpenAI）
    /// </summary>
    public string Provider { get; set; } = "SmartFree";
    public string Endpoint { get; set; } = "https://api.deepseek.com/v1/chat/completions";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "deepseek-chat";
    public string SystemPrompt { get; set; } = "你是一个游戏玩家翻译助手。请将游戏聊天正文简洁准确地翻译成简体中文，保留游戏黑话的自然表达，只输出译文，不要解释。";
}

public sealed class AppConfig
{
    public string PresetName { get; set; } = "守望先锋 2 (左侧聊天框)";
    public string OcrLanguage { get; set; } = "en-US";
    public string TargetLanguage { get; set; } = "zh-CN";
    /// <summary>
    /// 覆盖译文显示多少秒后自动隐藏（0 表示一直显示，直到按 F10 隐藏）
    /// </summary>
    public int AutoHideSeconds { get; set; } = 6;
    /// <summary>
    /// 仅翻译冒号后的聊天正文（false 表示连同玩家 ID 一起整行翻译）
    /// </summary>
    public bool OnlyTranslateChatBody { get; set; } = false;
    /// <summary>
    /// 跳过已是中文的消息正文
    /// </summary>
    public bool SkipChineseLines { get; set; } = true;
    public CaptureRegionConfig CaptureRegion { get; set; } = new();
    public TranslationConfig Translation { get; set; } = new();

    private static string ConfigPath => Path.Combine(AppContext.BaseDirectory, "config.json");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                if (cfg != null)
                {
                    // 兼容旧配置：若曾设为 Ollama 则自动回退到 FreeWeb
                    if (string.Equals(cfg.Translation.Provider, "Ollama", StringComparison.OrdinalIgnoreCase))
                        cfg.Translation.Provider = "FreeWeb";
                    return cfg;
                }
            }
        }
        catch
        {
            // 使用默认配置
        }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigPath, json);
        }
        catch
        {
            // 忽略写入异常
        }
    }
}

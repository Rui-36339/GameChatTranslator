using System.Collections.Concurrent;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace GameChatTranslator;

public sealed class TranslatorService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };

    // 借鉴 OWgametrans：自动过滤游戏系统提示行，不浪费翻译请求
    private static readonly string[] SystemMessagePatterns =
    [
        "joined the game",
        "left the game",
        "switched to ",
        "entered voice channel",
        "left voice channel",
        "has been eliminated",
        "加入游戏",
        "离开游戏",
        "切换到了",
        "进入语音频道",
        "离开语音频道",
        "게임에 참여",
        "게임에서 나갔"
    ];

    // 韩语 + 英语常见游戏黑话 / 缩写秒翻本地缓存（0ms 零延迟）
    private readonly ConcurrentDictionary<string, string> _cache = new(StringComparer.OrdinalIgnoreCase)
    {
        // English OW / FPS slang
        ["gg"] = "打得好 / 结束",
        ["ggwp"] = "打得漂亮",
        ["gj"] = "干得漂亮",
        ["ty"] = "谢谢",
        ["thx"] = "谢了",
        ["np"] = "不客气 / 没事",
        ["glhf"] = "祝你好运玩得开心",
        ["wp"] = "打得好",
        ["afk"] = "暂时离开",
        ["brb"] = "马上回来",
        ["lfg"] = "求组队",
        ["ns"] = "好枪 / 漂亮",
        ["nt"] = "差点 / 打得不错",
        ["mb"] = "我的锅",
        ["sry"] = "抱歉",
        ["wait"] = "等一下",
        ["go"] = "走 / 上",
        ["group up"] = "集合",
        ["need healing"] = "需要治疗",
        ["push"] = "推进 / 压上去",
        ["back"] = "撤退 / 退回来",
        ["heal"] = "奶一下 / 治疗",
        ["rez"] = "复活",
        ["ult"] = "大招",
        ["c9"] = "忘踩点了 (C9)",
        ["tank diff"] = "坦克差距",
        ["dps diff"] = "输出差距",
        ["supp diff"] = "奶妈差距",
        ["heal diff"] = "奶量差距",
        ["carry"] = "带飞",
        // Korean OW / FPS slang
        ["안녕하세요"] = "你好",
        ["안녕"] = "你好",
        ["하이"] = "嗨 / 你好",
        ["ㅎㅇ"] = "嗨 / 你好",
        ["ㅂㅂ"] = "拜拜",
        ["ㄱㅅ"] = "谢谢 / 感谢",
        ["감사합니다"] = "非常感谢",
        ["감사"] = "谢谢",
        ["ㅈㅅ"] = "抱歉 / 我的锅",
        ["죄송합니다"] = "不好意思 / 抱歉",
        ["ㅈㅈ"] = "GG / 打得好",
        ["ㄴㅇㅅ"] = "漂亮 / Nice",
        ["나이스"] = "漂亮 / Nice",
        ["ㄲㅂ"] = "可惜了",
        ["힐"] = "治疗 / 奶一下",
        ["힐좀"] = "给点奶",
        ["궁"] = "大招",
        ["모이세요"] = "请集合",
        ["집결"] = "集合",
        ["뒤로"] = "撤退 / 往后",
        ["밀자"] = "推进 / 压上去",
        ["탱차이"] = "坦克差距",
        ["딜차이"] = "输出差距",
        ["힐차이"] = "奶妈差距",
        ["캐리"] = "带飞",
        ["수고하셨습니다"] = "大家辛苦了",
        ["수고"] = "辛苦了",
        ["잘하셨어요"] = "打得真好"
    };

    private readonly TranslationConfig _config;
    private readonly string _targetLang;

    public TranslatorService(TranslationConfig config, string targetLang = "zh-CN")
    {
        _config = config;
        _targetLang = targetLang;
    }

    public static (string Prefix, string Body) SplitChatLine(string line)
    {
        int idx = line.IndexOfAny([':', '：']);
        if (idx > 0 && idx < line.Length - 1)
            return (line[..(idx + 1)] + " ", line[(idx + 1)..].Trim());
        return ("", line.Trim());
    }

    public static bool IsNoise(string text)
    {
        string trimmed = text.Trim();
        return trimmed.Length < 2 || !trimmed.Any(char.IsLetter);
    }

    /// <summary>
    /// 识别并跳过游戏系统提示消息（如切换英雄、加入/离开房间等）
    /// </summary>
    public static bool IsSystemMessage(string text)
    {
        foreach (string pattern in SystemMessagePatterns)
        {
            if (text.Contains(pattern, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>
    /// 仅跳过纯中文（完全不含英/韩/日等外文字母）；含外文 ID 或外语词时整行翻译
    /// </summary>
    public static bool IsMostlyChinese(string text)
    {
        int cjk = 0;
        int otherLetters = 0;
        foreach (char c in text)
        {
            if (c is >= '\u4E00' and <= '\u9FFF')
                cjk++;
            else if (char.IsLetter(c))
                otherLetters++;
        }
        return cjk > 0 && otherLetters == 0;
    }

    public async Task<string> TranslateAsync(string text, CancellationToken ct = default)
    {
        string key = text.Trim();
        if (string.IsNullOrEmpty(key))
            return "";

        if (_cache.TryGetValue(key, out string? cached))
            return cached;

        string result = _config.Provider.ToLowerInvariant() switch
        {
            "google" => await TranslateGoogleClient5Async(key, ct),
            "youdao" => await TranslateYoudaoWithFallbackAsync(key, ct),
            "mymemory" => await TranslateMyMemoryAsync(key, ct),
            "openai" => await TranslateOpenAiAsync(key, ct),
            _ => await TranslateSmartFreeAsync(key, ct)
        };

        if (!string.IsNullOrWhiteSpace(result) && !result.StartsWith('['))
            _cache[key] = result;

        return result;
    }

    /// <summary>
    /// 智能极速免费路由（针对韩语 + 英语优化）：
    /// - 纯英文优先走有道（~70-160ms，国内直连极快且自然）
    /// - 韩/日/俄及混排（如 玩家ID + 中文）直走 GoogleClient5（无 429，韩/英混排质量最高）
    /// - 异常自动降级到 MyMemory
    /// </summary>
    private async Task<string> TranslateSmartFreeAsync(string text, CancellationToken ct)
    {
        string lang = DetectSimpleLanguage(text);
        if (lang == "en")
        {
            string? yd = await TryTranslateYoudaoAsync(text, ct);
            if (!string.IsNullOrWhiteSpace(yd))
                return yd;
        }

        string g5 = await TranslateGoogleClient5Async(text, ct);
        if (!g5.StartsWith('['))
            return g5;

        return await TranslateMyMemoryAsync(text, ct);
    }

    private async Task<string> TranslateYoudaoWithFallbackAsync(string text, CancellationToken ct)
    {
        string? yd = await TryTranslateYoudaoAsync(text, ct);
        return !string.IsNullOrWhiteSpace(yd) ? yd : await TranslateGoogleClient5Async(text, ct);
    }

    private async Task<string?> TryTranslateYoudaoAsync(string text, CancellationToken ct)
    {
        try
        {
            string url = $"https://dict.youdao.com/jsonapi_s?doctype=json&jsonversion=4&q={Uri.EscapeDataString(text)}";
            using var resp = await Http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return null;

            string body = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("fanyi", out var fanyi) &&
                fanyi.TryGetProperty("tran", out var tran))
            {
                string? res = tran.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(res) && !res.StartsWith("[q"))
                    return res;
            }
        }
        catch
        {
            // 自动降级
        }
        return null;
    }

    private async Task<string> TranslateGoogleClient5Async(string text, CancellationToken ct)
    {
        try
        {
            string url = $"https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl=auto&tl={Uri.EscapeDataString(_targetLang)}&q={Uri.EscapeDataString(text)}";
            using var resp = await Http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return $"[Google5 失败 {(int)resp.StatusCode}]";

            string body = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
            {
                var first = root[0];
                string? translated = first.ValueKind == JsonValueKind.Array
                    ? first[0].GetString()
                    : first.GetString();

                if (!string.IsNullOrWhiteSpace(translated))
                    return translated.Trim();
            }
        }
        catch (Exception ex)
        {
            return $"[Google5 错误: {ex.Message}]";
        }
        return text;
    }

    private async Task<string> TranslateMyMemoryAsync(string text, CancellationToken ct)
    {
        try
        {
            string sourceLang = DetectSimpleLanguage(text);
            if (sourceLang == _targetLang || sourceLang.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                return text;

            string url = $"https://api.mymemory.translated.net/get?q={Uri.EscapeDataString(text)}&langpair={sourceLang}|{Uri.EscapeDataString(_targetLang)}";
            using var resp = await Http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
                return $"[MyMemory 失败 {(int)resp.StatusCode}]";

            string body = await resp.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            string? translated = doc.RootElement
                .GetProperty("responseData")
                .GetProperty("translatedText")
                .GetString();

            if (string.IsNullOrWhiteSpace(translated))
                return text;

            translated = translated.Trim();
            if (translated.Contains("PLEASE SELECT TWO DISTINCT LANGUAGES", StringComparison.OrdinalIgnoreCase))
                return text;

            return translated;
        }
        catch (Exception ex)
        {
            return $"[网络错误: {ex.Message}]";
        }
    }

    private async Task<string> TranslateOpenAiAsync(string text, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_config.ApiKey))
            return "[未配置ApiKey]";

        try
        {
            var payload = new
            {
                model = _config.Model,
                temperature = 0.1,
                messages = new[]
                {
                    new { role = "system", content = _config.SystemPrompt },
                    new { role = "user", content = text }
                }
            };

            string json = JsonSerializer.Serialize(payload);
            using var req = new HttpRequestMessage(HttpMethod.Post, _config.Endpoint)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config.ApiKey);

            using var resp = await Http.SendAsync(req, ct);
            string body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
                return $"[API 失败 {(int)resp.StatusCode}]";

            using var doc = JsonDocument.Parse(body);
            string? translated = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            return string.IsNullOrWhiteSpace(translated) ? text : translated.Trim();
        }
        catch (Exception ex)
        {
            return $"[错误: {ex.Message}]";
        }
    }

    private static string DetectSimpleLanguage(string text)
    {
        foreach (char c in text)
        {
            if (c is (>= '\uAC00' and <= '\uD7AF') or (>= '\u1100' and <= '\u11FF') or (>= '\u3130' and <= '\u318F'))
                return "ko";
        }
        foreach (char c in text)
        {
            if (c is >= '\u3040' and <= '\u30FF')
                return "ja";
        }
        foreach (char c in text)
        {
            if (c is >= '\u0400' and <= '\u04FF')
                return "ru";
        }
        foreach (char c in text)
        {
            if (c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z'))
                return "en";
        }
        return "autodetect";
    }
}

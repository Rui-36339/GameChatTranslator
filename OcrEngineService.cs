using System.Runtime.InteropServices.WindowsRuntime;
using System.Windows;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace GameChatTranslator;

public readonly record struct OcrLineBlock(string Text, Rect PixelBounds);

public sealed class OcrEngineService
{
    private OcrEngine? _engine;
    public string CurrentLanguage { get; private set; } = "";

    public bool Initialize(string languageTag)
    {
        try
        {
            var lang = new Language(languageTag);
            if (OcrEngine.IsLanguageSupported(lang))
            {
                _engine = OcrEngine.TryCreateFromLanguage(lang);
                CurrentLanguage = languageTag;
                return _engine != null;
            }
        }
        catch
        {
            // 回退到系统默认语言
        }

        _engine = OcrEngine.TryCreateFromUserProfileLanguages();
        CurrentLanguage = _engine?.RecognizerLanguage.LanguageTag ?? "unknown";
        return _engine != null;
    }

    public static IReadOnlyList<string> GetSupportedLanguages()
    {
        return OcrEngine.AvailableRecognizerLanguages
            .Select(l => l.LanguageTag)
            .ToList();
    }

    /// <summary>
    /// 识别文字并返回每行在截图区域内的像素包围盒，用于原地覆盖译文
    /// </summary>
    public async Task<List<OcrLineBlock>> RecognizeLineBlocksAsync(byte[] bgraBytes, int width, int height)
    {
        var blocks = new List<OcrLineBlock>();
        if (_engine == null || bgraBytes.Length == 0 || width <= 0 || height <= 0)
            return blocks;

        using var bitmap = new SoftwareBitmap(BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Ignore);
        bitmap.CopyFromBuffer(bgraBytes.AsBuffer());

        OcrResult result = await _engine.RecognizeAsync(bitmap);
        foreach (OcrLine line in result.Lines)
        {
            string text = line.Text.Trim();
            if (string.IsNullOrEmpty(text) || line.Words.Count == 0)
                continue;

            double minX = double.MaxValue, minY = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue;

            foreach (var word in line.Words)
            {
                var r = word.BoundingRect;
                if (r.X < minX) minX = r.X;
                if (r.Y < minY) minY = r.Y;
                if (r.X + r.Width > maxX) maxX = r.X + r.Width;
                if (r.Y + r.Height > maxY) maxY = r.Y + r.Height;
            }

            if (maxX > minX && maxY > minY)
                blocks.Add(new OcrLineBlock(text, new Rect(minX, minY, maxX - minX, maxY - minY)));
        }

        return blocks;
    }
}

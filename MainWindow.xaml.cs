using System.Windows;
using System.Windows.Interop;

namespace GameChatTranslator;

public partial class MainWindow : Window
{
    private readonly AppConfig _config;
    private readonly OcrEngineService _ocr = new();
    private readonly OverlayWindow _overlay = new();

    private TranslatorService _translator;
    private CancellationTokenSource? _autoHideCts;
    private bool _isTranslating;
    private bool _suppressUiEvents;
    private IntPtr _hwnd;
    private HwndSource? _hwndSource;

    public MainWindow()
    {
        InitializeComponent();

        _config = AppConfig.Load();
        _translator = new TranslatorService(_config.Translation, _config.TargetLanguage);

        _suppressUiEvents = true;
        LoadPresets();
        LoadLanguages();
        LoadProviders();
        _suppressUiEvents = false;

        _ocr.Initialize(_config.OcrLanguage);
        UpdateRegionLabel();
    }

    private void LoadPresets()
    {
        PresetCombo.ItemsSource = GamePresets.All.Keys.ToList();
        PresetCombo.SelectedItem = GamePresets.All.ContainsKey(_config.PresetName)
            ? _config.PresetName
            : "守望先锋 2 (左侧聊天框)";
    }

    private void LoadLanguages()
    {
        var langs = OcrEngineService.GetSupportedLanguages();
        OcrLangCombo.ItemsSource = langs;
        if (langs.Contains(_config.OcrLanguage))
            OcrLangCombo.SelectedItem = _config.OcrLanguage;
        else if (langs.Count > 0)
            OcrLangCombo.SelectedIndex = 0;
    }

    private void LoadProviders()
    {
        var providers = new[] { "SmartFree", "Google", "Youdao", "MyMemory", "OpenAI" };
        ProviderCombo.ItemsSource = providers;
        ProviderCombo.SelectedItem = providers.Contains(_config.Translation.Provider)
            ? _config.Translation.Provider
            : "SmartFree";
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        _hwndSource = HwndSource.FromHwnd(_hwnd);
        _hwndSource?.AddHook(WndProc);

        NativeMethods.RegisterHotKey(_hwnd, NativeMethods.HOTKEY_SELECT_REGION, 0, NativeMethods.VK_F8);
        NativeMethods.RegisterHotKey(_hwnd, NativeMethods.HOTKEY_TOGGLE_RUN, 0, NativeMethods.VK_F9);
        NativeMethods.RegisterHotKey(_hwnd, NativeMethods.HOTKEY_TOGGLE_CLICKTHROUGH, 0, NativeMethods.VK_F10);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY)
        {
            switch (wParam.ToInt32())
            {
                case NativeMethods.HOTKEY_SELECT_REGION:
                    SelectRegion();
                    handled = true;
                    break;
                case NativeMethods.HOTKEY_TOGGLE_RUN:
                    _ = TranslateOnceInPlaceAsync();
                    handled = true;
                    break;
                case NativeMethods.HOTKEY_TOGGLE_CLICKTHROUGH:
                    HideOverlayAndCancelTimer();
                    StatusText.Text = "译文已悄悄收起啦 (～￣▽￣)～";
                    handled = true;
                    break;
            }
        }
        return IntPtr.Zero;
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        _autoHideCts?.Cancel();
        _autoHideCts?.Dispose();

        if (_hwnd != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_hwnd, NativeMethods.HOTKEY_SELECT_REGION);
            NativeMethods.UnregisterHotKey(_hwnd, NativeMethods.HOTKEY_TOGGLE_RUN);
            NativeMethods.UnregisterHotKey(_hwnd, NativeMethods.HOTKEY_TOGGLE_CLICKTHROUGH);
        }

        _hwndSource?.RemoveHook(WndProc);
        _overlay.Close();
        _config.Save();
    }

    private void PresetCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents)
            return;

        if (PresetCombo.SelectedItem is string presetName && GamePresets.All.TryGetValue(presetName, out var preset))
        {
            _config.PresetName = presetName;
            if (presetName != "自定义框选")
            {
                _config.CaptureRegion = new CaptureRegionConfig
                {
                    RatioX = preset.RatioX,
                    RatioY = preset.RatioY,
                    RatioWidth = preset.RatioWidth,
                    RatioHeight = preset.RatioHeight
                };
            }
            _config.Save();
            UpdateRegionLabel();
            StatusText.Text = $"已切换到「{presetName}」(๑•̀ㅂ•́)و✧";
        }
    }

    private void OcrLangCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents)
            return;

        if (OcrLangCombo.SelectedItem is string lang)
        {
            _config.OcrLanguage = lang;
            _ocr.Initialize(lang);
            _config.Save();
            StatusText.Text = $"OCR 语种已切换为 {_ocr.CurrentLanguage} (´∀｀*)";
        }
    }

    private void ProviderCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents)
            return;

        if (ProviderCombo.SelectedItem is string provider)
        {
            _config.Translation.Provider = provider;
            _translator = new TranslatorService(_config.Translation, _config.TargetLanguage);
            _config.Save();
            StatusText.Text = provider switch
            {
                "SmartFree" => "已切换为智能极速免费（英文有道~70ms，韩/混排 Google）(≧▽≦)",
                "Google" => "已切换为 Google 高速通道（韩/日/英优秀）(｡•̀ᴗ-)✧",
                "Youdao" => "已切换为有道极速翻译（国内直连超快）(ﾉ>ω<)ﾉ",
                "MyMemory" => "已切换为 MyMemory 备用免费源 (・ω・)ノ",
                _ => "已切换为 OpenAI 兼容 API（如 DeepSeek）(・ω・)ノ"
            };
        }
    }

    private void SelectRegionBtn_Click(object sender, RoutedEventArgs e) => SelectRegion();
    private void TranslateNowBtn_Click(object sender, RoutedEventArgs e) => _ = TranslateOnceInPlaceAsync();

    private void HideOverlayBtn_Click(object sender, RoutedEventArgs e)
    {
        HideOverlayAndCancelTimer();
        StatusText.Text = "译文已悄悄收起啦 (～￣▽￣)～";
    }

    private void SelectRegion()
    {
        HideOverlayAndCancelTimer();

        var selector = new RegionSelectWindow();
        if (selector.ShowDialog() == true)
        {
            var (sw, sh) = NativeMethods.GetPrimaryScreenPixels();
            _config.CaptureRegion = CaptureRegionConfig.FromPixelRect(selector.SelectedRegion, sw, sh);
            _config.PresetName = "自定义框选";

            _suppressUiEvents = true;
            PresetCombo.SelectedItem = "自定义框选";
            _suppressUiEvents = false;

            _config.Save();
            UpdateRegionLabel();
            StatusText.Text = "自定义区域已按屏幕比例保存好啦 (≧▽≦)";
        }
    }

    /// <summary>
    /// 按键单次触发：隐藏旧覆盖层 -> 抓屏 -> OCR 获取每行位置 -> 并行翻译 -> 原地覆盖
    /// </summary>
    private async Task TranslateOnceInPlaceAsync()
    {
        if (_isTranslating)
            return;

        _isTranslating = true;
        _autoHideCts?.Cancel();

        try
        {
            StatusText.Text = "正在努力读屏翻译中… (´・ω・`)";

            _overlay.HideOverlay();
            await Task.Delay(35);

            var (sw, sh) = NativeMethods.GetPrimaryScreenPixels();
            var rect = _config.CaptureRegion.ToPixelRect(sw, sh);
            byte[]? bgra = NativeMethods.CaptureRegionBgra(rect.X, rect.Y, rect.Width, rect.Height);

            if (bgra == null)
            {
                StatusText.Text = "哎呀，截图失败了 (>_<)";
                return;
            }

            var lineBlocks = await _ocr.RecognizeLineBlocksAsync(bgra, rect.Width, rect.Height);
            if (lineBlocks.Count == 0)
            {
                StatusText.Text = "咦？没看到文字呢 (⊙_⊙)? 试试按 F8 重选区域吧";
                return;
            }

            var tasks = lineBlocks.Select(async b =>
            {
                var (prefix, body) = _config.OnlyTranslateChatBody
                    ? TranslatorService.SplitChatLine(b.Text)
                    : ("", b.Text.Trim());

                // 过滤噪点行、系统提示与纯中文行（参考 OWgametrans 优化）
                if (TranslatorService.IsNoise(body) || TranslatorService.IsSystemMessage(b.Text))
                    return (OverlayTextBlock?)null;

                if (_config.SkipChineseLines && TranslatorService.IsMostlyChinese(body))
                    return (OverlayTextBlock?)null;

                string translatedBody = await _translator.TranslateAsync(body);
                return (OverlayTextBlock?)new OverlayTextBlock(prefix + translatedBody, b.PixelBounds);
            });

            var results = (await Task.WhenAll(tasks))
                .Where(x => x != null)
                .Cast<OverlayTextBlock>()
                .ToArray();

            if (results.Length == 0)
            {
                StatusText.Text = "这几条已经是中文或无效字符，帮您省下啦 (～￣▽￣)～";
                return;
            }

            _overlay.ShowInPlace(rect, results, bgra, rect.Width, rect.Height);

            StatusText.Text = _config.AutoHideSeconds > 0
                ? $"搞定！已贴上 {results.Length} 行译文 (≧▽≦)（{_config.AutoHideSeconds}s 后自动收起）"
                : $"搞定！已贴上 {results.Length} 行译文 (≧▽≦)（按 F10 隐藏）";

            if (_config.AutoHideSeconds > 0)
            {
                _autoHideCts?.Dispose();
                _autoHideCts = new CancellationTokenSource();
                var token = _autoHideCts.Token;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await Task.Delay(_config.AutoHideSeconds * 1000, token);
                        _overlay.HideOverlay();
                    }
                    catch (OperationCanceledException)
                    {
                    }
                }, token);
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"出错啦 (T_T)：{ex.Message}";
        }
        finally
        {
            _isTranslating = false;
        }
    }

    private void HideOverlayAndCancelTimer()
    {
        _autoHideCts?.Cancel();
        _overlay.HideOverlay();
    }

    private void UpdateRegionLabel()
    {
        var (sw, sh) = NativeMethods.GetPrimaryScreenPixels();
        var px = _config.CaptureRegion.ToPixelRect(sw, sh);
        var c = _config.CaptureRegion;
        RegionText.Text = $"屏幕比例：X={c.RatioX:P0}  Y={c.RatioY:P0}  W={c.RatioWidth:P0}  H={c.RatioHeight:P0}\n本机像素 ({sw}×{sh})：X={px.X}, Y={px.Y}, W={px.Width}, H={px.Height}";
    }
}

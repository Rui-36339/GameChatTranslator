using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace GameChatTranslator;

public sealed record OverlayTextBlock(string Translated, Rect PixelBounds);

public partial class OverlayWindow : Window
{
    private IntPtr _hwnd;

    public OverlayWindow()
    {
        InitializeComponent();
    }

    private void Window_SourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.SetClickThrough(_hwnd, true);
    }

    /// <summary>
    /// 像素级等大原地覆盖：每行译文严格锁定在原文包围盒 (PixelBounds) 内，不外扩、不遮挡邻行或其他界面
    /// </summary>
    public void ShowInPlace(
        Int32Rect screenPixelRect,
        IReadOnlyList<OverlayTextBlock> blocks,
        byte[]? capturedBgra = null,
        int capturedWidth = 0,
        int capturedHeight = 0)
    {
        Dispatcher.Invoke(() =>
        {
            var source = PresentationSource.FromVisual(this);
            double scaleX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double scaleY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;

            Left = screenPixelRect.X / scaleX;
            Top = screenPixelRect.Y / scaleY;
            Width = screenPixelRect.Width / scaleX;
            Height = screenPixelRect.Height / scaleY;

            OverlayCanvas.Children.Clear();

            BitmapSource? bgBitmap = null;
            if (capturedBgra != null && capturedWidth > 0 && capturedHeight > 0)
            {
                bgBitmap = BitmapSource.Create(
                    capturedWidth,
                    capturedHeight,
                    96, 96,
                    PixelFormats.Bgra32,
                    null,
                    capturedBgra,
                    capturedWidth * 4);
                bgBitmap.Freeze();
            }

            foreach (var b in blocks)
            {
                // 严格按原文屏幕位置与尺寸绘制（零外扩）
                double x = Math.Max(0, b.PixelBounds.X / scaleX);
                double y = Math.Max(0, b.PixelBounds.Y / scaleY);
                double w = Math.Max(4, Math.Min(b.PixelBounds.Width / scaleX, Width - x));
                double h = Math.Max(4, Math.Min(b.PixelBounds.Height / scaleY, Height - y));

                var layers = new Grid
                {
                    Width = w,
                    Height = h,
                    ClipToBounds = true
                };

                // ① 失焦毛玻璃模糊层（仅裁剪当前这一行大小的原图）
                if (bgBitmap != null)
                {
                    int cx = Math.Clamp((int)Math.Floor(b.PixelBounds.X), 0, Math.Max(0, capturedWidth - 1));
                    int cy = Math.Clamp((int)Math.Floor(b.PixelBounds.Y), 0, Math.Max(0, capturedHeight - 1));
                    int cw = Math.Clamp((int)Math.Ceiling(b.PixelBounds.Width), 1, capturedWidth - cx);
                    int ch = Math.Clamp((int)Math.Ceiling(b.PixelBounds.Height), 1, capturedHeight - cy);

                    var cropped = new CroppedBitmap(bgBitmap, new Int32Rect(cx, cy, cw, ch));
                    cropped.Freeze();

                    layers.Children.Add(new Image
                    {
                        Source = cropped,
                        Stretch = Stretch.Fill,
                        Effect = new BlurEffect
                        {
                            Radius = 18,
                            KernelType = KernelType.Gaussian,
                            RenderingBias = RenderingBias.Performance
                        },
                        RenderTransformOrigin = new Point(0.5, 0.5),
                        RenderTransform = new ScaleTransform(1.25, 1.25)
                    });
                }

                // ② 淡白柔光磨砂蒙层
                layers.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(bgBitmap != null ? (byte)0x90 : (byte)0xDC, 0xFF, 0xFF, 0xFF))
                });

                // ③ 等大自适应译文层：若译文比原文框略宽，仅在框内等比微缩，绝不溢出遮挡其他内容
                var textBox = new Viewbox
                {
                    Stretch = Stretch.Uniform,
                    StretchDirection = StretchDirection.DownOnly,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0, 2, 0),
                    Child = new TextBlock
                    {
                        Text = b.Translated,
                        Foreground = new SolidColorBrush(Color.FromRgb(0x18, 0x19, 0x1C)),
                        FontFamily = new FontFamily("Microsoft YaHei UI"),
                        FontSize = Math.Max(8, h * 0.85),
                        FontWeight = FontWeights.SemiBold,
                        TextWrapping = TextWrapping.NoWrap,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                };
                layers.Children.Add(textBox);

                var badge = new Border
                {
                    Width = w,
                    Height = h,
                    CornerRadius = new CornerRadius(2),
                    ClipToBounds = true,
                    Child = layers
                };

                Canvas.SetLeft(badge, x);
                Canvas.SetTop(badge, y);
                OverlayCanvas.Children.Add(badge);
            }

            if (!IsVisible)
                Show();
        });
    }

    public void HideOverlay()
    {
        Dispatcher.Invoke(() =>
        {
            OverlayCanvas.Children.Clear();
            Hide();
        });
    }
}

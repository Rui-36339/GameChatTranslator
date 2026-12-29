using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GameChatTranslator;

public partial class RegionSelectWindow : Window
{
    private Point _startPoint;
    private bool _isDragging;

    public Int32Rect SelectedRegion { get; private set; }

    public RegionSelectWindow()
    {
        InitializeComponent();
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            DialogResult = false;
            Close();
        }
    }

    private void Canvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _startPoint = e.GetPosition(SelectCanvas);
        _isDragging = true;
        SelectionRect.Visibility = Visibility.Visible;
        Canvas.SetLeft(SelectionRect, _startPoint.X);
        Canvas.SetTop(SelectionRect, _startPoint.Y);
        SelectionRect.Width = 0;
        SelectionRect.Height = 0;
        SelectCanvas.CaptureMouse();
    }

    private void Canvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging)
            return;

        Point current = e.GetPosition(SelectCanvas);
        double x = Math.Min(current.X, _startPoint.X);
        double y = Math.Min(current.Y, _startPoint.Y);
        double w = Math.Abs(current.X - _startPoint.X);
        double h = Math.Abs(current.Y - _startPoint.Y);

        Canvas.SetLeft(SelectionRect, x);
        Canvas.SetTop(SelectionRect, y);
        SelectionRect.Width = w;
        SelectionRect.Height = h;
    }

    private void Canvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging)
            return;

        _isDragging = false;
        SelectCanvas.ReleaseMouseCapture();

        Point endPoint = e.GetPosition(SelectCanvas);
        double x = Math.Min(endPoint.X, _startPoint.X);
        double y = Math.Min(endPoint.Y, _startPoint.Y);
        double w = Math.Abs(endPoint.X - _startPoint.X);
        double h = Math.Abs(endPoint.Y - _startPoint.Y);

        if (w < 20 || h < 20)
        {
            DialogResult = false;
            Close();
            return;
        }

        // 转换为屏幕物理像素坐标（适配 DPI 缩放）
        Point topLeftPx = SelectCanvas.PointToScreen(new Point(x, y));
        Point bottomRightPx = SelectCanvas.PointToScreen(new Point(x + w, y + h));

        SelectedRegion = new Int32Rect(
            (int)Math.Round(topLeftPx.X),
            (int)Math.Round(topLeftPx.Y),
            (int)Math.Round(bottomRightPx.X - topLeftPx.X),
            (int)Math.Round(bottomRightPx.Y - topLeftPx.Y));

        DialogResult = true;
        Close();
    }
}

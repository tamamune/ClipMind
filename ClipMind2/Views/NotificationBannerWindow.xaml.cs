using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WpfColor = System.Windows.Media.Color;

namespace ClipMind2.Views;

/// <summary>
/// 画面右上に表示される独自カスタム GUI バナー通知ウィンドウ。
/// </summary>
public partial class NotificationBannerWindow : Window
{
    private readonly DispatcherTimer _closeTimer;
    private bool _isClosing;

    public NotificationBannerWindow(string title, string message, bool isWarning = false)
    {
        InitializeComponent();

        TitleText.Text = title;
        MessageText.Text = message;
        AccentBar.Background = new SolidColorBrush(isWarning
            ? WpfColor.FromRgb(249, 226, 175)
            : WpfColor.FromRgb(137, 180, 250));

        Opacity = 0;
        Loaded += (_, _) =>
        {
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
            BeginAnimation(OpacityProperty, fadeIn);
        };

        _closeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
        _closeTimer.Tick += (_, _) => CloseWithFade();
        _closeTimer.Start();
    }

    public void CloseWithFade()
    {
        if (_isClosing) return;
        _isClosing = true;
        _closeTimer.Stop();

        var fadeOut = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(220));
        fadeOut.Completed += (_, _) => Close();
        BeginAnimation(OpacityProperty, fadeOut);
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        CloseWithFade();
    }
}

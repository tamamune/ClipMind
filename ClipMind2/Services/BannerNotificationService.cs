using System.Windows;
using ClipMind2.Views;
using WpfApplication = System.Windows.Application;

namespace ClipMind2.Services;

/// <summary>
/// 独自カスタム GUI バナー通知（WPF製）の表示・スタック位置を管理するサービス。
/// </summary>
public class BannerNotificationService
{
    private readonly List<NotificationBannerWindow> _activeBanners = [];

    public void Show(string title, string message, bool isWarning = false)
    {
        WpfApplication.Current.Dispatcher.InvokeAsync(() =>
        {
            var banner = new NotificationBannerWindow(title, message, isWarning);
            banner.Closed += (_, _) =>
            {
                _activeBanners.Remove(banner);
                RepositionBanners();
            };

            _activeBanners.Add(banner);
            banner.Show();
            RepositionBanners();
        });
    }

    private void RepositionBanners()
    {
        var workArea = SystemParameters.WorkArea;
        double currentTop = workArea.Top + 16;

        foreach (var banner in _activeBanners)
        {
            banner.Left = workArea.Right - banner.Width - 16;
            banner.Top = currentTop;
            currentTop += (banner.ActualHeight > 0 ? banner.ActualHeight : 76) + 8;
        }
    }
}

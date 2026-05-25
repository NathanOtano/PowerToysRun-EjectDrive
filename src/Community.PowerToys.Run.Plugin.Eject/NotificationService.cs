using System.Drawing;
using System.Windows.Forms;

namespace Community.PowerToys.Run.Plugin.Eject;

public static class NotificationService
{
    private const int BalloonTimeoutMs = 9000;

    public static void Show(string title, string body, ToolTipIcon icon)
    {
        var thread = new Thread(() =>
        {
            using var notifyIcon = new NotifyIcon
            {
                Icon = SystemIcons.Information,
                Visible = true,
                BalloonTipTitle = title,
                BalloonTipText = body,
                BalloonTipIcon = icon,
            };

            using var context = new ApplicationContext();
            using var timer = new System.Windows.Forms.Timer
            {
                Interval = BalloonTimeoutMs + 2000,
            };

            timer.Tick += (_, _) =>
            {
                timer.Stop();
                notifyIcon.Visible = false;
                context.ExitThread();
            };

            notifyIcon.ShowBalloonTip(BalloonTimeoutMs);
            timer.Start();
            Application.Run(context);
        });

        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }
}


using System.Windows;
using System.Windows.Threading;

namespace DataLens.App.Views;

public static class ToastService
{
    public static void Show(Window? owner, string message, bool error = false)
    {
        try
        {
            var toast = new ToastWindow();
            if (owner is not null && owner.IsVisible)
            {
                toast.Owner = owner;
                toast.WindowStartupLocation = WindowStartupLocation.Manual;
            }

            toast.Configure(message, error);
            toast.Show();
            toast.UpdateLayout();

            var area = SystemParameters.WorkArea;
            double left, top;
            if (owner is not null && owner.IsVisible)
            {
                left = owner.Left + owner.ActualWidth - toast.ActualWidth - 24;
                top = owner.Top + owner.ActualHeight - toast.ActualHeight - 24;
            }
            else
            {
                left = area.Right - toast.ActualWidth - 24;
                top = area.Bottom - toast.ActualHeight - 24;
            }

            toast.Left = Math.Max(area.Left + 10, Math.Min(left, area.Right - toast.ActualWidth - 10));
            toast.Top = Math.Max(area.Top + 10, Math.Min(top, area.Bottom - toast.ActualHeight - 10));

            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2400) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                try { toast.Close(); } catch { }
            };
            timer.Start();
        }
        catch
        {
            // уведомление не должно ломать основной сценарий
        }
    }
}
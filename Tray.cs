using System.ComponentModel;
using System.Windows;
using Forms = System.Windows.Forms;

namespace Pulso;

public partial class MainWindow
{
    Forms.NotifyIcon? tray;
    Forms.ContextMenuStrip? trayMenu;
    System.Drawing.Icon? trayIcon;
    bool exitRequested, exitPending, closingForWindows, trayTipShown;

    void StartTray()
    {
        var resource = Application.GetResourceStream(new Uri("Assets/Pulse.ico", UriKind.Relative))
            ?? throw new InvalidOperationException("O ícone do Pulse está indisponível.");
        using var stream = resource.Stream;
        using var original = new System.Drawing.Icon(stream);
        trayIcon = (System.Drawing.Icon)original.Clone();
        tray = new Forms.NotifyIcon { Icon = trayIcon, Text = "Pulse", Visible = true };
        tray.MouseDoubleClick += (_, eventArgs) =>
        {
            if (eventArgs.Button == Forms.MouseButtons.Left) RestoreFromTray();
        };
        Application.Current.SessionEnding += WindowsEnding;
        UpdateTray();
    }

    void UpdateTray()
    {
        if (tray is null) return;
        var previous = trayMenu;
        trayMenu = new Forms.ContextMenuStrip();
        trayMenu.Items.Add(L.T("Abrir o Pulse"), null, (_, _) => RestoreFromTray());
        trayMenu.Items.Add(L.T("Abrir perfis"), null, (_, _) => { RestoreFromTray(); Go("profiles"); });
        trayMenu.Items.Add(L.T("Sair do Pulse"), null, (_, _) => ExitPulse());
        tray.ContextMenuStrip = trayMenu;
        previous?.Dispose();
    }

    internal void RestoreFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    internal void ExitPulse()
    {
        exitRequested = true;
        Close();
    }

    void WindowsEnding(object? sender, SessionEndingCancelEventArgs args)
    {
        closingForWindows = true;
        exitRequested = true;
    }

    bool KeepInTray(CancelEventArgs args)
    {
        if (exitRequested) return false;
        if (tray is null) return false;
        args.Cancel = true;
        Hide();
        if (!trayTipShown)
        {
            trayTipShown = true;
            tray.ShowBalloonTip(2500, "Pulse", L.T("O Pulse continua ativo na bandeja. Use Sair do Pulse para encerrar."), Forms.ToolTipIcon.Info);
        }
        return true;
    }

    void DisposeTray()
    {
        Application.Current.SessionEnding -= WindowsEnding;
        if (tray is not null) tray.Visible = false;
        tray?.Dispose();
        trayMenu?.Dispose();
        trayIcon?.Dispose();
    }
}

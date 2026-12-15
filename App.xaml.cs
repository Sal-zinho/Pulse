using System.IO;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Pulso;

public partial class App : Application
{
    Mutex? instance;
    EventWaitHandle? activation;
    RegisteredWaitHandle? activationWatch;
    protected override void OnStartup(StartupEventArgs args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        base.OnStartup(args);
        bool preview = args.Args is ["--captura", _, _, _, _];
        string? screenshot = args.Args is ["--captura", var destination, ..] ? destination : null;
        if (screenshot is not null)
        {
            DispatcherUnhandledException += (_, failure) =>
            {
                File.WriteAllText(screenshot + ".erro.txt", failure.Exception.ToString());
                failure.Handled = true;
                Shutdown(1);
            };
        }
        try
        {
            if (args.Args is ["--verificar", var report])
            {
                Verify(report);
                Shutdown();
                return;
            }
            if (args.Args is ["--verificar-dns", var dnsReport])
            {
                var results = Task.Run(DnsTool.Benchmark).GetAwaiter().GetResult();
                File.WriteAllText(dnsReport, JsonSerializer.Serialize(results.Select(item =>
                    new { item.Provider.Name, item.Ms, item.Responses })));
                Shutdown();
                return;
            }
            if (args.Args is ["--verificar-nvidia", var executable, var driverReport])
            {
                var state = Nvidia.Read(Nvidia.PowerProfile(executable));
                File.WriteAllText(driverReport, JsonSerializer.Serialize(new { state.Kind, state.Value }));
                Shutdown();
                return;
            }
            string sid = WindowsIdentity.GetCurrent().User?.Value ?? "";
            if (args.Args is ["--verificar-interface", var testDirectory])
            {
                Journal.UseVerificationDirectory(testDirectory);
                byte[] folder = Encoding.UTF8.GetBytes(Journal.Data.ToUpperInvariant());
                sid += "." + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(folder))[..16];
            }
            string signal = @"Local\Pulse.Activate." + sid;
            instance = new Mutex(false, @"Global\Pulso.Windows." + sid);
            bool owns;
            try { owns = instance.WaitOne(2200); }
            catch (AbandonedMutexException) { owns = true; }
            if (!owns)
            {
                if (screenshot is null && EventWaitHandle.TryOpenExisting(signal, out var wake))
                {
                    using (wake) wake.Set();
                    Shutdown();
                    return;
                }
                L.Select(Preferences.Load().Language);
                MessageBox.Show(L.T("O Pulso já está aberto para este usuário."), "Pulse");
                Shutdown(1);
                return;
            }
            var window = preview ? new MainWindow(args.Args[2], args.Args[3] == "light", args.Args[4]) : new MainWindow();
            MainWindow = window;
            window.Show();
            if (screenshot is null)
            {
                activation = new EventWaitHandle(false, EventResetMode.AutoReset, signal);
                activationWatch = ThreadPool.RegisterWaitForSingleObject(activation,
                    (_, _) => window.Dispatcher.BeginInvoke(window.RestoreFromTray), null, Timeout.Infinite, false);
            }
            if (screenshot is not null)
            {
                window.Dispatcher.InvokeAsync(async () =>
                {
                    await Task.Delay(4700);
                    var bitmap = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(window);
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var file = File.Create(screenshot);
                    encoder.Save(file);
                    window.ExitPulse();
                });
            }
        }
        catch (Exception error)
        {
            if (screenshot is not null) File.WriteAllText(screenshot + ".erro.txt", error.ToString());
            else MessageBox.Show(L.T(error.Message), "Pulse", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs args)
    {
        activationWatch?.Unregister(null);
        activation?.Dispose();
        if (instance is not null)
        {
            try { instance.ReleaseMutex(); } catch (ApplicationException) { }
            instance.Dispose();
        }
        base.OnExit(args);
    }

    static void Verify(string report)
    {
        string test = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report))!, "pulso-verificacao");
        Directory.CreateDirectory(test);
        string keyPath = @"Software\Pulso.Verificacao\" + Guid.NewGuid().ToString("N");
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(keyPath);
            key.SetValue("Original", new[] { "a", "b" }, Microsoft.Win32.RegistryValueKind.MultiString);
            var journal = new Journal(test);
            int applied = journal.Apply("smoke", "Teste isolado", [
                WindowsOps.Reg(keyPath, "Original", "27"),
                WindowsOps.Reg(keyPath, "Nova", "teste", "String")
            ]);
            var reopened = new Journal(test);
            bool persisted = reopened.Has("smoke") && (int)key.GetValue("Original")! == 27 && (string)key.GetValue("Nova")! == "teste";
            key.SetValue("Nova", "alterado");
            bool reapplied = reopened.Reapply("smoke") == 1 && (string)key.GetValue("Nova")! == "teste";
            reopened.UndoMatching("smoke", [WindowsOps.Reg(keyPath, "Nova", "teste", "String")]);
            bool partialUndo = reopened.Has("smoke") && key.GetValue("Nova") is null && (int)key.GetValue("Original")! == 27;
            reopened.UndoAll();
            bool reverted = key.GetValue("Original") is string[] restored && restored.SequenceEqual(new[] { "a", "b" }) && key.GetValue("Nova") is null;
            using var current = System.Diagnostics.Process.GetCurrentProcess();
            var initialPriority = current.PriorityClass;
            var newPriority = initialPriority == System.Diagnostics.ProcessPriorityClass.BelowNormal
                ? System.Diagnostics.ProcessPriorityClass.Normal : System.Diagnostics.ProcessPriorityClass.BelowNormal;
            var priorityChange = WindowsOps.Priority(current, newPriority);
            reopened.Apply("priority", "Teste de prioridade do próprio teste", [priorityChange]);
            bool processOk = WindowsOps.Matches(WindowsOps.Read(priorityChange));
            reopened.UndoAll();
            current.Refresh();
            processOk &= current.PriorityClass == initialPriority;
            string framesPath = Path.Combine(test, "frames.csv");
            File.WriteAllText(framesPath, "SwapChainAddress,DisplayedTime,ClickToPhotonLatency\nx,10,NA\nx,20,30\ny,100,50\n");
            var frames = GameSession.ReadFrames(framesPath);
            bool frameCheck = frames is (double fps, 20, 30) && Math.Abs(fps - 1000d / 15) < 0.01;
            GameReport SampleFrame(string name, double frames, string mode) =>
                new(name, DateTime.UtcNow, 2, 50, 45, 65, frames, 17, null, "", mode);
            var reference = SampleFrame("cs2", 100, "reference");
            var comparison = GameComparison.Estimate("cs2",
                [reference, SampleFrame("cs2", 120, "profile"), SampleFrame("cs2", 130, "profile"), SampleFrame("other", 1000, "profile")]);
            bool estimateOk = comparison is { Reference: 100, Estimated: 125, OptimizedRuns: 2, Difference: 25 }
                && GameComparison.Estimate("cs2", [reference]) is null;
            var cleanupRoot = Path.Combine(test, Guid.NewGuid().ToString("N"));
            var temporary = Directory.CreateDirectory(Path.Combine(cleanupRoot, "temp")).FullName;
            string stale = Path.Combine(temporary, "old.tmp");
            string retained = Path.Combine(temporary, "keep.txt");
            File.WriteAllText(stale, "old fixture");
            File.WriteAllText(retained, "unrelated");
            File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddDays(-10));
            var cleaner = new Cleaner(cleanupRoot, temporary);
            bool cleanupOk = cleaner.Scan().Length == 1 && cleaner.Quarantine().Files == 1 && !File.Exists(stale)
                && cleaner.Restore() == 1 && File.Exists(stale) && cleaner.Quarantine().Files == 1
                && cleaner.Purge() == 1 && !File.Exists(stale) && File.Exists(retained);
            bool riskCoverage = Catalog.Tweaks.All(tweak => ImpactGuide.For(tweak).Recovery.Length > 0);
            L.Select("en-US");
            bool localization = L.T("3 alterações aplicadas.") == "3 changes applied." && Catalog.Tweaks.All(tweak =>
            {
                var impact = ImpactGuide.For(tweak);
                return L.T(tweak.Name) != tweak.Name && L.T(tweak.Description) != tweak.Description
                    && L.T(impact.Consequence) != impact.Consequence && L.T(impact.Recovery) != impact.Recovery
                    && (impact.Timing.Length == 0 || L.T(impact.Timing) != impact.Timing);
            });
            bool ntfsValidation = WindowsOps.ParseNtfsMode("DisableLastAccess = 2 (System Managed)") == "2"
                && WindowsOps.Matches(new Saved(new Change("ntfs-access", "", "", "1", "ntfs-access"), "3", "ntfs-access"));
            using var timer = new LocalTimer();
            var timerRange = timer.Range();
            var timerRead = timer.Measure();
            bool timerOk = timerRange.Min > 0 && timerRange.Max >= timerRange.Min && timerRead.P95 >= timerRead.Median && timerRead.Median > 0;
            timer.Start();
            timerOk &= timer.Current == timerRange.Min;
            timer.Stop();
            timerOk &= timer.Current == 0;
            using var monitor = new Monitor();
            var sample = monitor.Read();
            bool monitorOk = sample.TotalGb > 0 && sample.Processes.Length > 0;
            bool ok = applied == 2 && persisted && reapplied && partialUndo && reverted && processOk && frameCheck && monitorOk && DnsTool.Providers.Length == 10
                && riskCoverage && localization && ntfsValidation && timerOk && cleanupOk && estimateOk && Catalog.Tweaks.Length == 41 && Catalog.Apps.Length == 15;
            File.WriteAllText(report, JsonSerializer.Serialize(new { ok, applied, persisted, reapplied, partialUndo, reverted, processOk, frameCheck, monitorOk,
                riskCoverage, localization, ntfsValidation, timerOk, cleanupOk, estimateOk,
                tweaks = Catalog.Tweaks.Length, apps = Catalog.Apps.Length, dns = DnsTool.Providers.Length, adapters = DnsTool.Adapters().Length }));
            if (!ok) throw new InvalidOperationException("A verificação isolada falhou.");
        }
        finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(keyPath, false); }
    }
}

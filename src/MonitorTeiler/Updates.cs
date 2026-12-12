using System.Diagnostics;
using System.Net.Http;
using MonitorTeiler.Core;

namespace MonitorTeiler;

internal static class Updates
{
    private const string Prefix = ".MonitorTeiler-";
    internal static readonly Version Current = new(typeof(Updates).Assembly.GetName().Version!.ToString(3));
    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromMinutes(5),
        MaxResponseContentBufferSize = Release.MaxSize,
        DefaultRequestHeaders = { { "User-Agent", $"MonitorTeiler/{Current}" } }
    };

    public static async Task<Release?> CheckAsync(CancellationToken token)
    {
        var url = $"https://api.github.com/repos/{Release.Repository}/releases/latest";
        return Release.Parse(await Client.GetStringAsync(url, token), Current);
    }

    private static string Stage(string target, Guid id) =>
        Path.Combine(Path.GetDirectoryName(target)!, Prefix + id.ToString("N"), Path.GetFileName(target));

    public static async Task InstallAsync(Release release, CancellationToken token)
    {
        var exe = Stage(Application.ExecutablePath, Guid.NewGuid());
        var directory = Path.GetDirectoryName(exe)!;
        Directory.CreateDirectory(directory);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            using var response = await Client.GetAsync(release.Download, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            if (response.RequestMessage?.RequestUri?.Scheme != Uri.UriSchemeHttps)
                throw new InvalidDataException("Unsicherer Download abgebrochen.");
            await using (var source = await response.Content.ReadAsStreamAsync(timeout.Token))
            await using (var file = new FileStream(exe, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                int count;
                while ((count = await source.ReadAsync(buffer, timeout.Token)) > 0)
                {
                    if (file.Position + count > release.Size) throw new InvalidDataException("Unerwartete Dateigröße.");
                    await file.WriteAsync(buffer.AsMemory(0, count), timeout.Token);
                }
                file.Position = 0;
                await release.VerifyAsync(file, timeout.Token);
            }
            timeout.Token.ThrowIfCancellationRequested();
            Start(exe, "--apply-update", Environment.ProcessId.ToString()).Dispose();
        }
        catch
        {
            File.Delete(exe);
            Directory.Delete(directory);
            throw;
        }
    }

    private static Process Start(string path, params string[] args)
    {
        var info = new ProcessStartInfo(path) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path)! };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        return Process.Start(info) ?? throw new IOException("MonitorTeiler konnte nicht gestartet werden.");
    }

    // The verified new EXE runs from a unique subdirectory on the same volume.
    // Replace the previous file only after Windows releases it.
    public static void Apply(int parentId)
    {
        var self = new FileInfo(Application.ExecutablePath);
        var folder = self.Directory!;
        if (!folder.Name.StartsWith(Prefix, StringComparison.Ordinal) ||
            !Guid.TryParseExact(folder.Name[Prefix.Length..], "N", out var id) || folder.Parent == null) return;
        var target = Path.Combine(folder.Parent.FullName, self.Name);
        var backup = Path.Combine(folder.FullName, "previous.bak");
        var copy = Path.Combine(folder.FullName, "install.tmp");
        bool replaced = false;
        try
        {
            try
            {
                using var parent = Process.GetProcessById(parentId);
                if (!parent.WaitForExit(30000)) throw new IOException("Die bisherige Version läuft noch.");
            }
            catch (ArgumentException) { } // Already exited.
            var old = FileVersionInfo.GetVersionInfo(target);
            if (old.ProductName != "MonitorTeiler" || new Version(old.FileMajorPart, old.FileMinorPart, old.FileBuildPart) >= Current)
                throw new InvalidDataException("Die installierte Version passt nicht zum Update.");
            File.Copy(self.FullName, copy);
            File.Replace(copy, target, backup);
            replaced = true;
            using var ready = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\MonitorTeiler-" + id.ToString("N"));
            using var next = Start(target, "--updated", id.ToString("N"));
            for (int i = 0; i < 300; i++)
            {
                if (ready.WaitOne(100)) return;
                if (next.HasExited) throw new IOException("Die neue Version wurde vorzeitig beendet.");
            }
            // Never replace a running process if startup is just slow.
        }
        catch (Exception ex)
        {
            try
            {
                if (replaced) File.Replace(backup, target, null);
                if (File.Exists(target) && FileVersionInfo.GetVersionInfo(target).ProductName == "MonitorTeiler")
                    Start(target).Dispose();
            }
            catch (Exception recovery)
            {
                MessageBox.Show($"Wiederherstellung fehlgeschlagen. Sicherung unter {backup}\n{recovery.Message}", "MonitorTeiler");
            }
            MessageBox.Show($"Update fehlgeschlagen.\n{ex.Message}", "MonitorTeiler");
        }
    }

    public static async Task CompleteAsync(Guid id)
    {
        if (!EventWaitHandle.TryOpenExisting(@"Local\MonitorTeiler-" + id.ToString("N"), out var ready)) return;
        using (ready) ready.Set();
        var exe = Stage(Application.ExecutablePath, id);
        var folder = Path.GetDirectoryName(exe)!;
        for (int i = 0; i < 20; i++)
        {
            await Task.Delay(500).ConfigureAwait(false);
            try
            {
                File.Delete(exe);
                File.Delete(Path.Combine(folder, "previous.bak"));
                Directory.Delete(folder);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}

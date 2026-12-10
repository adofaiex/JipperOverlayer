using System;
using System.IO;
using System.Text;

namespace JipperOverlayer;

public static class Loader
{
    public static IModLoader Instance { get; internal set; }

    public static string ModPath => Instance?.ModPath ?? ".";
    public static void Log(string m) => Instance?.Log(m);
    public static void Warning(string m) => Instance?.Warning(m);
    public static void Error(string m) => Instance?.Error(m);

    /// <summary>原子写文本：先写 .tmp，再同卷替换目标，保留 .bak 备份。
    /// 供设置/颜色/标签等 JSON 持久化共用，避免崩溃或断电留下截断文件。</summary>
    public static void WriteAllTextAtomic(string path, string contents)
        => WriteAllTextAtomic(path, contents, preserveBackup: false);

    internal static void WriteAllTextAtomic(string path, string contents, bool preserveBackup)
    {
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string backup = preserveBackup ? null : path + ".bak";
        try
        {
            File.WriteAllText(tmp, contents ?? string.Empty, new UTF8Encoding(false));
            if (!File.Exists(path))
            {
                File.Move(tmp, path);
                return;
            }
            try { File.Replace(tmp, path, backup, true); return; }
            catch (NotSupportedException) { }
            catch (IOException) when (File.Exists(tmp) && File.Exists(path)) { }
            ReplaceByMove(tmp, path, backup);
        }
        finally { DeleteTemporaryFile(tmp); }
    }

    // Filesystems without replace support: keep both generations until the new primary is in place.
    // When recovering, backup is null: the last readable .bak must never be moved or overwritten.
    internal static void ReplaceByMove(string tmp, string path, string backup)
    {
        string displaced = tmp + ".old";
        string previous = backup ?? displaced;
        if (backup != null && File.Exists(backup)) File.Move(backup, displaced);
        try
        {
            File.Move(path, previous);
            try { File.Move(tmp, path); }
            catch
            {
                if (!File.Exists(path)) File.Move(previous, path);
                throw;
            }
        }
        catch
        {
            if (backup != null && File.Exists(displaced) && !File.Exists(backup)) File.Move(displaced, backup);
            throw;
        }
        DeleteTemporaryFile(displaced);
    }

    private static void DeleteTemporaryFile(string path)
    {
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static event Action<float> OnUpdate
    {
        add => Instance.OnUpdate += value;
        remove => Instance.OnUpdate -= value;
    }
    public static event Action<bool> OnToggle
    {
        add => Instance.OnToggle += value;
        remove => Instance.OnToggle -= value;
    }
    public static event Action OnGUI
    {
        add => Instance.OnGUI += value;
        remove => Instance.OnGUI -= value;
    }
    public static event Action OnSaveGUI
    {
        add => Instance.OnSaveGUI += value;
        remove => Instance.OnSaveGUI -= value;
    }
}

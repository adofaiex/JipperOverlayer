using System;
using System.IO;

internal static class SettingsJsonLoader
{
    internal static T Load<T>(string path, Func<string, T> readFile, Action<string, Exception> warning) where T : class
    {
        if (TryLoad(path, readFile, warning, out var value)) return value;
        return TryLoad(path + ".bak", readFile, warning, out value) ? value : null;
    }

    private static bool TryLoad<T>(string file, Func<string, T> readFile, Action<string, Exception> warning, out T value) where T : class
    {
        value = null;
        if (!File.Exists(file)) return false;
        try
        {
            value = readFile(file);
            if (value == null) throw new InvalidDataException("The settings JSON root must be an object.");
            return true;
        }
        catch (Exception e)
        {
            warning?.Invoke(file, e);
            return false;
        }
    }
}

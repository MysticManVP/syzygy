namespace Syzygy.Server;

/// <summary>The encryption keys. Kept apart from the database (SYZYGY_KEYS_DIR), a copy of the data folder alone decrypts nothing.</summary>
public static class KeyFolder
{
    public static string Default(Config cfg) => Path.Combine(cfg.DataDir, "keys");

    /// <summary>
    /// When a separate key folder is configured for the first time, moves the existing keys there, so saved sign-ins keep working.
    /// The old files are removed only after every copy has been checked. Does nothing when the new folder already has keys.
    /// </summary>
    public static void MoveOldKeys(Config cfg)
    {
        var old = Default(cfg);
        if (cfg.KeysDir is null || Path.GetFullPath(cfg.KeysDir) == Path.GetFullPath(old) || !Directory.Exists(old)) return;
        var keys = Directory.GetFiles(old, "*.xml");
        Directory.CreateDirectory(cfg.KeysDir);
        string Dest(string k) => Path.Combine(cfg.KeysDir, Path.GetFileName(k));
        if (keys.Length == 0 || Directory.GetFiles(cfg.KeysDir, "*.xml").Any(f => !keys.Any(k => Dest(k) == f))) return;
        foreach (var k in keys) File.Copy(k, Dest(k), overwrite: true);
        if (keys.All(k => File.ReadAllBytes(k).AsSpan().SequenceEqual(File.ReadAllBytes(Dest(k)))))
            foreach (var k in keys) File.Delete(k);
    }
}

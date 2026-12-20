#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.IO;
using GGFramework.Core.Persistence;
using GGFramework.Core.SecureStorage;
using UnityEngine;

static class StorageSmoke
{
    static void Require(bool ok)
    {
        if (!ok) throw new InvalidOperationException("Storage regression failed");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run()
    {
        string root = Path.Combine(Application.temporaryCachePath, "GGData-" + Guid.NewGuid().ToString("N"));
        int code = 1;
        try
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "--storage-result");
            if (index < 0) throw new ArgumentException("Missing report path");
            var path = Path.Combine(root, "slot");
            var slot = new CompareExchangeTextFile(path);
            slot.Write(null, "first");
            slot.Write("first", "second");
            Require(!slot.CompareExchange("first", "stale") && slot.Read() == "second"
                && File.ReadAllText(path + ".backup") == "first");
            File.WriteAllText(path + ".tmp", "stage");
            File.WriteAllText(Path.Combine(root, "next"), "next");
            SecureDirectory Open() => new SecureDirectory(root, "ggdata.player",
                _ => new[] { "slot", "next" }, _ => true);
            bool interrupted = false;
            using (File.Open(Path.Combine(root, "next.writer"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                try { Open().FileAt("slot").Read(); }
                catch (IOException) { interrupted = true; }
            }
            Require(interrupted && File.Exists(path + ".backup.sealed") && File.Exists(path + ".tmp.sealed"));
            var dir = Open();
            var store = dir.FileAt("slot");
            Require(store.Read() == "second" && dir.FileAt("next").Read() == "next");
            store.Write("second", "third");
            Require(slot.Read() == "second" && File.ReadAllText(path + ".backup") == "first"
                && File.ReadAllText(path + ".tmp") == "stage");
            bool conflict = false;
            try { store.Write("second", "stale"); }
            catch (IOException) { conflict = true; }
            Require(conflict && Open().FileAt("slot").Read() == "third");
            File.WriteAllLines(args[index + 1], new[] { "SUCCESS", "PASS: Stale write and backup",
                "PASS: Interrupted migration", "PASS: Preserved sidecars", "PASS: Reopen and conflict" });
            code = 0;
        }
        catch (Exception ex) { Debug.LogException(ex); }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); }
            catch (Exception ex) { Debug.LogException(ex); code = 1; }
            Application.Quit(code);
        }
    }
}
#endif

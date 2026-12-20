#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.IO;
using GGFramework.GGData.Config;
using GGFramework.Core.Persistence;
using GGFramework.Core.SecureStorage;
using UnityEngine;

static class StorageSmoke
{
    sealed class Product
    {
        public string Id { get; set; }
        public int Price { get; set; }
    }

    static void CheckConfig()
    {
        var table = new ConfigTable<Product>(x => x.Id, x => x.Price > 0 ? null : "Invalid price");
        const string good = @"{""version"":""1"",""items"":[{""id"":""potion"",""price"":20}]}";
        Require(table.TryReplace(good, out _) && table.Current.Get("potion").Price == 20);
        var first = table.Current;
        Require(!table.TryReplace(good.Replace("20", "-1"), out _) && first == table.Current);
        Require(table.TryReplace(good.Replace("20", "30"), out _) && table.Current.Get("potion").Price == 30);
    }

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
            CheckConfig();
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
                "PASS: Interrupted migration", "PASS: Preserved sidecars", "PASS: Reopen and conflict",
                "PASS: Config lookup, rejected edit and replacement" });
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

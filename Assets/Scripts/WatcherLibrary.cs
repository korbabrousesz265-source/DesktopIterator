using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

// Resolve local media lazily. Never write into the game or export files from it.
internal static class WatcherLibrary
{
    private static readonly string Local = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "PearlContent"));
    private static readonly string Streaming = Locate();
    private static AssetBundle sounds;
    private static bool attempted;

    internal static string[] PearlTitles
    {
        get
        {
            var titles = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            AddTitles(Local, titles);
            if (Streaming != null)
                AddTitles(Path.Combine(Streaming, "mods", "watcher", "pearls"), titles);
            titles.Remove("calibration_sequence");
            var result = new string[titles.Count];
            titles.CopyTo(result);
            return result;
        }
    }

    private static void AddTitles(string folder, SortedSet<string> titles)
    {
        if (!Directory.Exists(folder)) return;
        try
        {
            foreach (string path in Directory.GetFiles(folder, "*.txt", SearchOption.TopDirectoryOnly))
                titles.Add(Path.GetFileNameWithoutExtension(path));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    internal static string Script(string title)
    {
        string file = title + ".txt";
        string local = Path.Combine(Local, file);
        if (File.Exists(local)) return local;
        if (Streaming == null) return null;
        string installed = Path.Combine(Streaming, "mods", "watcher", "pearls", file);
        return File.Exists(installed) ? installed : null;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegGetValue(IntPtr key, string path, string name, uint flags,
        IntPtr type, StringBuilder value, ref uint bytes);

    private static string Locate()
    {
        string Check(string library)
        {
            if (string.IsNullOrEmpty(library)) return null;
            var folder = Path.Combine(library, "steamapps", "common", "Rain World", "RainWorld_Data", "StreamingAssets");
            return Directory.Exists(Path.Combine(folder, "mods", "watcher", "pearls")) ? folder : null;
        }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        try
        {
            var buffer = new StringBuilder(1024);
            uint length = (uint)buffer.Capacity * 2;
            string steam = RegGetValue(new IntPtr(unchecked((int)0x80000001)), @"Software\Valve\Steam",
                "SteamPath", 2, IntPtr.Zero, buffer, ref length) == 0 ? buffer.ToString() : null;
            if (!string.IsNullOrEmpty(steam))
            {
                string found = Check(steam);
                if (found != null) return found;
                var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (var line in File.ReadLines(vdf))
                    {
                        Match match = Regex.Match(line, @"^\s*""path""\s+""([^""]+)""");
                        if (!match.Success) continue;
                        found = Check(match.Groups[1].Value.Replace(@"\\", @"\"));
                        if (found != null) return found;
                    }
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
            e is System.Security.SecurityException || e is NotSupportedException) { }
        foreach (DriveInfo drive in DriveInfo.GetDrives())
            if (drive.DriveType == DriveType.Fixed)
            {
                string found = Check(Path.Combine(drive.Name, "SteamLibrary"));
                if (found != null) return found;
            }
#endif
        return null;
    }

    internal static AudioClip Sound(string id)
    {
        if (Streaming == null) return null;
        string file;
        if (id == "PearlReaderNoise")
            file = "RWTW_PearlReaderNoise_" + UnityEngine.Random.Range(1, 7);
        else if (id == "HUD_Exit_Game")
            file = "UIImpact3";
        else if (id.StartsWith("Pearl_", StringComparison.Ordinal))
            file = "RWTW_" + id.Substring("Pearl_".Length);
        else if (id == "PearlReaderNoise_LOOP" || id == "PearlReaderText_LOOP")
            file = "RWTW_" + id;
        else
            return null;
        if (file == null) return null;
        if (!attempted)
        {
            attempted = true;
            var path = Path.Combine(Streaming, "AssetBundles", "loadedsoundeffects");
            if (File.Exists(path)) sounds = AssetBundle.LoadFromFile(path);
            Application.quitting += Release;
        }
        if (sounds == null) return null;
        return sounds.LoadAsset<AudioClip>("Assets/LoadedSoundEffects/" + file + ".wav");
    }

    private static void Release()
    {
        if (sounds != null) sounds.Unload(true);
        attempted = false;
        Application.quitting -= Release;
    }
}

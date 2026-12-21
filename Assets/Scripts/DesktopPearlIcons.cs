using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

internal static class DesktopPearlIcons
{
    private static readonly List<string> shortcuts = new List<string>();
    private static bool indexed;

    internal static Texture2D Load(int number, out string key)
    {
        key = null;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (number >= 30)
        {
            IntPtr window = GetForegroundWindow();
            GetWindowThreadProcessId(window, out uint pid);
            if (pid != 0 && pid != GetCurrentProcessId())
            {
                IntPtr icon = GetClassLongPtr(window, -14);
                if (icon == IntPtr.Zero)
                    SendMessageTimeout(window, 0x7f, new IntPtr(1), IntPtr.Zero, 2, 60, out icon);
                if (icon != IntPtr.Zero)
                {
                    key = "front:" + pid;
                    Texture2D picture = RenderIcon(icon);
                    if (picture != null) return picture;
                }
            }
        }

        if (!indexed)
        {
            foreach (var folder in new[] { Environment.SpecialFolder.DesktopDirectory,
                Environment.SpecialFolder.CommonDesktopDirectory })
            {
                string path = Environment.GetFolderPath(folder);
                if (!Directory.Exists(path)) continue;
                try { shortcuts.AddRange(Directory.GetFiles(path, "*.lnk")); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            shortcuts.Sort(StringComparer.OrdinalIgnoreCase);
            // Only need the nine desktop slots. Resolve locally, without opening the shortcut.
            var targets = new List<string>();
            foreach (string link in shortcuts)
            {
                string target = ApplicationTarget(link);
                if (target != null && !targets.Contains(target)) targets.Add(target);
                if (targets.Count == 9) break;
            }
            shortcuts.Clear();
            shortcuts.AddRange(targets);
            indexed = true;
        }
        if (shortcuts.Count == 0) return null;
        int slot = (number - 21) % 9;
        string file = shortcuts[slot % shortcuts.Count];
        if (SHGetFileInfo(file, 0, out ShellInfo info, (uint)Marshal.SizeOf<ShellInfo>(), 0x100) == IntPtr.Zero ||
            info.icon == IntPtr.Zero) return null;
        try
        {
            key = "shortcut:" + (slot % shortcuts.Count);
            return RenderIcon(info.icon);
        }
        finally { DestroyIcon(info.icon); }
#else
        return null;
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct PropertyKey { public Guid format; public uint id; }

    [StructLayout(LayoutKind.Explicit, Size = 24)]
    private struct PropVariant
    {
        [FieldOffset(0)] public ushort type;
        [FieldOffset(8)] public IntPtr text;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetPropertyStoreFromParsingName(string path, IntPtr context,
        uint flags, ref Guid iid, out IPropertyStore store);
    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant value);

    private static string ApplicationTarget(string link)
    {
        // System.Link.TargetParsingPath
        var key = new PropertyKey { format = new Guid("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), id = 2 };
        Guid iid = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreFromParsingName(link, IntPtr.Zero, 0, ref iid, out var store) < 0)
            return null;
        PropVariant value = default;
        try
        {
            if (store.GetValue(ref key, out value) < 0 || value.type != 31) return null;
            string path = Marshal.PtrToStringUni(value.text);
            return path != null && path.Length > 3 && path[1] == ':' &&
                path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(path) ? path : null;
        }
        finally
        {
            PropVariantClear(ref value);
            Marshal.ReleaseComObject(store);
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellInfo
    {
        public IntPtr icon;
        public int index;
        public uint attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint size;
        public int width, height;
        public ushort planes, bits;
        public uint compression, imageSize;
        public int xResolution, yResolution;
        public uint used, important;
    }

    private static Texture2D RenderIcon(IntPtr icon)
    {
        const int size = 64;
        IntPtr dc = CreateCompatibleDC(IntPtr.Zero);
        if (dc == IntPtr.Zero) return null;
        var header = new BitmapInfo { size = 40, width = size, height = size, planes = 1, bits = 32 };
        IntPtr dib = CreateDIBSection(dc, ref header, 0, out IntPtr bits, IntPtr.Zero, 0);
        IntPtr previous = IntPtr.Zero;
        try
        {
            if (dib == IntPtr.Zero || bits == IntPtr.Zero) return null;
            previous = SelectObject(dc, dib);
            var bytes = new byte[size * size * 4];
            Marshal.Copy(bytes, 0, bits, bytes.Length);
            // Keep a transparent border for clamped samples outside the projection.
            const int inset = 4;
            if (!DrawIconEx(dc, inset, inset, icon, size - 2 * inset, size - 2 * inset, 0, IntPtr.Zero, 3)) return null;
            GdiFlush();
            Marshal.Copy(bits, bytes, 0, bytes.Length);
            bool visible = false;
            for (int i = 3; i < bytes.Length; i += 4) visible |= bytes[i] > 0;
            if (!visible) return null;
            var texture = new Texture2D(size, size, TextureFormat.BGRA32, true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixelData(bytes, 0);
            texture.Apply(true);
            return texture;
        }
        finally
        {
            if (previous != IntPtr.Zero) SelectObject(dc, previous);
            if (dib != IntPtr.Zero) DeleteObject(dib);
            DeleteDC(dc);
        }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
    [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] private static extern IntPtr GetClassLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(string path, uint attributes, out ShellInfo info, uint size, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    [DllImport("user32.dll")] private static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int width, int height, uint step, IntPtr brush, uint flags);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr item);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
#endif
}

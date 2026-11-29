using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;

namespace Terminals.Wizard
{
    internal static class ExecutableIcons
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern uint ExtractIconExW(string fileName, int index,
            [Out] IntPtr[] largeIcons, [Out] IntPtr[] smallIcons, uint count);

        [DllImport("user32.dll", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DestroyIcon(IntPtr icon);

        // Returns caller-owned icons in resource-index order. Missing files or
        // failed extraction yield no icons, rather than shifting resource indices.
        internal static Icon[] LoadSmall(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            path = Environment.ExpandEnvironmentVariables(path);
            if (!File.Exists(path)) return null;

            uint count = ExtractIconExW(path, -1, null, null, 0);
            if (count == 0 || count > int.MaxValue) return null;

            var handles = new IntPtr[(int)count];
            var icons = new Icon[handles.Length];
            bool complete = false;
            try
            {
                if (ExtractIconExW(path, 0, null, handles, count) != count)
                    return null;

                for (int i = 0; i < handles.Length; i++)
                {
                    if (handles[i] == IntPtr.Zero) return null;
                    using (Icon borrowed = Icon.FromHandle(handles[i]))
                        icons[i] = (Icon)borrowed.Clone();
                }
                complete = true;
                return icons;
            }
            finally
            {
                foreach (IntPtr handle in handles)
                    if (handle != IntPtr.Zero) DestroyIcon(handle);
                if (!complete)
                    foreach (Icon icon in icons)
                        if (icon != null) icon.Dispose();
            }
        }
    }
}

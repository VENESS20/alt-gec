using Geciver.Core.Windows;

namespace Geciver.Tests;

internal static class T
{
    public static WindowInfo W(
        long h = 1, string title = "Not Defteri", string proc = "notepad", int pid = 100, string cls = "Notepad",
        bool visible = true, bool min = false, bool cloaked = false, bool tool = false, bool app = false,
        bool owner = false, int mon = 0) =>
        new(h, title, proc, pid, cls, visible, min, cloaked, tool, app, owner, mon);

    public static List<WindowInfo> Many(int n) =>
        Enumerable.Range(1, n).Select(i => W(i, $"Pencere {i}", $"proc{i}", 100 + i)).ToList();
}

using System.IO;

namespace Rawr.Desktop.Bootstrap;

internal static class DesktopContent
{
    internal static string ResolveContentPath(string directory, string relative)
    {
        string packaged = Path.Combine(directory, "Resources", relative);
        return File.Exists(packaged) ? packaged : Path.Combine(directory, relative);
    }
}

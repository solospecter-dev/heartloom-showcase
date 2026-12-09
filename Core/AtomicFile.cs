using System.IO;
using System.Text;

namespace PixelMyth.Core
{
    /// <summary>
    /// Crash-safe text writes: write to .tmp, then swap in with the previous file kept as .bak.
    /// A power loss mid-write leaves the old file intact.
    /// </summary>
    public static class AtomicFile
    {
        public static void WriteAllText(string path, string text)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            string tmp = path + ".tmp";
            string bak = path + ".bak";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));

            if (File.Exists(path)) File.Replace(tmp, path, bak);
            else File.Move(tmp, path);
        }
    }
}

using System.IO;
using System.Runtime.CompilerServices;

namespace RSCodeEditor
{
    internal static class StringUtils
    {
        private const char WinSeparator = '\\';
        private const char UnixSeparator = '/';

        public static string NormalizePath(this string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;

            if (Path.DirectorySeparatorChar == WinSeparator)
                return path.Replace(UnixSeparator, WinSeparator);

            return path.Replace(WinSeparator, UnixSeparator);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static string EscapeXml(this string value)
        {
            if (string.IsNullOrEmpty(value))
                return value;

            return value
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&apos;");
        }
    }
}

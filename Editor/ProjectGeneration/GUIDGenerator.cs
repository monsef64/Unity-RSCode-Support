using System.Security.Cryptography;
using System.Text;

namespace RSCodeEditor
{
    public interface IGUIDGenerator
    {
        string ProjectGuid(string projectName, string assemblyName);
        string SolutionGuid(string projectName, string extension);
    }

    public class GUIDProvider : IGUIDGenerator
    {
        public string ProjectGuid(string projectName, string assemblyName)
        {
            return ComputeGuidHashFor(projectName + assemblyName);
        }

        public string SolutionGuid(string projectName, string extension)
        {
            return ComputeGuidHashFor(projectName + "salt" + extension);
        }

        private static string ComputeGuidHashFor(string input)
        {
            using (var md5 = MD5.Create())
            {
                var hash = md5.ComputeHash(Encoding.Default.GetBytes(input));
                return HashAsGuid(HashToString(hash));
            }
        }

        private static string HashAsGuid(string hash)
        {
            var guid = hash.Substring(0, 8) + "-" +
                       hash.Substring(8, 4) + "-" +
                       hash.Substring(12, 4) + "-" +
                       hash.Substring(16, 4) + "-" +
                       hash.Substring(20, 12);
            return guid.ToUpperInvariant();
        }

        private static string HashToString(byte[] bs)
        {
            var sb = new StringBuilder(bs.Length * 2);
            foreach (byte b in bs)
            {
                sb.Append(b.ToString("x2"));
            }
            return sb.ToString();
        }
    }
}

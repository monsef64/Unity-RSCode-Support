using System.IO;
using System.Text;

namespace RSCodeEditor
{
    public interface IFileIO
    {
        bool Exists(string fileName);
        string ReadAllText(string fileName);
        void WriteAllText(string fileName, string content);
        string EscapedRelativePathFor(string file, string projectDirectory);
    }

    public class FileIOProvider : IFileIO
    {
        public bool Exists(string fileName)
        {
            return File.Exists(fileName);
        }

        public string ReadAllText(string fileName)
        {
            return File.ReadAllText(fileName);
        }

        public void WriteAllText(string fileName, string content)
        {
            File.WriteAllText(fileName, content, Encoding.UTF8);
        }

        public string EscapedRelativePathFor(string file, string projectDirectory)
        {
            var projectDir = Path.GetFullPath(projectDirectory);
            var fullFilePath = Path.GetFullPath(file);

            if (!projectDir.EndsWith(Path.DirectorySeparatorChar.ToString()))
            {
                projectDir += Path.DirectorySeparatorChar;
            }

            string path = fullFilePath.StartsWith(projectDir, System.StringComparison.OrdinalIgnoreCase)
                ? fullFilePath.Substring(projectDir.Length)
                : fullFilePath;

            return path.Replace('/', '\\');
        }
    }
}

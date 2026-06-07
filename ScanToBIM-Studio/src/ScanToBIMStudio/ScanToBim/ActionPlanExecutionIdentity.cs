using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ScanToBIMStudio.ScanToBim
{
    public static class ActionPlanExecutionIdentity
    {
        public static string ComputeFile(string path)
        {
            using (var stream = File.OpenRead(path))
            using (var sha256 = SHA256.Create())
            {
                return ToLowerHex(sha256.ComputeHash(stream));
            }
        }

        public static string ComputeBytes(byte[] bytes)
        {
            using (var sha256 = SHA256.Create())
            {
                return ToLowerHex(sha256.ComputeHash(bytes));
            }
        }

        private static string ToLowerHex(byte[] digest)
        {
            var builder = new StringBuilder(digest.Length * 2);
            foreach (byte value in digest)
            {
                builder.Append(value.ToString("x2"));
            }
            return builder.ToString();
        }
    }
}


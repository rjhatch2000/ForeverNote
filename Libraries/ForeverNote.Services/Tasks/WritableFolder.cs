using ForeverNote.Core.Extensions;
using System;
using System.IO;
using System.Threading.Tasks;

namespace ForeverNote.Services.Tasks
{
    /// <summary>
    /// A folder outside of the app that someone entered
    /// </summary>
    public static class WritableFolder
    {
        /// <summary>
        /// Makes the folder if it doesn't exist, and tries to write in it
        /// </summary>
        /// <returns>The folder, or what is wrong with it. Both are null when nothing was entered.</returns>
        public static async Task<(string Folder, string Error)> Prepare(string folder)
        {
            // Copy as path in Windows puts quotes around it
            folder = folder?.Trim().Trim('"').Trim();
            if (string.IsNullOrEmpty(folder))
                return (null, null);

            if (!Path.IsPathFullyQualified(folder))
                return (null, "Enter the whole path of the folder, including the drive.");

            try
            {
                folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
                if (IsInside(folder, CommonPath.BaseDirectory))
                    return (null, "Choose a folder outside of the app.");

                _ = Directory.CreateDirectory(folder);
                var testFile = Path.Combine(folder, $"ForeverNote-{Guid.NewGuid()}.tmp");
                await using (new FileStream(testFile, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.DeleteOnClose))
                {
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return (null, $"The app can't write in this folder. {exception.Message}");
            }

            return (folder, null);
        }

        public static bool IsSame(string folder, string other)
        {
            return folder != null && string.Equals(folder, other, StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsInside(string folder, string parent)
        {
            var path = Path.GetRelativePath(parent, folder);
            return path == "." || !Path.IsPathRooted(path) && path != ".." && !path.StartsWith(".." + Path.DirectorySeparatorChar);
        }
    }
}

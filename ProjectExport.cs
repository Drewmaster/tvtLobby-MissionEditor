using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TvtLobby.MissionEditor
{
    public sealed partial class EditorWindow
    {
        private async Task ExportProject()
        {
            if (!exportProject.Enabled || busy || saving || view == null) return;
            string root = view.AddonRoot, worldPath = view.WorldPath;
            try
            {
                string output = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "tvtLobby Exports");
                string message = "Apply edits and save the current mission and world?\n\n" +
                    "The ZIP includes all saved missions, assets and scripts in this project.\n" + root +
                    "\n\nIt will be saved locally in\n" + output + "\n\nReview the ZIP before uploading it.";
                if (MessageBox.Show(this, message, "Export project", MessageBoxButtons.OKCancel,
                    MessageBoxIcon.Question) != DialogResult.OK) return;
                if (!await SaveMission() || IsDisposed) return;
                if (view.AddonRoot != root || view.WorldPath != worldPath || view.Pending != 0 ||
                    view.SaveRecoveryPending || conflict || PendingEdits().Count != 0)
                    throw new IOException("The project changed or still has unsaved edits. Refresh and save before exporting.");

                busy = true;
                UpdateActions();
                status.Text = "Creating project ZIP…";
                string header = view.HeaderPath;
                string zip = await Task.Run(() => ProjectExport.Create(root, header, output));
                if (IsDisposed) return;
                status.Text = "Project exported to " + zip;
                try { Process.Start("explorer.exe", "/select,\"" + zip + "\""); }
                catch (Exception) { MessageBox.Show(this, status.Text, "Project exported"); }
            }
            catch (Exception e)
            {
                if (IsDisposed) return;
                status.Text = "Export stopped. " + e.Message;
                MessageBox.Show(this, status.Text, "Export project", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally { busy = false; if (!IsDisposed) UpdateActions(); }
        }
    }

    internal static class ProjectExport
    {
        // Match the website's Workbench project importer, including forward slashes in ZIP paths.
        const long MB = 1024L * 1024;
        static readonly HashSet<string> SkipExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            ".rdb", ".log", ".tmp", ".bak", ".zip", ".7z", ".rar", ".pak", ".tvtmission",
            ".exe", ".dll", ".pdb", ".pfx", ".pem", ".key"
        };
        static IEnumerable<FileInfo> Files(DirectoryInfo folder)
        {
            foreach (FileSystemInfo item in folder.EnumerateFileSystemInfos())
            {
                if (item.Name.StartsWith(".", StringComparison.Ordinal) || item.Name.EndsWith("~") ||
                    (item.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Export requires local files. Check the link or cloud file at " + item.FullName);
                var directory = item as DirectoryInfo;
                if (directory != null)
                {
                    foreach (FileInfo child in Files(directory)) yield return child;
                }
                else if (!SkipExtensions.Contains(item.Extension)) yield return (FileInfo)item;
            }
        }

        internal static string Create(string root, string header, string output)
        {
            if (String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root) || String.IsNullOrWhiteSpace(header))
                throw new IOException("Open a saved Workbench mission first.");
            var project = new DirectoryInfo(root.TrimEnd('\\', '/'));
            string prefix = project.FullName + Path.DirectorySeparatorChar;
            if (project.Parent == null || !project.Exists || File.Exists(Path.Combine(prefix, "data.pak")) ||
                (project.Attributes & FileAttributes.ReparsePoint) != 0 || project.GetFiles("*.gproj").Length != 1)
                throw new IOException("Open the source project with one .gproj file in its root folder.");
            if ((Path.GetFullPath(output) + Path.DirectorySeparatorChar).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new IOException("The export folder must be outside the project.");

            var entries = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            foreach (FileInfo file in Files(project))
            {
                string name = file.FullName.Substring(prefix.Length).Replace('\\', '/');
                if (name.Length > 240) throw new IOException("Shorten this path to 240 characters or less. " + name);
                if (file.Extension.Equals(".gproj", StringComparison.OrdinalIgnoreCase) && name.Contains("/"))
                    throw new IOException("Move this nested project out of the addon before exporting. " + name);
                total += file.Length;
                if (total > 512 * MB || entries.Count >= 10000)
                    throw new IOException("The website accepts up to 10,000 files and 512 MB before compression.");
                entries.Add(name.Normalize(), file);
            }
            string scenario = header.Substring(header.IndexOf('}') + 1).Replace('\\', '/').TrimStart('/');
            if (!entries.ContainsKey(scenario.Normalize()))
                throw new IOException("The saved mission header is missing from this project. " + scenario);

            Directory.CreateDirectory(output);
            string temp = Path.Combine(output, Guid.NewGuid().ToString("N") + ".tmp");
            string stem = Path.Combine(output, project.Name + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            string destination = stem + ".zip";
            for (int i = 2; File.Exists(destination); i++) destination = stem + "-" + i + ".zip";
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, false, Encoding.UTF8))
                {
                    foreach (var item in entries)
                    {
                        FileInfo source = item.Value;
                        using (var input = source.Open(FileMode.Open, FileAccess.Read, FileShare.Read))
                        using (var target = archive.CreateEntry(item.Key, CompressionLevel.Optimal).Open())
                        {
                            if (input.Length != source.Length || File.GetLastWriteTimeUtc(source.FullName) != source.LastWriteTimeUtc)
                                throw new IOException("A file changed during export. Try again. " + item.Key);
                            input.CopyTo(target);
                        }
                    }
                }
                if (new FileInfo(temp).Length > 128 * MB)
                    throw new IOException("The ZIP exceeds the website's 128 MB limit.");
                File.Move(temp, destination);
                return destination;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}

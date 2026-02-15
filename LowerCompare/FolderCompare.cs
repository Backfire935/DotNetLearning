using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace LowerCompare
{
    public enum FileDiffStatus { LeftOnly, RightOnly, Different, Same }

    public sealed class FileDiffItem
    {
        public string RelativePath { get; init; } = "";
        public FileDiffStatus Status { get; init; }
        public long? LeftSize { get; init; }
        public long? RightSize { get; init; }
        public string LeftFullPath { get; init; } = "";
        public string RightFullPath { get; init; } = "";
        public bool IsText { get; init; }
    }

    public static class FolderCompare
    {
        private static readonly HashSet<string> TextExts = new(StringComparer.OrdinalIgnoreCase)
        {
            ".txt",".md",".json",".xml",".csv",".ini",".conf",".cfg",".yml",".yaml",
            ".cs",".csproj",".sln",".vb",".fs",".cpp",".cc",".c",".h",".hpp",
            ".java",".kt",".py",".js",".ts",".tsx",".jsx",".css",".html",".htm",
            ".bat",".cmd",".ps1",".sh",".toml",".gradle",".properties"
        };

        public static List<FileDiffItem> Compare(string leftDir, string rightDir)
        {
            var leftFiles = EnumerateFiles(leftDir);
            var rightFiles = EnumerateFiles(rightDir);

            var allKeys = new HashSet<string>(leftFiles.Keys, StringComparer.OrdinalIgnoreCase);
            allKeys.UnionWith(rightFiles.Keys);

            var result = new List<FileDiffItem>();

            foreach (var rel in allKeys.OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
            {
                leftFiles.TryGetValue(rel, out var lf);
                rightFiles.TryGetValue(rel, out var rf);

                if (lf == null)
                {
                    result.Add(new FileDiffItem
                    {
                        RelativePath = rel,
                        Status = FileDiffStatus.RightOnly,
                        RightSize = rf!.Length,
                        RightFullPath = rf.FullName,
                        IsText = IsTextFile(rel)
                    });
                }
                else if (rf == null)
                {
                    result.Add(new FileDiffItem
                    {
                        RelativePath = rel,
                        Status = FileDiffStatus.LeftOnly,
                        LeftSize = lf.Length,
                        LeftFullPath = lf.FullName,
                        IsText = IsTextFile(rel)
                    });
                }
                else
                {
                    // both exist
                    FileDiffStatus status;
                    if (lf.Length != rf.Length)
                    {
                        status = FileDiffStatus.Different;
                    }
                    else
                    {
                        // same size, compare hash
                        var same = FileHashEquals(lf.FullName, rf.FullName);
                        status = same ? FileDiffStatus.Same : FileDiffStatus.Different;
                    }

                    result.Add(new FileDiffItem
                    {
                        RelativePath = rel,
                        Status = status,
                        LeftSize = lf.Length,
                        RightSize = rf.Length,
                        LeftFullPath = lf.FullName,
                        RightFullPath = rf.FullName,
                        IsText = IsTextFile(rel)
                    });
                }
            }

            return result;
        }

        private static Dictionary<string, FileInfo> EnumerateFiles(string dir)
        {
            var root = new DirectoryInfo(dir);
            var dict = new Dictionary<string, FileInfo>(StringComparer.OrdinalIgnoreCase);
            foreach (var fi in root.EnumerateFiles("*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(dir, fi.FullName);
                // normalize separators
                rel = rel.Replace(Path.DirectorySeparatorChar, '/');
                dict[rel] = fi;
            }
            return dict;
        }

        private static bool FileHashEquals(string path1, string path2)
        {
            using var sha = SHA256.Create();
            using var fs1 = File.OpenRead(path1);
            using var fs2 = File.OpenRead(path2);
            var h1 = sha.ComputeHash(fs1);
            var h2 = sha.ComputeHash(fs2);
            return h1.AsSpan().SequenceEqual(h2);
        }

        private static bool IsTextFile(string relativePath)
            => TextExts.Contains(Path.GetExtension(relativePath) ?? "");
    }
}

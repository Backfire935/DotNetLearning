using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace LowerCompare
{
    public enum Granularity { Char, Word, Line }
    public enum BlockKind { Insert, Delete, Replace }

    public sealed class DiffOptions
    {
        public Granularity Granularity { get; set; } = Granularity.Char;
        public bool IgnoreWhitespace { get; set; }
        public bool IgnoreCase { get; set; }
        public bool IgnorePunctuation { get; set; }
    }

    public sealed class DiffBlock
    {
        public BlockKind Kind { get; init; }
        public string LeftRange { get; init; } = "";
        public string RightRange { get; init; } = "";
        public string LeftSnippet { get; init; } = "";
        public string RightSnippet { get; init; } = "";
        public string Context { get; init; } = "";
    }

    public sealed class DiffResult
    {
        public List<(int start, int length)> LeftHighlights { get; } = new();
        public List<(int start, int length)> RightHighlights { get; } = new();
        public List<DiffBlock> Blocks { get; } = new();

        public int Inserts { get; internal set; }
        public int Deletes { get; internal set; }
        public int Replaces { get; internal set; }
    }

    internal readonly record struct Token(string Value, int Start, int Length);

    public sealed class DiffEngine
    {
        private readonly DiffOptions _opt;

        public DiffEngine(DiffOptions options) => _opt = options;

        public DiffResult Compare(string left, string right)
        {
            var (aTokens, aMap) = Tokenize(left, side: 'L');
            var (bTokens, bMap) = Tokenize(right, side: 'R');

            var eqPairs = Lcs(aTokens.Select(t => t.Value), bTokens.Select(t => t.Value));

            // Build ops
            var res = new DiffResult();
            int ai = 0, bi = 0;
            foreach (var (i, j, len) in eqPairs)
            {
                // pending diffs before this equal block
                AddOps(ai, i, bi, j, aTokens, bTokens, left, right, res);

                // skip equal block
                ai = i + len;
                bi = j + len;
            }
            // tail
            AddOps(ai, aTokens.Count, bi, bTokens.Count, aTokens, bTokens, left, right, res);

            return res;
        }

        private void AddOps(int ai, int aiEnd, int bi, int biEnd,
            List<Token> aTokens, List<Token> bTokens, string left, string right, DiffResult res)
        {
            int delCount = aiEnd - ai;
            int insCount = biEnd - bi;

            if (delCount == 0 && insCount == 0) return;

            // classify
            if (delCount > 0 && insCount == 0)
            {
                // delete
                var (s, l) = SpanFromTokens(aTokens, ai, aiEnd);
                res.LeftHighlights.Add((s, l));
                res.RightHighlights.Add((FindNeighborIndex(bTokens, bi), 0)); // keep pairs aligned
                res.Blocks.Add(BuildBlock(BlockKind.Delete, left, right, s, l, 0, 0));
                res.Deletes++;
            }
            else if (delCount == 0 && insCount > 0)
            {
                // insert
                var (sR, lR) = SpanFromTokens(bTokens, bi, biEnd);
                res.RightHighlights.Add((sR, lR));
                res.LeftHighlights.Add((FindNeighborIndex(aTokens, ai), 0));
                res.Blocks.Add(BuildBlock(BlockKind.Insert, left, right, 0, 0, sR, lR));
                res.Inserts++;
            }
            else
            {
                // replace
                var (sL, lL) = SpanFromTokens(aTokens, ai, aiEnd);
                var (sR, lR) = SpanFromTokens(bTokens, bi, biEnd);
                res.LeftHighlights.Add((sL, lL));
                res.RightHighlights.Add((sR, lR));
                res.Blocks.Add(BuildBlock(BlockKind.Replace, left, right, sL, lL, sR, lR));
                res.Replaces++;
            }
        }

        private static (int start, int length) SpanFromTokens(List<Token> tokens, int startIdx, int endIdx)
        {
            if (endIdx <= startIdx) return (0, 0);
            var start = tokens[startIdx].Start;
            var endTok = tokens[endIdx - 1];
            int end = endTok.Start + endTok.Length;
            return (start, Math.Max(0, end - start));
        }

        private static int FindNeighborIndex(List<Token> tokens, int idx)
        {
            if (tokens.Count == 0) return 0;
            if (idx < tokens.Count) return tokens[idx].Start;
            return tokens[^1].Start + tokens[^1].Length;
        }

        private DiffBlock BuildBlock(BlockKind kind, string left, string right,
            int lStart, int lLen, int rStart, int rLen)
        {
            string leftSnippet = lLen > 0 ? SafeSnippet(left, lStart, lLen) : "";
            string rightSnippet = rLen > 0 ? SafeSnippet(right, rStart, rLen) : "";

            // Context: show around left area preferentially
            string ctx = "";
            if (lLen > 0)
            {
                int ctxStart = Math.Max(0, lStart - 20);
                int ctxLen = Math.Min(left.Length - ctxStart, lLen + 40);
                ctx = left.Substring(ctxStart, ctxLen).Replace("\r", "").Replace("\n", "⏎");
            }
            else if (rLen > 0)
            {
                int ctxStart = Math.Max(0, rStart - 20);
                int ctxLen = Math.Min(right.Length - ctxStart, rLen + 40);
                ctx = right.Substring(ctxStart, ctxLen).Replace("\r", "").Replace("\n", "⏎");
            }

            var lRange = lLen > 0 ? $"{lStart}..{lStart + lLen}" : "-";
            var rRange = rLen > 0 ? $"{rStart}..{rStart + rLen}" : "-";

            return new DiffBlock
            {
                Kind = kind,
                LeftRange = lRange,
                RightRange = rRange,
                LeftSnippet = leftSnippet,
                RightSnippet = rightSnippet,
                Context = ctx
            };
        }

        private static string SafeSnippet(string s, int start, int len)
        {
            len = Math.Min(len, 300);
            var frag = s.Substring(start, Math.Min(len, s.Length - start));
            frag = frag.Replace("\r", "").Replace("\n", "⏎");
            if (frag.Length > 280) frag = frag[..280] + "…";
            return frag;
        }

        /// <summary> Tokenize with original indices preserved; ignores applied by skipping token creation (whitespace/punc). </summary>
        private (List<Token> tokens, int[] map) Tokenize(string text, char side)
        {
            var tokens = new List<Token>();

            if (_opt.Granularity == Granularity.Line)
            {
                int idx = 0;
                foreach (var line in SplitLinesWithEndings(text))
                {
                    bool skip = _opt.IgnoreWhitespace && string.IsNullOrWhiteSpace(line);
                    if (!skip)
                    {
                        string value = Normalize(line);
                        if (_opt.IgnoreCase) value = value.ToLowerInvariant();
                        tokens.Add(new Token(value, idx, line.Length));
                    }
                    idx += line.Length;
                }
                return (tokens, Array.Empty<int>());
            }

            if (_opt.Granularity == Granularity.Word)
            {
                var rx = new Regex(@"\S+", RegexOptions.Multiline);
                foreach (Match m in rx.Matches(text))
                {
                    var raw = m.Value;
                    if (_opt.IgnorePunctuation) raw = new string(raw.Where(c => !char.IsPunctuation(c)).ToArray());
                    if (_opt.IgnoreWhitespace && string.IsNullOrWhiteSpace(raw)) continue;
                    if (raw.Length == 0) continue;

                    var value = Normalize(raw);
                    if (_opt.IgnoreCase) value = value.ToLowerInvariant();
                    tokens.Add(new Token(value, m.Index, m.Length));
                }
                return (tokens, Array.Empty<int>());
            }

            // Char granularity
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (_opt.IgnoreWhitespace && char.IsWhiteSpace(c)) continue;
                if (_opt.IgnorePunctuation && char.IsPunctuation(c)) continue;

                string v = c.ToString();
                if (_opt.IgnoreCase) v = v.ToLowerInvariant();
                tokens.Add(new Token(v, i, 1));
            }
            return (tokens, Array.Empty<int>());
        }

        private static IEnumerable<string> SplitLinesWithEndings(string s)
        {
            int i = 0, start = 0;
            while (i < s.Length)
            {
                if (s[i] == '\r' || s[i] == '\n')
                {
                    if (i + 1 < s.Length && s[i] == '\r' && s[i + 1] == '\n') i++;
                    int end = i + 1;
                    yield return s.Substring(start, end - start);
                    start = end;
                }
                i++;
            }
            if (start < s.Length)
                yield return s[start..];
        }

        private string Normalize(string s)
        {
            if (_opt.IgnoreWhitespace)
            {
                // collapse all whitespace into single space
                s = Regex.Replace(s, @"\s+", " ");
            }
            if (_opt.IgnorePunctuation)
            {
                s = new string(s.Where(c => !char.IsPunctuation(c)).ToArray());
            }
            return s;
        }

        /// <summary>LCS returning list of equal blocks as tuples (iStartA, iStartB, length). Greedy, non-overlapping.</summary>
        private static List<(int i, int j, int len)> Lcs(IEnumerable<string> a, IEnumerable<string> b)
        {
            var A = a.ToArray();
            var B = b.ToArray();
            int n = A.Length, m = B.Length;
            var dp = new int[n + 1, m + 1];

            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    dp[i, j] = A[i] == B[j] ? dp[i + 1, j + 1] + 1 : Math.Max(dp[i + 1, j], dp[i, j + 1]);

            // backtrack to blocks
            var blocks = new List<(int i, int j, int len)>();
            int x = 0, y = 0;
            while (x < n && y < m)
            {
                if (A[x] == B[y])
                {
                    int i0 = x, j0 = y, len = 0;
                    while (x < n && y < m && A[x] == B[y]) { x++; y++; len++; }
                    blocks.Add((i0, j0, len));
                }
                else if (dp[x + 1, y] >= dp[x, y + 1]) x++;
                else y++;
            }
            return blocks;
        }
    }
}

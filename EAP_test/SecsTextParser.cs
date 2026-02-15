using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EAP_test
{
    // ======== Public Models ========

    public sealed class SecsMessage
    {
        public int Stream { get; set; }
        public int Function { get; set; }
        public string? Label { get; set; }     // 如 "S16F9Unknown"
        public string? Title { get; set; }     // 如 "'s16F9'"
        public SecsItem? Root { get; set; }

        public override string ToString()
            => $"S{Stream}F{Function} {Label ?? ""} {Title ?? ""}".Trim();
    }

    public abstract class SecsItem
    {
        public abstract string SecsType { get; }
        public abstract string Describe(bool compact = false);
    }

    public sealed class SecsList : SecsItem
    {
        public override string SecsType => "L";
        public List<SecsItem> Items { get; } = new();
        public override string Describe(bool compact = false)
        {
            var sep = compact ? " " : "\n";
            var sb = new StringBuilder();
            sb.Append("<L[").Append(Items.Count).Append("]");
            if (!compact) sb.Append(sep);
            for (int i = 0; i < Items.Count; i++)
            {
                var child = Items[i].Describe(compact);
                if (!compact && child.IndexOf('\n') >= 0)
                {
                    // 缩进
                    child = string.Join("\n", child.Split('\n').Select((l) => "  " + l));
                }
                sb.Append(child);
                if (!compact) sb.Append(sep);
            }
            sb.Append(">");
            return sb.ToString();
        }
    }

    public sealed class SecsAscii : SecsItem
    {
        public override string SecsType => "A";
        public string Value { get; set; } = "";
        public override string Describe(bool compact = false)
            => $"<A[{Value.Length}] '{Value}'>";
    }

    public sealed class SecsBinary : SecsItem
    {
        public override string SecsType => "B";
        public byte[] Data { get; set; } = Array.Empty<byte>();
        public override string Describe(bool compact = false)
            => $"<B[{Data.Length}] {string.Join(" ", Data.Select(b => b.ToString()))}>";
    }

    public sealed class SecsArray<T> : SecsItem where T : struct, IConvertible
    {
        public string TypeCode { get; }
        public List<T> Values { get; } = new();
        public SecsArray(string typeCode) => TypeCode = typeCode;
        public override string SecsType => TypeCode;

        public override string Describe(bool compact = false)
            => $"<{TypeCode}[{Values.Count}] {string.Join(" ", Values)}>";
    }

    // ======== Parser Entry ========

    public static class SecsTextParser
    {
        public static SecsMessage ParseMessage(string text)
        {
            var tokenizer = new Tokenizer(text);
            var p = new Parser(tokenizer);

            // 可选的头部：SxxFyySomething:'title'
            // 允许几种变体：S16F9Unknown:'s16F9' 或 S16F9:'s16F9' 或 S16F9
            var msg = new SecsMessage();
            p.TryParseHeader(msg);

            // 主体：一个根项（通常是 <L[...] ...> ）
            msg.Root = p.ParseItem();

            p.MustBeEnd();
            return msg;
        }

        // ======== Tokenizer ========

        private enum TokKind
        {
            EOF,
            Ident,          // 标识符：字母/数字/下划线（用于类型码 L A U4 等 & 头部标签）
            Integer,        // 纯整数字符串（支持负号）
            Float,          // 带小数或科学计数
            String,         // '...'
            Sym             // 单字符符号：< > [ ] : ' , 之类
        }

        private sealed class Token
        {
            public TokKind Kind;
            public string Text = "";
            public int Pos;
            public override string ToString() => $"{Kind}:{Text}";
        }

        private sealed class Tokenizer
        {
            private readonly string _s;
            private int _i;

            public Tokenizer(string s) { _s = s; _i = 0; }

            public Token Next()
            {
                SkipWs();
                if (_i >= _s.Length) return new Token { Kind = TokKind.EOF, Text = "", Pos = _i };

                char c = _s[_i];

                // String: single-quoted '...'
                if (c == '\'')
                    return ScanString();

                // Symbols
                if ("<>[],:".IndexOf(c) >= 0)
                {
                    _i++;
                    return new Token { Kind = TokKind.Sym, Text = c.ToString(), Pos = _i - 1 };
                }

                // Number (int/float)
                if (char.IsDigit(c) || c == '-' || c == '+')
                {
                    // Try float pattern
                    int start = _i;
                    bool seenDot = false, seenExp = false;
                    int j = _i;

                    // allow +/-
                    if (_s[j] == '+' || _s[j] == '-') j++;

                    while (j < _s.Length)
                    {
                        char ch = _s[j];
                        if (char.IsDigit(ch)) { j++; continue; }
                        if (!seenDot && ch == '.') { seenDot = true; j++; continue; }
                        if (!seenExp && (ch == 'e' || ch == 'E'))
                        {
                            seenExp = true; j++;
                            if (j < _s.Length && (_s[j] == '+' || _s[j] == '-')) j++;
                            continue;
                        }
                        break;
                    }

                    string num = _s.Substring(start, j - start);
                    _i = j;

                    if (seenDot || seenExp) return new Token { Kind = TokKind.Float, Text = num, Pos = start };
                    return new Token { Kind = TokKind.Integer, Text = num, Pos = start };
                }

                // Identifier: letters/digits/_ 也允许大小写混合，如 U4、F8、S16F9Unknown
                if (char.IsLetter(c) || c == '_')
                {
                    int start = _i;
                    _i++;
                    while (_i < _s.Length && (char.IsLetterOrDigit(_s[_i]) || _s[_i] == '_'))
                        _i++;
                    string id = _s.Substring(start, _i - start);
                    return new Token { Kind = TokKind.Ident, Text = id, Pos = start };
                }

                // 其他：当做符号
                _i++;
                return new Token { Kind = TokKind.Sym, Text = c.ToString(), Pos = _i - 1 };
            }

            public Token Peek()
            {
                int save = _i;
                var t = Next();
                _i = save;
                return t;
            }

            private void SkipWs()
            {
                while (_i < _s.Length)
                {
                    char c = _s[_i];
                    if (char.IsWhiteSpace(c)) { _i++; continue; }
                    // 跳过 C++ 风格注释 //... 或 #...
                    if (c == '/' && _i + 1 < _s.Length && _s[_i + 1] == '/')
                    {
                        _i += 2;
                        while (_i < _s.Length && _s[_i] != '\n') _i++;
                        continue;
                    }
                    if (c == '#')
                    {
                        while (_i < _s.Length && _s[_i] != '\n') _i++;
                        continue;
                    }
                    break;
                }
            }

            private Token ScanString()
            {
                int start = _i;
                _i++; // skip '
                var sb = new StringBuilder();
                while (_i < _s.Length)
                {
                    char c = _s[_i++];
                    if (c == '\'') break;
                    if (c == '\\' && _i < _s.Length)
                    {
                        char n = _s[_i++];
                        // 支持常见转义：\' \\ \n \r \t
                        switch (n)
                        {
                            case '\'': sb.Append('\''); break;
                            case '\\': sb.Append('\\'); break;
                            case 'n': sb.Append('\n'); break;
                            case 'r': sb.Append('\r'); break;
                            case 't': sb.Append('\t'); break;
                            default: sb.Append(n); break;
                        }
                    }
                    else sb.Append(c);
                }
                return new Token { Kind = TokKind.String, Text = sb.ToString(), Pos = start };
            }
        }

        // ======== Recursive Descent Parser ========

        private sealed class Parser
        {
            private readonly Tokenizer _tk;
            private Token _look;

            public Parser(Tokenizer tk)
            {
                _tk = tk;
                _look = _tk.Next();
            }

            private void Next() => _look = _tk.Next();

            private bool Is(TokKind k, string? text = null)
                => _look.Kind == k && (text == null || _look.Text == text);

            private Token Expect(TokKind k, string? text = null)
            {
                if (!Is(k, text))
                    throw new FormatException($"Unexpected token {_look}, expect {k}{(text != null ? " '" + text + "'" : "")}");
                var t = _look;
                Next();
                return t;
            }

            public void MustBeEnd()
            {
                // 允许末尾有空格/注释；这里如果不是 EOF，仍然报错
                if (_look.Kind != TokKind.EOF)
                    throw new FormatException($"Trailing content at position {_look.Pos}: '{_look.Text}'");
            }

            public void TryParseHeader(SecsMessage msg)
            {
                // 头部可能是： S16F9Unknown:'s16F9' 或 S16F9:'s16F9' 或 S16F9
                // 我们读取直到遇到 '<' 为止的部分，进行解析。
                var stash = new List<Token>();
                while (!Is(TokKind.Sym, "<") && _look.Kind != TokKind.EOF)
                {
                    stash.Add(_look);
                    Next();
                }

                if (stash.Count == 0) return;

                // 合并成一个简单字符串，尝试找 SxxFyy
                string head = string.Join("", stash.Select(t => t.Text));
                // 提取 S(\d+)F(\d+)
                int sIdx = head.IndexOf('S');
                int fIdx = head.IndexOf('F');
                if (sIdx >= 0 && fIdx > sIdx)
                {
                    var sNum = new string(head.Skip(sIdx + 1).TakeWhile(char.IsDigit).ToArray());
                    var fNum = new string(head.Skip(fIdx + 1).TakeWhile(char.IsDigit).ToArray());
                    if (int.TryParse(sNum, out var s)) msg.Stream = s;
                    if (int.TryParse(fNum, out var f)) msg.Function = f;
                }

                // Label 是第一个连续的 Identifier 串
                var labelTok = stash.FirstOrDefault(t => t.Kind == TokKind.Ident);
                if (labelTok != null) msg.Label = labelTok.Text;

                // Title 如果存在形如 '...'
                var titleTok = stash.FirstOrDefault(t => t.Kind == TokKind.String);
                if (titleTok != null) msg.Title = titleTok.Text;
            }

            public SecsItem ParseItem()
            {
                Expect(TokKind.Sym, "<");

                // Type code: Ident, e.g., L / A / U4 / I4 / F8 / B
                string type = Expect(TokKind.Ident).Text;

                // Optional: [count]
                int? count = null;
                if (Is(TokKind.Sym, "["))
                {
                    Next();
                    // count 可能是整形
                    if (Is(TokKind.Integer))
                    {
                        count = int.Parse(Expect(TokKind.Integer).Text, CultureInfo.InvariantCulture);
                    }
                    Expect(TokKind.Sym, "]");
                }

                SecsItem result;

                if (string.Equals(type, "L", StringComparison.OrdinalIgnoreCase))
                {
                    var list = new SecsList();
                    // 列表中是紧随其后的子项，直到遇到 '>'
                    // 但常见转储在 '>' 之前会换行。我们逐个尝试解析子项，遇到 '>' 结束。
                    while (!Is(TokKind.Sym, ">"))
                    {
                        // 容忍某些逗号
                        if (Is(TokKind.Sym, ","))
                        {
                            Next();
                            continue;
                        }

                        if (Is(TokKind.Sym, "<"))
                        {
                            var child = ParseItem();
                            list.Items.Add(child);
                            continue;
                        }

                        // 可能是换行/注释被 tokenizer 吃掉了；若遇到其他内容说明格式异常
                        if (Is(TokKind.EOF))
                            throw new FormatException("Unexpected EOF in list.");
                        // 容错：跳过意外 token
                        Next();
                    }
                    Expect(TokKind.Sym, ">");
                    result = list;
                }
                else if (string.Equals(type, "A", StringComparison.OrdinalIgnoreCase))
                {
                    // <A[n] 'string'>
                    string str = "";
                    if (Is(TokKind.String))
                        str = Expect(TokKind.String).Text;
                    Expect(TokKind.Sym, ">");
                    result = new SecsAscii { Value = str };
                }
                else if (string.Equals(type, "B", StringComparison.OrdinalIgnoreCase))
                {
                    var bytes = new List<byte>();
                    while (!Is(TokKind.Sym, ">"))
                    {
                        if (Is(TokKind.Integer))
                        {
                            var v = int.Parse(Expect(TokKind.Integer).Text, CultureInfo.InvariantCulture);
                            if (v < 0 || v > 255) throw new FormatException("Byte out of range for B type.");
                            bytes.Add((byte)v);
                        }
                        else if (Is(TokKind.Sym, ","))
                        {
                            Next();
                        }
                        else
                        {
                            // 容错地跳过意外 token
                            if (Is(TokKind.EOF)) throw new FormatException("Unexpected EOF in B item.");
                            Next();
                        }
                    }
                    Expect(TokKind.Sym, ">");
                    result = new SecsBinary { Data = bytes.ToArray() };
                }
                else
                {
                    // 数字数组或浮点数组
                    var arr = ParseNumericArray(type);
                    // 读取数值直到遇到 '>'
                    while (!Is(TokKind.Sym, ">"))
                    {
                        if (Is(TokKind.Integer) || Is(TokKind.Float))
                        {
                            AddNumber(arr, Expect(_look.Kind).Text);
                        }
                        else if (Is(TokKind.Sym, ","))
                        {
                            Next();
                        }
                        else
                        {
                            if (Is(TokKind.EOF)) throw new FormatException($"Unexpected EOF in {type} item.");
                            // 容错跳过
                            Next();
                        }
                    }
                    Expect(TokKind.Sym, ">");
                    result = arr;
                }

                return result;
            }

            private static SecsItem ParseNumericArray(string type)
            {
                string t = type.ToUpperInvariant();
                switch (t)
                {
                    case "U1": return new SecsArray<byte>("U1");
                    case "U2": return new SecsArray<ushort>("U2");
                    case "U4": return new SecsArray<uint>("U4");
                    case "U8": return new SecsArray<ulong>("U8");

                    case "I1": return new SecsArray<sbyte>("I1");
                    case "I2": return new SecsArray<short>("I2");
                    case "I4": return new SecsArray<int>("I4");
                    case "I8": return new SecsArray<long>("I8");

                    case "F4": return new SecsArray<float>("F4");
                    case "F8": return new SecsArray<double>("F8");

                    default:
                        throw new NotSupportedException($"Unsupported SECS type '{type}'.");
                }
            }

            private static void AddNumber(SecsItem item, string numText)
            {
                if (item is SecsArray<byte> u1)
                {
                    var v = int.Parse(numText, CultureInfo.InvariantCulture);
                    if (v < 0 || v > 255) throw new FormatException("U1 value out of range.");
                    u1.Values.Add((byte)v);
                }
                else if (item is SecsArray<ushort> u2)
                {
                    var v = long.Parse(numText, CultureInfo.InvariantCulture);
                    if (v < 0 || v > ushort.MaxValue) throw new FormatException("U2 value out of range.");
                    u2.Values.Add((ushort)v);
                }
                else if (item is SecsArray<uint> u4)
                {
                    var v = long.Parse(numText, CultureInfo.InvariantCulture);
                    if (v < 0 || v > uint.MaxValue) throw new FormatException("U4 value out of range.");
                    u4.Values.Add((uint)v);
                }
                else if (item is SecsArray<ulong> u8)
                {
                    var v = decimal.Parse(numText, CultureInfo.InvariantCulture);
                    if (v < 0) throw new FormatException("U8 must be non-negative.");
                    u8.Values.Add((ulong)v);
                }
                else if (item is SecsArray<sbyte> i1)
                {
                    var v = int.Parse(numText, CultureInfo.InvariantCulture);
                    if (v < sbyte.MinValue || v > sbyte.MaxValue) throw new FormatException("I1 value out of range.");
                    i1.Values.Add((sbyte)v);
                }
                else if (item is SecsArray<short> i2)
                {
                    var v = int.Parse(numText, CultureInfo.InvariantCulture);
                    if (v < short.MinValue || v > short.MaxValue) throw new FormatException("I2 value out of range.");
                    i2.Values.Add((short)v);
                }
                else if (item is SecsArray<int> i4)
                {
                    var v = int.Parse(numText, CultureInfo.InvariantCulture);
                    i4.Values.Add(v);
                }
                else if (item is SecsArray<long> i8)
                {
                    var v = long.Parse(numText, CultureInfo.InvariantCulture);
                    i8.Values.Add(v);
                }
                else if (item is SecsArray<float> f4)
                {
                    var v = float.Parse(numText, CultureInfo.InvariantCulture);
                    f4.Values.Add(v);
                }
                else if (item is SecsArray<double> f8)
                {
                    var v = double.Parse(numText, CultureInfo.InvariantCulture);
                    f8.Values.Add(v);
                }
                else
                {
                    throw new NotSupportedException($"AddNumber unsupported for {item.GetType().Name}");
                }
            }
        }
    }
}


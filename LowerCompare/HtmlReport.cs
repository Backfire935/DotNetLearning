using System;
using System.Net;
using System.Text;

namespace LowerCompare
{
    public static class HtmlReport
    {
        private static string Esc(string s) => WebUtility.HtmlEncode(s);

        public static string Build(DiffResult res, string left, string right)
        {
            var sb = new StringBuilder();
            sb.Append("""
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<title>LowerCompare 报告</title>
<style>
body{font-family:Consolas,Menlo,monospace;line-height:1.5;margin:24px;}
h1{font-size:20px;margin:0 0 12px;}
.summary{margin-bottom:16px;color:#555}
table{border-collapse:collapse;width:100%;}
th,td{border:1px solid #ddd;padding:8px;vertical-align:top;}
th{background:#f5f5f5;}
.del{background:#ffebee;}
.ins{background:#e8f5e9;}
pre{margin:0;white-space:pre-wrap;word-break:break-word;}
.range{color:#888;font-size:12px;}
</style>
</head>
<body>
<h1>LowerCompare 差异报告</h1>
""");

            sb.Append($"<div class='summary'>修改块：{res.Blocks.Count}，删除：{res.Deletes}，新增：{res.Inserts}，替换：{res.Replaces}</div>");

            sb.Append("<table>");
            sb.Append("<tr><th>#</th><th>类型</th><th>左侧（删除/替换）</th><th>右侧（新增/替换）</th></tr>");

            for (int i = 0; i < res.Blocks.Count; i++)
            {
                var b = res.Blocks[i];
                var leftHtml = b.LeftSnippet.Length > 0 ? $"<pre class='del'>{Esc(b.LeftSnippet)}</pre><div class='range'>[{Esc(b.LeftRange)}]</div>" : "-";
                var rightHtml = b.RightSnippet.Length > 0 ? $"<pre class='ins'>{Esc(b.RightSnippet)}</pre><div class='range'>[{Esc(b.RightRange)}]</div>" : "-";

                sb.Append("<tr>");
                sb.Append($"<td>{i + 1}</td>");
                sb.Append($"<td>{Esc(b.Kind.ToString())}</td>");
                sb.Append($"<td>{leftHtml}</td>");
                sb.Append($"<td>{rightHtml}</td>");
                sb.Append("</tr>");
            }
            sb.Append("</table></body></html>");
            return sb.ToString();
        }
    }
}

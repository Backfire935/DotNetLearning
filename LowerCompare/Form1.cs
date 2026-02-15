using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace LowerCompare
{
    public partial class  Form1 : Form
    {
        // Win32 for sync scroll
        [DllImport("user32.dll")]
        private static extern int SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        private const int EM_GETFIRSTVISIBLELINE = 0xCE;
        private const int EM_LINESCROLL = 0xB6;

        // ====== Controls ======
        // Text compare editors
        private readonly RichTextBox rtbLeft = new() { Font = new Font("Consolas", 10f), WordWrap = false, HideSelection = false, DetectUrls = false, AllowDrop = true };
        private readonly RichTextBox rtbRight = new() { Font = new Font("Consolas", 10f), WordWrap = false, HideSelection = false, DetectUrls = false, AllowDrop = true };

        // middle area: tabs (Summary / Folder)
        private readonly TabControl tabs = new() { Dock = DockStyle.Fill };
        private readonly TabPage tabSummary = new() { Text = "差异摘要" };
        private readonly TabPage tabFolder = new() { Text = "文件夹对比" };
        private readonly RichTextBox rtbMiddle = new() { Font = new Font("Consolas", 10f), WordWrap = true, ReadOnly = true, BackColor = Color.White, Dock = DockStyle.Fill };

        // Folder compare widgets
        private readonly TextBox txtLeftDir = new() { Width = 350 };
        private readonly TextBox txtRightDir = new() { Width = 350 };
        private readonly Button btnPickLeftDir = new() { Text = "选择左文件夹" };
        private readonly Button btnPickRightDir = new() { Text = "选择右文件夹" };
        private readonly Button btnCompareFolders = new() { Text = "对比文件夹" };
        private readonly CheckBox cbFolderOnlyDiff = new() { Text = "仅显示差异", Checked = true, AutoSize = true };
        private readonly DataGridView dgvBatch = new() { Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = false, AutoGenerateColumns = false };

        // top bar (shared)
        private readonly Button btnCompare = new() { Text = "对比 (Enter)" };
        private readonly Button btnClear = new() { Text = "清空" };
        private readonly Button btnPrev = new() { Text = "上一处差异" };
        private readonly Button btnNext = new() { Text = "下一处差异" };
        private readonly Button btnExport = new() { Text = "导出HTML报告" };
        private readonly Button btnOpenLeft = new() { Text = "打开文件(左)" };
        private readonly Button btnOpenRight = new() { Text = "打开文件(右)" };

        private readonly Label lblStats = new() { Text = "准备就绪", AutoSize = true };

        private readonly RadioButton rbChar = new() { Text = "字符粒度", Checked = true, AutoSize = true };
        private readonly RadioButton rbWord = new() { Text = "单词粒度", AutoSize = true };
        private readonly RadioButton rbLine = new() { Text = "行粒度", AutoSize = true };

        private readonly CheckBox cbIgnoreSpace = new() { Text = "忽略空白", AutoSize = true };
        private readonly CheckBox cbIgnoreCase = new() { Text = "忽略大小写", AutoSize = true };
        private readonly CheckBox cbIgnorePunc = new() { Text = "忽略标点", AutoSize = true };
        private readonly CheckBox cbOnlyDiffs = new() { Text = "仅显示差异摘要（中栏）", AutoSize = true, Checked = true };
        private readonly CheckBox cbDark = new() { Text = "暗色主题", AutoSize = true };

        // navigation
        private List<(int start, int length)> _leftDiffRanges = new();
        private List<(int start, int length)> _rightDiffRanges = new();
        private int _cursor = -1;

        // folder compare data
        private List<FileDiffItem> _folderItems = new();

        public Form1()
        {
            Text = "LowerCompare — 文本对比工具（核心功能 + 拖拽导入 + 文件夹对比）";
            Width = 1500;
            Height = 900;
            StartPosition = FormStartPosition.CenterScreen;

            // Root layout
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 2,
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(root);

            // Top bar
            var bar = BuildToolbar();
            root.Controls.Add(bar, 0, 0);
            root.SetColumnSpan(bar, 3);

            // Editors
            rtbLeft.Dock = DockStyle.Fill;
            rtbRight.Dock = DockStyle.Fill;
            root.Controls.Add(rtbLeft, 0, 1);
            root.Controls.Add(rtbRight, 2, 1);

            // Middle tabs
            tabs.TabPages.Add(tabSummary);
            tabs.TabPages.Add(tabFolder);
            tabSummary.Controls.Add(rtbMiddle);
            tabFolder.Controls.Add(BuildFolderPanel());
            root.Controls.Add(tabs, 1, 1);

            // Events: text compare
            btnCompare.Click += (_, __) => RunDiff();
            btnClear.Click += (_, __) => { rtbLeft.Clear(); rtbRight.Clear(); rtbMiddle.Clear(); lblStats.Text = "已清空"; ResetNav(); };
            btnPrev.Click += (_, __) => Jump(-1);
            btnNext.Click += (_, __) => Jump(+1);
            btnExport.Click += (_, __) => ExportHtml();
            btnOpenLeft.Click += (_, __) => PickAndLoadFile(rtbLeft);
            btnOpenRight.Click += (_, __) => PickAndLoadFile(rtbRight);

            rtbLeft.VScroll += (_, __) => SyncScroll(rtbLeft, rtbRight);
            rtbRight.VScroll += (_, __) => SyncScroll(rtbRight, rtbLeft);

            cbDark.CheckedChanged += (_, __) => ApplyTheme();

            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && (ModifierKeys == Keys.None))
                {
                    RunDiff();
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.F3 && !e.Shift) { Jump(+1); e.Handled = true; }
                else if (e.KeyCode == Keys.F3 && e.Shift) { Jump(-1); e.Handled = true; }
            };

            // Drag & Drop for file import
            rtbLeft.DragEnter += OnDragEnter;
            rtbRight.DragEnter += OnDragEnter;
            rtbLeft.DragDrop += (s, e) => HandleFileDrop(e, rtbLeft);
            rtbRight.DragDrop += (s, e) => HandleFileDrop(e, rtbRight);

            ApplyTheme();

            // init grid columns
            InitFolderGrid();
        }

        private Control BuildToolbar()
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(8),
                AutoSize = true
            };

            var row1 = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            row1.Controls.Add(btnCompare);
            row1.Controls.Add(btnPrev);
            row1.Controls.Add(btnNext);
            row1.Controls.Add(btnExport);
            row1.Controls.Add(btnClear);
            row1.Controls.Add(btnOpenLeft);
            row1.Controls.Add(btnOpenRight);
            row1.Controls.Add(lblStats);

            var row2 = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            row2.Controls.Add(new Label { Text = "粒度：", AutoSize = true, Padding = new Padding(8, 8, 0, 0) });
            row2.Controls.Add(rbChar);
            row2.Controls.Add(rbWord);
            row2.Controls.Add(rbLine);
            row2.Controls.Add(new Label { Text = "选项：", AutoSize = true, Padding = new Padding(16, 8, 0, 0) });
            row2.Controls.Add(cbIgnoreSpace);
            row2.Controls.Add(cbIgnoreCase);
            row2.Controls.Add(cbIgnorePunc);
            row2.Controls.Add(cbOnlyDiffs);
            row2.Controls.Add(cbDark);

            var row3 = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            row3.Controls.Add(new Label { Text = "拖拽文件到左右文本框可直接导入；F3/Shift+F3 导航差异。", AutoSize = true });

            panel.Controls.Add(row1, 0, 0);
            panel.Controls.Add(row2, 0, 1);
            panel.Controls.Add(row3, 0, 2);
            return panel;
        }

        private Control BuildFolderPanel()
        {
            var outer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2
            };
            outer.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            outer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(4) };
            bar.Controls.Add(new Label { Text = "左：", AutoSize = true, Padding = new Padding(0, 6, 0, 0) });
            bar.Controls.Add(txtLeftDir);
            bar.Controls.Add(btnPickLeftDir);
            bar.Controls.Add(new Label { Text = "右：", AutoSize = true, Padding = new Padding(12, 6, 0, 0) });
            bar.Controls.Add(txtRightDir);
            bar.Controls.Add(btnPickRightDir);
            bar.Controls.Add(btnCompareFolders);
            bar.Controls.Add(cbFolderOnlyDiff);

            btnPickLeftDir.Click += (_, __) => PickFolderInto(txtLeftDir);
            btnPickRightDir.Click += (_, __) => PickFolderInto(txtRightDir);
            btnCompareFolders.Click += (_, __) => DoFolderCompare();
            cbFolderOnlyDiff.CheckedChanged += (_, __) => ApplyFolderFilter();

            outer.Controls.Add(bar, 0, 0);
            outer.Controls.Add(dgvBatch, 0, 1);
            return outer;
        }

        private void InitFolderGrid()
        {
            dgvBatch.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "状态", DataPropertyName = "Status", Width = 90 });
            dgvBatch.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "相对路径", DataPropertyName = "RelativePath", Width = 520 });
            dgvBatch.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "左大小", DataPropertyName = "LeftSize", Width = 90 });
            dgvBatch.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "右大小", DataPropertyName = "RightSize", Width = 90 });
            dgvBatch.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "文本?", DataPropertyName = "IsText", Width = 60 });

            dgvBatch.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                var item = dgvBatch.Rows[e.RowIndex].DataBoundItem as FileDiffItem;
                if (item == null) return;

                if (!item.IsText)
                {
                    MessageBox.Show(this, "该文件被判定为非文本文件，无法在编辑器中打开对比。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                LoadFileIntoEditor(item.LeftFullPath, rtbLeft);
                LoadFileIntoEditor(item.RightFullPath, rtbRight);
                tabs.SelectedTab = tabSummary; // 回到文本对比视图
                RunDiff();
            };

            dgvBatch.RowPrePaint += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                var row = dgvBatch.Rows[e.RowIndex];
                if (row.DataBoundItem is FileDiffItem item)
                {
                    // 简单配色：差异/缺失高亮
                    var back = item.Status switch
                    {
                        FileDiffStatus.Different => Color.FromArgb(255, 250, 230),
                        FileDiffStatus.LeftOnly or FileDiffStatus.RightOnly => Color.FromArgb(255, 235, 238),
                        _ => dgvBatch.DefaultCellStyle.BackColor
                    };
                    row.DefaultCellStyle.BackColor = back;
                }
            };
        }

        // ========== Text Compare core ==========
        private DiffOptions GetOptions()
        {
            var gran = rbChar.Checked ? Granularity.Char :
                       rbWord.Checked ? Granularity.Word :
                       Granularity.Line;

            return new DiffOptions
            {
                Granularity = gran,
                IgnoreWhitespace = cbIgnoreSpace.Checked,
                IgnoreCase = cbIgnoreCase.Checked,
                IgnorePunctuation = cbIgnorePunc.Checked
            };
        }

        private void RunDiff()
        {
            try
            {
                var leftText = rtbLeft.Text;
                var rightText = rtbRight.Text;
                var options = GetOptions();

                var engine = new DiffEngine(options);
                var result = engine.Compare(leftText, rightText);

                PaintDiffs(rtbLeft, result.LeftHighlights, Color.FromArgb(255, 235, 238));   // del
                PaintDiffs(rtbRight, result.RightHighlights, Color.FromArgb(232, 245, 233)); // ins

                // summary
                rtbMiddle.Clear();
                var sb = new StringBuilder();
                sb.AppendLine($"差异统计：修改块 {result.Blocks.Count} 处，左侧删除 {result.Deletes}，右侧新增 {result.Inserts}，替换 {result.Replaces}。");
                sb.AppendLine();
                for (int i = 0; i < result.Blocks.Count; i++)
                {
                    var b = result.Blocks[i];
                    sb.AppendLine($"[{i + 1}] 类型：{b.Kind} | 左侧范围：{b.LeftRange} | 右侧范围：{b.RightRange}");
                    if (cbOnlyDiffs.Checked)
                    {
                        if (!string.IsNullOrEmpty(b.LeftSnippet))
                            sb.AppendLine($"  - 左：{b.LeftSnippet}");
                        if (!string.IsNullOrEmpty(b.RightSnippet))
                            sb.AppendLine($"  - 右：{b.RightSnippet}");
                    }
                    else
                    {
                        if (!string.IsNullOrEmpty(b.Context))
                            sb.AppendLine($"  ~ 上下文：{b.Context}");
                        if (!string.IsNullOrEmpty(b.LeftSnippet))
                            sb.AppendLine($"  - 左：{b.LeftSnippet}");
                        if (!string.IsNullOrEmpty(b.RightSnippet))
                            sb.AppendLine($"  - 右：{b.RightSnippet}");
                    }
                    sb.AppendLine();
                }
                rtbMiddle.Text = sb.ToString();

                lblStats.Text = $"完成：共 {result.Blocks.Count} 处差异。";
                _leftDiffRanges = result.LeftHighlights;
                _rightDiffRanges = result.RightHighlights;
                _cursor = -1;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "对比失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PaintDiffs(RichTextBox rtb, List<(int start, int length)> ranges, Color backColor)
        {
            var selStart = rtb.SelectionStart;
            var selLength = rtb.SelectionLength;

            rtb.SuspendLayout();
            rtb.SelectAll();
            rtb.SelectionBackColor = rtb.BackColor;
            rtb.DeselectAll();

            foreach (var (start, length) in ranges)
            {
                if (start >= 0 && length > 0 && start + length <= rtb.TextLength)
                {
                    rtb.Select(start, length);
                    rtb.SelectionBackColor = backColor;
                }
            }

            rtb.Select(selStart, selLength);
            rtb.ResumeLayout();
        }

        private void Jump(int delta)
        {
            if (_leftDiffRanges.Count == 0) return;
            _cursor += delta;
            if (_cursor < 0) _cursor = _leftDiffRanges.Count - 1;
            if (_cursor >= _leftDiffRanges.Count) _cursor = 0;

            var (ls, ll) = _leftDiffRanges[_cursor];
            var (rs, rl) = _rightDiffRanges[_cursor];

            if (ll > 0)
            {
                rtbLeft.Focus();
                rtbLeft.Select(ls, ll);
                rtbLeft.ScrollToCaret();
            }
            if (rl > 0)
            {
                rtbRight.Select(rs, rl);
                rtbRight.ScrollToCaret();
            }
            lblStats.Text = $"跳转到第 {_cursor + 1}/{_leftDiffRanges.Count} 处差异";
        }

        private void ExportHtml()
        {
            try
            {
                var options = GetOptions();
                var engine = new DiffEngine(options);
                var report = engine.Compare(rtbLeft.Text, rtbRight.Text);

                using var sfd = new SaveFileDialog
                {
                    Filter = "HTML 文件 (*.html)|*.html",
                    FileName = $"LowerCompare_{DateTime.Now:yyyyMMdd_HHmmss}.html"
                };
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    var html = HtmlReport.Build(report, rtbLeft.Text, rtbRight.Text);
                    File.WriteAllText(sfd.FileName, html, new UTF8Encoding(false));
                    MessageBox.Show(this, "导出完成。", "导出HTML报告", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ========== Drag & Drop / File IO ==========
        private void OnDragEnter(object? sender, DragEventArgs e)
        {
            if (e.Data?.GetDataPresent(DataFormats.FileDrop) == true)
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        private void HandleFileDrop(DragEventArgs e, RichTextBox target)
        {
            try
            {
                if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
                {
                    var file = files[0];
                    LoadFileIntoEditor(file, target);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "导入失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PickAndLoadFile(RichTextBox target)
        {
            using var ofd = new OpenFileDialog
            {
                Filter = "文本文件|*.txt;*.md;*.json;*.xml;*.csv;*.ini;*.conf;*.cfg;*.yml;*.yaml;*.cs;*.cpp;*.h;*.hpp;*.java;*.kt;*.py;*.js;*.ts;*.css;*.html;*.htm|所有文件|*.*"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                LoadFileIntoEditor(ofd.FileName, target);
            }
        }

        private void LoadFileIntoEditor(string? path, RichTextBox target)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                {
                    target.Text = "";
                    return;
                }

                // Try UTF8 (no BOM), then Default
                string text;
                try
                {
                    text = File.ReadAllText(path, new UTF8Encoding(false, true));
                }
                catch
                {
                    text = File.ReadAllText(path, Encoding.Default);
                }
                target.Text = text;
                lblStats.Text = $"已加载：{Path.GetFileName(path)}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "读取文件失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ========== Folder Compare ==========
        private void DoFolderCompare()
        {
            var left = txtLeftDir.Text.Trim();
            var right = txtRightDir.Text.Trim();

            if (!Directory.Exists(left) || !Directory.Exists(right))
            {
                MessageBox.Show(this, "请先选择有效的左右文件夹路径。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                Cursor = Cursors.WaitCursor;
                _folderItems = FolderCompare.Compare(left, right);
                ApplyFolderFilter();
                tabs.SelectedTab = tabFolder;
                lblStats.Text = $"文件夹对比完成：共 {_folderItems.Count} 项。";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "文件夹对比失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
        }

        private void ApplyFolderFilter()
        {
            var view = cbFolderOnlyDiff.Checked
                ? _folderItems.FindAll(x => x.Status != FileDiffStatus.Same)
                : _folderItems;

            dgvBatch.DataSource = null;
            dgvBatch.DataSource = view;
        }

        private void PickFolderInto(TextBox target)
        {
            using var fbd = new FolderBrowserDialog();
            if (fbd.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(fbd.SelectedPath))
                target.Text = fbd.SelectedPath;
        }

        // ========== Theme / Misc ==========
        private void ApplyTheme()
        {
            var dark = cbDark.Checked;
            var back = dark ? Color.FromArgb(32, 32, 36) : SystemColors.Window;
            var fore = dark ? Color.Gainsboro : SystemColors.ControlText;

            BackColor = dark ? Color.FromArgb(24, 24, 28) : SystemColors.Control;
            ForeColor = fore;

            foreach (var ctl in new Control[] { rtbLeft, rtbMiddle, rtbRight, tabs, dgvBatch })
            {
                ctl.BackColor = back;
                ctl.ForeColor = fore;
            }
            dgvBatch.EnableHeadersVisualStyles = false;
            dgvBatch.ColumnHeadersDefaultCellStyle.BackColor = cbDark.Checked ? Color.FromArgb(45, 45, 50) : SystemColors.Control;
            dgvBatch.ColumnHeadersDefaultCellStyle.ForeColor = fore;
        }

        private void SyncScroll(RichTextBox src, RichTextBox dst)
        {
            try
            {
                int firstLine = SendMessage(src.Handle, EM_GETFIRSTVISIBLELINE, 0, 0);
                int targetFirst = SendMessage(dst.Handle, EM_GETFIRSTVISIBLELINE, 0, 0);
                int delta = firstLine - targetFirst;
                if (delta != 0) SendMessage(dst.Handle, EM_LINESCROLL, 0, delta);
            }
            catch { /* non-fatal */ }
        }

        private void ResetNav()
        {
            _cursor = -1;
            _leftDiffRanges.Clear();
            _rightDiffRanges.Clear();
        }
    }
}

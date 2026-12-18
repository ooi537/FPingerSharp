using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed class LabelEditForm : Form
    {
        private readonly MapLabel label;
        private readonly TextBox text = new TextBox();
        private readonly NumericUpDown width = new NumericUpDown();
        private readonly NumericUpDown height = new NumericUpDown();
        private readonly NumericUpDown borderWidth = new NumericUpDown();
        private readonly CheckBox autoSize = new CheckBox();
        private readonly CheckBox showBorder = new CheckBox();
        private readonly CheckBox transparent = new CheckBox();
        private readonly ComboBox horizontal = new ComboBox();
        private readonly ComboBox vertical = new ComboBox();
        private readonly Button fontButton = new Button();
        private readonly Button foreButton = new Button();
        private readonly Button backButton = new Button();
        private readonly Button borderButton = new Button();
        private Font font;
        private Color foreColor;
        private Color backColor;
        private Color borderColor;

        public LabelEditForm(MapLabel label)
        {
            this.label = label;
            Text = "标签属性";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(500, 450);
            Font = new Font("Microsoft YaHei UI", 9f);
            font = new Font(label.FontName, Math.Max(4f, label.FontSize), label.Bold ? FontStyle.Bold : FontStyle.Regular);
            foreColor = label.ForeColor;
            backColor = label.BackColor;
            borderColor = label.BorderColor;
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(14) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            text.Multiline = true;
            text.ScrollBars = ScrollBars.Vertical;
            text.Height = 100;
            text.Dock = DockStyle.Fill;
            text.Text = label.Text;
            layout.Controls.Add(new Label { Text = "标签文字", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 0);
            layout.Controls.Add(text, 1, 0);
            fontButton.Text = "选择字体...";
            fontButton.Dock = DockStyle.Fill;
            fontButton.Click += FontButtonClick;
            layout.Controls.Add(new Label { Text = "字体", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 1);
            layout.Controls.Add(fontButton, 1, 1);
            foreButton.Text = "文字颜色";
            foreButton.BackColor = foreColor;
            foreButton.Click += delegate { foreColor = ChooseColor(foreColor); foreButton.BackColor = foreColor; };
            backButton.Text = "背景颜色";
            backButton.BackColor = backColor.A == 0 ? Color.White : backColor;
            backButton.Click += delegate { backColor = ChooseColor(backColor); backButton.BackColor = backColor; transparent.Checked = false; };
            FlowLayoutPanel colors = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            colors.Controls.Add(foreButton);
            colors.Controls.Add(backButton);
            layout.Controls.Add(new Label { Text = "颜色", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 2);
            layout.Controls.Add(colors, 1, 2);
            transparent.Text = "透明背景";
            transparent.Checked = backColor.A == 0;
            transparent.AutoSize = true;
            layout.Controls.Add(new Label(), 0, 3);
            layout.Controls.Add(transparent, 1, 3);
            autoSize.Text = "自动调整大小";
            autoSize.Checked = label.AutoSize;
            autoSize.AutoSize = true;
            autoSize.CheckedChanged += delegate { width.Enabled = height.Enabled = !autoSize.Checked; };
            layout.Controls.Add(new Label(), 0, 4);
            layout.Controls.Add(autoSize, 1, 4);
            width.Minimum = height.Minimum = 10;
            width.Maximum = height.Maximum = 5000;
            width.Value = Math.Max(10, label.Size.Width);
            height.Value = Math.Max(10, label.Size.Height);
            width.Enabled = height.Enabled = !label.AutoSize;
            FlowLayoutPanel sizes = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            sizes.Controls.Add(new Label { Text = "宽", AutoSize = true, Anchor = AnchorStyles.Left });
            sizes.Controls.Add(width);
            sizes.Controls.Add(new Label { Text = "高", AutoSize = true, Anchor = AnchorStyles.Left });
            sizes.Controls.Add(height);
            layout.Controls.Add(new Label { Text = "固定尺寸", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 5);
            layout.Controls.Add(sizes, 1, 5);
            horizontal.DropDownStyle = vertical.DropDownStyle = ComboBoxStyle.DropDownList;
            horizontal.Items.AddRange(new object[] { "左对齐", "水平居中", "右对齐" });
            vertical.Items.AddRange(new object[] { "顶部", "垂直居中", "底部" });
            string align = label.TextAlignment.ToString();
            horizontal.SelectedIndex = align.EndsWith("Center") ? 1 : align.EndsWith("Right") ? 2 : 0;
            vertical.SelectedIndex = align.StartsWith("Middle") ? 1 : align.StartsWith("Bottom") ? 2 : 0;
            FlowLayoutPanel aligns = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            aligns.Controls.Add(horizontal);
            aligns.Controls.Add(vertical);
            layout.Controls.Add(new Label { Text = "文字对齐", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 6);
            layout.Controls.Add(aligns, 1, 6);
            showBorder.Text = "显示边框";
            showBorder.Checked = label.ShowBorder;
            showBorder.AutoSize = true;
            borderWidth.Minimum = 1;
            borderWidth.Maximum = 20;
            borderWidth.Value = Math.Max(1, label.BorderThickness);
            borderButton.Text = "边框颜色";
            UpdateBorderButton();
            borderButton.Click += delegate { borderColor = ChooseColor(borderColor); UpdateBorderButton(); };
            borderButton.MouseDoubleClick += delegate { borderColor = Color.Transparent; UpdateBorderButton(); };
            FlowLayoutPanel borders = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            borders.Controls.Add(showBorder);
            borders.Controls.Add(borderWidth);
            borders.Controls.Add(borderButton);
            layout.Controls.Add(new Label { Text = "边框", AutoSize = true, Anchor = AnchorStyles.Left }, 0, 7);
            layout.Controls.Add(borders, 1, 7);
            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 48, Padding = new Padding(0, 8, 14, 0) };
            Button ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Width = 90 };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 90 };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            Controls.Add(layout);
            Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;
            FormClosing += ApplyOnOk;
        }

        private void FontButtonClick(object sender, EventArgs e)
        {
            using (FontDialog dialog = new FontDialog { Font = font, ShowColor = false })
                if (dialog.ShowDialog(this) == DialogResult.OK) font = dialog.Font;
        }

        private Color ChooseColor(Color initial)
        {
            using (ColorDialog dialog = new ColorDialog { Color = initial.A == 0 ? Color.White : initial, FullOpen = true })
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Color : initial;
        }

        private void UpdateBorderButton()
        {
            if (borderColor.A == 0)
            {
                borderButton.Text = "边框颜色（无）";
                borderButton.BackColor = SystemColors.Control;
            }
            else
            {
                borderButton.Text = "边框颜色";
                borderButton.BackColor = borderColor;
            }
        }

        private void ApplyOnOk(object sender, FormClosingEventArgs e)
        {
            if (DialogResult != DialogResult.OK) return;
            label.Text = text.Text;
            label.FontName = font.Name;
            label.FontSize = font.Size;
            label.Bold = font.Bold;
            label.ForeColor = foreColor;
            label.BackColor = transparent.Checked ? Color.Transparent : Color.FromArgb(255, backColor);
            label.AutoSize = autoSize.Checked;
            label.Size = new Size((int)width.Value, (int)height.Value);
            label.ShowBorder = showBorder.Checked;
            label.BorderColor = borderColor;
            label.BorderThickness = (int)borderWidth.Value;
            int h = horizontal.SelectedIndex;
            int v = vertical.SelectedIndex;
            if (v == 0) label.TextAlignment = h == 1 ? ContentAlignment.TopCenter : h == 2 ? ContentAlignment.TopRight : ContentAlignment.TopLeft;
            else if (v == 1) label.TextAlignment = h == 1 ? ContentAlignment.MiddleCenter : h == 2 ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
            else label.TextAlignment = h == 1 ? ContentAlignment.BottomCenter : h == 2 ? ContentAlignment.BottomRight : ContentAlignment.BottomLeft;
        }
    }

    public sealed class LineEditForm : Form
    {
        private readonly MapLine line;
        private readonly TextBox type = new TextBox();
        private readonly TextBox date = new TextBox();
        private readonly TextBox hint = new TextBox();
        private readonly NumericUpDown length = new NumericUpDown();
        private readonly NumericUpDown thickness = new NumericUpDown();
        private readonly NumericUpDown borderThickness = new NumericUpDown();
        private readonly ComboBox style = new ComboBox();
        private readonly Button colorButton = new Button();
        private readonly Button borderButton = new Button();
        private Color color;
        private Color borderColor;

        public LineEditForm(MapLine line)
        {
            this.line = line;
            color = line.Color;
            borderColor = line.BorderColor;
            Text = "连线属性";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(490, 360);
            Font = new Font("Microsoft YaHei UI", 9f);
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(14) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            type.Text = line.LineType;
            date.Text = line.CablingDate;
            hint.Text = line.Hint;
            length.DecimalPlaces = 2;
            length.Maximum = 1000000;
            length.Value = (decimal)Math.Max(0, Math.Min(1000000, line.LengthMeters));
            thickness.DecimalPlaces = 1;
            thickness.Minimum = 0.5m;
            thickness.Maximum = 20;
            thickness.Value = (decimal)Math.Max(0.5, Math.Min(20, line.Thickness));
            borderThickness.Maximum = 10;
            borderThickness.Value = Math.Max(0, Math.Min(10, line.BorderThickness));
            style.DropDownStyle = ComboBoxStyle.DropDownList;
            style.Items.AddRange(new object[] { "实线", "虚线", "点线", "点划线", "双点划线" });
            style.SelectedIndex = line.Style == DashStyle.Dash ? 1 : line.Style == DashStyle.Dot ? 2 : line.Style == DashStyle.DashDot ? 3 : line.Style == DashStyle.DashDotDot ? 4 : 0;
            colorButton.Text = "连线颜色";
            colorButton.BackColor = color;
            colorButton.Click += delegate { color = ChooseColor(color); colorButton.BackColor = color; };
            borderButton.Text = "边框颜色";
            UpdateBorderButton();
            borderButton.Click += delegate { borderColor = ChooseColor(borderColor); UpdateBorderButton(); };
            borderButton.MouseDoubleClick += delegate { borderColor = Color.Transparent; UpdateBorderButton(); };
            AddRow(layout, 0, "线路类型", type);
            AddRow(layout, 1, "长度（米）", length);
            AddRow(layout, 2, "布设日期", date);
            AddRow(layout, 3, "线条样式", style);
            FlowLayoutPanel widths = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            widths.Controls.Add(new Label { Text = "线宽", AutoSize = true, Anchor = AnchorStyles.Left });
            widths.Controls.Add(thickness);
            widths.Controls.Add(new Label { Text = "边框宽", AutoSize = true, Anchor = AnchorStyles.Left });
            widths.Controls.Add(borderThickness);
            AddRow(layout, 4, "粗细", widths);
            FlowLayoutPanel colors = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            colors.Controls.Add(colorButton);
            colors.Controls.Add(borderButton);
            AddRow(layout, 5, "颜色", colors);
            AddRow(layout, 6, "悬停提示", hint);
            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 48, Padding = new Padding(0, 8, 14, 0) };
            Button ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Width = 90 };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 90 };
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            Controls.Add(layout);
            Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;
            FormClosing += delegate
            {
                if (DialogResult != DialogResult.OK) return;
                line.LineType = type.Text.Trim();
                line.LengthMeters = (double)length.Value;
                line.CablingDate = date.Text.Trim();
                line.Style = style.SelectedIndex == 1 ? DashStyle.Dash : style.SelectedIndex == 2 ? DashStyle.Dot : style.SelectedIndex == 3 ? DashStyle.DashDot : style.SelectedIndex == 4 ? DashStyle.DashDotDot : DashStyle.Solid;
                line.Thickness = (float)thickness.Value;
                line.BorderThickness = (int)borderThickness.Value;
                line.Color = color;
                line.BorderColor = borderColor;
                line.Hint = hint.Text;
                line.UseCustomStyle = true;
            };
        }

        private static void AddRow(TableLayoutPanel layout, int row, string title, Control control)
        {
            control.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            layout.Controls.Add(new Label { Text = title, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            layout.Controls.Add(control, 1, row);
        }

        private Color ChooseColor(Color initial)
        {
            using (ColorDialog dialog = new ColorDialog { Color = initial.A == 0 ? Color.White : initial, FullOpen = true })
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.Color : initial;
        }

        private void UpdateBorderButton()
        {
            if (borderColor.A == 0)
            {
                borderButton.Text = "边框颜色（无）";
                borderButton.BackColor = SystemColors.Control;
            }
            else
            {
                borderButton.Text = "边框颜色";
                borderButton.BackColor = borderColor;
            }
        }
    }

    public sealed class BatchTypeForm : Form
    {
        private readonly ComboBox types = new ComboBox();
        public int SelectedGroup { get; private set; }

        public BatchTypeForm()
        {
            Text = "批量修改设备类型";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(360, 150);
            Font = new Font("Microsoft YaHei UI", 9f);
            types.DropDownStyle = ComboBoxStyle.DropDownList;
            types.Items.AddRange(new object[] { "1 服务器", "2 工作站", "4 计算机", "5 笔记本", "6 互联网服务", "7 邮件服务", "8 路由器", "9 终端服务器", "11 PDA", "12 共享资源", "14 互联网快捷方式", "19 防火墙", "23 打印机", "26 传真机", "31 网络", "34 交换机" });
            types.SelectedIndex = 2;
            types.SetBounds(25, 25, 310, 28);
            Button ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Bounds = new Rectangle(165, 90, 80, 32) };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Bounds = new Rectangle(255, 90, 80, 32) };
            Controls.Add(types);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            FormClosing += delegate { int group; int.TryParse(types.Text.Split(' ')[0], out group); SelectedGroup = group; };
        }
    }

    public sealed class MapInfoForm : Form
    {
        private readonly TextBox author = new TextBox();
        public string Author { get { return author.Text.Trim(); } }

        public MapInfoForm(NetworkMap map, IList<DeviceNode> selected)
        {
            Text = "地图信息";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(650, 520);
            MinimumSize = new Size(560, 430);
            Font = new Font("Microsoft YaHei UI", 9f);
            int online = map.Devices.Count(delegate(DeviceNode d) { return d.State == DeviceState.Online; });
            int offline = map.Devices.Count(delegate(DeviceNode d) { return d.State == DeviceState.Offline; });
            double totalLength = map.Lines.Sum(delegate(MapLine line) { return line.LengthMeters; });
            Label summary = new Label
            {
                Dock = DockStyle.Top,
                Height = 135,
                Padding = new Padding(14),
                Text = "文件：" + (string.IsNullOrEmpty(map.FilePath) ? "未保存地图" : map.FilePath) + "\r\n" +
                    "文件修改时间：" + (File.Exists(map.FilePath) ? File.GetLastWriteTime(map.FilePath).ToString("yyyy-MM-dd HH:mm:ss") : "-") +
                    "　地图保存时间：" + (map.ModifiedUtc == DateTime.MinValue ? "-" : map.ModifiedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")) + "\r\n" +
                    "设备：" + map.Devices.Count + "（在线 " + online + " / 离线 " + offline + "）　标签：" + map.Labels.Count + "　连线：" + map.Lines.Count + "\r\n" +
                    "已登记线路总长：" + totalLength.ToString("F2") + " 米　当前选中设备：" + (selected == null ? 0 : selected.Count)
            };
            ListView list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            list.Columns.Add("设备类型", 220);
            list.Columns.Add("数量", 100, HorizontalAlignment.Right);
            Dictionary<int, int> counts = new Dictionary<int, int>();
            for (int i = 0; i < map.Devices.Count; i++)
            {
                int group = map.Devices[i].Group;
                counts[group] = counts.ContainsKey(group) ? counts[group] + 1 : 1;
            }
            foreach (KeyValuePair<int, int> pair in counts.OrderBy(delegate(KeyValuePair<int, int> p) { return p.Key; }))
            {
                ListViewItem item = new ListViewItem(TypeName(pair.Key));
                item.SubItems.Add(pair.Value.ToString());
                list.Items.Add(item);
            }
            Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = 90, Padding = new Padding(14) };
            Label authorLabel = new Label { Text = "作者：", AutoSize = true, Location = new Point(14, 18) };
            author.SetBounds(70, 12, 360, 28);
            author.Text = map.Author ?? "";
            Button ok = new Button { Text = "保存信息", DialogResult = DialogResult.OK, Anchor = AnchorStyles.Top | AnchorStyles.Right, Bounds = new Rectangle(bottom.Width - 210, 48, 90, 30) };
            Button cancel = new Button { Text = "关闭", DialogResult = DialogResult.Cancel, Anchor = AnchorStyles.Top | AnchorStyles.Right, Bounds = new Rectangle(bottom.Width - 110, 48, 90, 30) };
            bottom.Controls.Add(authorLabel);
            bottom.Controls.Add(author);
            bottom.Controls.Add(ok);
            bottom.Controls.Add(cancel);
            bottom.Resize += delegate { ok.Left = bottom.Width - 210; cancel.Left = bottom.Width - 110; author.Width = bottom.Width - 100; };
            Controls.Add(list);
            Controls.Add(summary);
            Controls.Add(bottom);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private static string TypeName(int group)
        {
            switch (group)
            {
                case 1: return "服务器";
                case 2: return "工作站";
                case 3: return "小型工作站";
                case 4: return "计算机";
                case 5: return "笔记本";
                case 6: return "互联网服务";
                case 7: return "邮件服务";
                case 8: return "路由器";
                case 9: return "终端服务器";
                case 10: return "小型计算机";
                case 11: return "PDA";
                case 12: return "共享资源";
                case 13: return "目录";
                case 14: return "互联网快捷方式";
                case 19: return "防火墙";
                case 23: return "打印机";
                case 26: return "传真机";
                case 31: return "网络";
                case 34: return "交换机";
                default: return "其他类型 " + group;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed class HistoryEntry
    {
        public DateTime Time { get; set; }
        public string MapPath { get; set; }
        public int DeviceId { get; set; }
        public string DeviceName { get; set; }
        public string Address { get; set; }
        public DeviceState State { get; set; }
        public long RoundTripMs { get; set; }
        public string Status { get; set; }
    }

    public sealed class HistorySummary
    {
        public int Samples { get; set; }
        public int Online { get; set; }
        public int Offline { get; set; }
        public int Outages { get; set; }
        public double Availability { get; set; }
        public double AverageMs { get; set; }
        public long MaximumMs { get; set; }
    }

    public static class HistoryService
    {
        private static readonly object sync = new object();
        private static readonly Dictionary<string, DateTime> lastWrites = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, DeviceState> lastStates = new Dictionary<string, DeviceState>(StringComparer.OrdinalIgnoreCase);

        public static string HistoryPath
        {
            get { return Path.Combine(AppSettings.SettingsDirectory, "history.tsv"); }
        }

        public static void Record(NetworkMap map, DeviceNode device)
        {
            if (map == null || device == null) return;
            string key = (map.FilePath ?? "") + "#" + device.Id;
            DateTime now = DateTime.Now;
            DateTime last;
            DeviceState lastState;
            bool hasLast = lastWrites.TryGetValue(key, out last);
            bool hasState = lastStates.TryGetValue(key, out lastState);
            if (hasLast && hasState && lastState == device.State && (now - last).TotalMinutes < 5) return;
            lastWrites[key] = now;
            lastStates[key] = device.State;
            try
            {
                lock (sync)
                {
                    Directory.CreateDirectory(AppSettings.SettingsDirectory);
                    NotificationService.RotateLogFile(HistoryPath, 10L * 1024L * 1024L);
                    bool header = !File.Exists(HistoryPath) || new FileInfo(HistoryPath).Length == 0;
                    if (header) File.AppendAllText(HistoryPath, "Time\tMap\tId\tName\tAddress\tState\tRoundTrip\tStatus" + Environment.NewLine, Encoding.UTF8);
                    string[] fields = new string[]
                    {
                        now.ToString("o"), map.FilePath ?? "", device.Id.ToString(), Clean(device.Name), Clean(device.Address),
                        device.State.ToString(), device.LastRoundTripMs.ToString(), Clean(device.StatusText)
                    };
                    File.AppendAllText(HistoryPath, string.Join("\t", fields) + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }
        }

        public static List<HistoryEntry> ReadEntries(string mapPath, int? deviceId, int hours)
        {
            List<HistoryEntry> entries = new List<HistoryEntry>();
            if (!File.Exists(HistoryPath)) return entries;
            DateTime cutoff = DateTime.Now.AddHours(-Math.Max(1, hours));
            try
            {
                string[] lines;
                lock (sync) lines = File.ReadAllLines(HistoryPath);
                for (int i = 1; i < lines.Length; i++)
                {
                    string[] fields = lines[i].Split('\t');
                    if (fields.Length < 8) continue;
                    DateTime time;
                    if (!DateTime.TryParse(fields[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out time) || time < cutoff) continue;
                    if (!string.Equals(fields[1], mapPath ?? "", StringComparison.OrdinalIgnoreCase)) continue;
                    int id;
                    if (!int.TryParse(fields[2], out id) || (deviceId.HasValue && id != deviceId.Value)) continue;
                    DeviceState state;
                    if (!Enum.TryParse<DeviceState>(fields[5], true, out state)) state = DeviceState.Unknown;
                    long rtt;
                    long.TryParse(fields[6], out rtt);
                    entries.Add(new HistoryEntry { Time = time, MapPath = fields[1], DeviceId = id, DeviceName = fields[3], Address = fields[4], State = state, RoundTripMs = rtt, Status = fields[7] });
                }
            }
            catch { }
            entries.Sort(delegate(HistoryEntry a, HistoryEntry b) { return a.Time.CompareTo(b.Time); });
            if (entries.Count > 6000) entries.RemoveRange(0, entries.Count - 6000);
            return entries;
        }

        public static HistorySummary Summarize(List<HistoryEntry> entries)
        {
            HistorySummary summary = new HistorySummary();
            long totalRtt = 0;
            int rttCount = 0;
            DeviceState previous = DeviceState.Unknown;
            bool first = true;
            for (int i = 0; i < entries.Count; i++)
            {
                HistoryEntry entry = entries[i];
                summary.Samples++;
                if (entry.State == DeviceState.Online) summary.Online++;
                else if (entry.State == DeviceState.Offline) summary.Offline++;
                if (entry.State == DeviceState.Offline && (first || previous != DeviceState.Offline)) summary.Outages++;
                if (entry.State == DeviceState.Online && entry.RoundTripMs >= 0)
                {
                    totalRtt += entry.RoundTripMs;
                    rttCount++;
                    summary.MaximumMs = Math.Max(summary.MaximumMs, entry.RoundTripMs);
                }
                previous = entry.State;
                first = false;
            }
            int known = summary.Online + summary.Offline;
            summary.Availability = known > 0 ? summary.Online * 100.0 / known : 0;
            summary.AverageMs = rttCount > 0 ? totalRtt / (double)rttCount : 0;
            return summary;
        }

        private static string Clean(string value)
        {
            return (value ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ").Trim();
        }
    }

    public static class CsvDeviceImporter
    {
        public static int Import(NetworkMap map, string path)
        {
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            if (lines.Length == 0) return 0;
            int lineNumber = 0;
            while (lineNumber < lines.Length && string.IsNullOrWhiteSpace(lines[lineNumber])) lineNumber++;
            if (lineNumber >= lines.Length) return 0;
            List<string> first = ParseLine(lines[lineNumber]);
            bool hasHeader = ContainsHeader(first);
            Dictionary<string, int> headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (hasHeader)
            {
                for (int i = 0; i < first.Count; i++) headers[first[i].Trim()] = i;
                lineNumber++;
            }
            int imported = 0;
            for (; lineNumber < lines.Length; lineNumber++)
            {
                if (string.IsNullOrWhiteSpace(lines[lineNumber])) continue;
                List<string> row = ParseLine(lines[lineNumber]);
                string name = Get(row, headers, new string[] { "name", "名称", "设备名称", "设备" }, 0);
                string address = Get(row, headers, new string[] { "address", "地址", "ip", "路径" }, 1);
                if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(address)) continue;
                if (string.IsNullOrWhiteSpace(name)) name = address;
                DeviceNode device = new DeviceNode();
                device.Id = map.NextDeviceId();
                device.Name = name.Trim();
                device.Address = address.Trim();
                device.Group = ParseInt(Get(row, headers, new string[] { "group", "图标", "设备类型" }, 6), 4);
                device.Method = ParseMethod(Get(row, headers, new string[] { "method", "检测方式" }, 2));
                device.Port = Math.Max(1, Math.Min(65535, ParseInt(Get(row, headers, new string[] { "port", "端口" }, 3), 80)));
                device.CheckIntervalSeconds = Math.Max(0, ParseInt(Get(row, headers, new string[] { "interval", "检测周期" }, -1), 0));
                device.TimeoutMilliseconds = Math.Max(0, ParseInt(Get(row, headers, new string[] { "timeout", "超时" }, -1), 0));
                device.FailureThreshold = Math.Max(0, ParseInt(Get(row, headers, new string[] { "failures", "离线确认次数" }, -1), 0));
                device.RecoveryThreshold = Math.Max(0, ParseInt(Get(row, headers, new string[] { "recoveries", "恢复确认次数" }, -1), 0));
                int index = map.Devices.Count;
                int x = ParseInt(Get(row, headers, new string[] { "x", "left" }, 4), 60 + (index % 8) * 140);
                int y = ParseInt(Get(row, headers, new string[] { "y", "top" }, 5), 70 + (index / 8) * 110);
                device.Location = new Point(Math.Max(0, x), Math.Max(0, y));
                string image = ImageForGroup(device.Group);
                device.OnImage = "Images\\On\\" + image;
                device.OffImage = "Images\\Off\\" + image;
                map.Devices.Add(device);
                imported++;
            }
            return imported;
        }

        public static List<string> ParseLine(string line)
        {
            List<string> fields = new List<string>();
            StringBuilder field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (quoted && i + 1 < line.Length && line[i + 1] == '"') { field.Append('"'); i++; }
                    else quoted = !quoted;
                }
                else if (c == ',' && !quoted) { fields.Add(field.ToString().Trim()); field.Length = 0; }
                else field.Append(c);
            }
            fields.Add(field.ToString().Trim());
            return fields;
        }

        private static bool ContainsHeader(List<string> row)
        {
            for (int i = 0; i < row.Count; i++)
            {
                string value = row[i].Trim();
                if (string.Equals(value, "name", StringComparison.OrdinalIgnoreCase) || value == "名称" || value == "设备名称" || string.Equals(value, "address", StringComparison.OrdinalIgnoreCase) || value == "地址") return true;
            }
            return false;
        }

        private static string Get(List<string> row, Dictionary<string, int> headers, string[] names, int fallback)
        {
            for (int i = 0; i < names.Length; i++)
            {
                int index;
                if (headers.TryGetValue(names[i], out index) && index >= 0 && index < row.Count) return row[index];
            }
            return fallback >= 0 && fallback < row.Count ? row[fallback] : "";
        }

        private static int ParseInt(string value, int fallback)
        {
            int result;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out result) ? result : fallback;
        }

        private static MonitorMethod ParseMethod(string value)
        {
            string text = (value ?? "").Trim().ToLowerInvariant();
            if (text == "tcp" || text.Contains("端口")) return MonitorMethod.Tcp;
            if (text == "none" || text == "0" || text.Contains("不检测")) return MonitorMethod.None;
            if (text == "file" || text == "fileexists" || text.Contains("文件")) return MonitorMethod.FileExists;
            if (text == "folder" || text == "folderexists" || text.Contains("目录")) return MonitorMethod.FolderExists;
            return MonitorMethod.Icmp;
        }

        private static string ImageForGroup(int group)
        {
            switch (group)
            {
                case 1: return "Server.gif";
                case 2: return "WorkStation.gif";
                case 5: return "Laptop.gif";
                case 6: return "InternetServer.gif";
                case 7: return "MailServer.gif";
                case 8: return "Router.gif";
                case 19: return "Firewall.gif";
                case 23: return "Printer.gif";
                case 31: return "Network.gif";
                case 34: return "Switch.gif";
                default: return "Computer.gif";
            }
        }
    }

    public sealed class HistoryForm : Form
    {
        private readonly NetworkMap map;
        private readonly ComboBox deviceCombo = new ComboBox();
        private readonly Label summaryLabel = new Label();
        private readonly ResponseChart chart = new ResponseChart();
        private readonly ListView list = new ListView();

        private sealed class DeviceItem
        {
            public DeviceNode Device { get; set; }
            public override string ToString() { return Device.Name.Replace("\n", " ") + "（" + Device.Address + "）"; }
        }

        public HistoryForm(NetworkMap map, DeviceNode selected)
        {
            this.map = map;
            Text = "设备历史统计（最近 24 小时）";
            Font = new Font("Microsoft YaHei UI", 9f);
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(1000, 680);
            MinimumSize = new Size(760, 520);

            Panel top = new Panel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(10, 8, 10, 5) };
            Label caption = new Label { Text = "设备", AutoSize = true, Location = new Point(12, 13) };
            deviceCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            deviceCombo.Location = new Point(55, 9);
            deviceCombo.Width = 360;
            deviceCombo.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            summaryLabel.AutoSize = false;
            summaryLabel.Location = new Point(430, 9);
            summaryLabel.Height = 32;
            summaryLabel.Width = 520;
            summaryLabel.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            top.Controls.Add(caption);
            top.Controls.Add(deviceCombo);
            top.Controls.Add(summaryLabel);
            Controls.Add(top);

            chart.Dock = DockStyle.Top;
            chart.Height = 235;
            chart.Padding = new Padding(10);
            Controls.Add(chart);

            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.GridLines = true;
            list.Columns.Add("时间", 155);
            list.Columns.Add("状态", 70);
            list.Columns.Add("响应", 85);
            list.Columns.Add("详情", 590);
            Controls.Add(list);
            list.BringToFront();

            for (int i = 0; i < map.Devices.Count; i++) deviceCombo.Items.Add(new DeviceItem { Device = map.Devices[i] });
            deviceCombo.SelectedIndexChanged += delegate { LoadSelected(); };
            int selectedIndex = 0;
            for (int i = 0; i < deviceCombo.Items.Count; i++)
                if (((DeviceItem)deviceCombo.Items[i]).Device == selected) selectedIndex = i;
            if (deviceCombo.Items.Count > 0) deviceCombo.SelectedIndex = selectedIndex;
        }

        private void LoadSelected()
        {
            DeviceItem item = deviceCombo.SelectedItem as DeviceItem;
            if (item == null) return;
            List<HistoryEntry> entries = HistoryService.ReadEntries(map.FilePath, item.Device.Id, 24);
            HistorySummary summary = HistoryService.Summarize(entries);
            summaryLabel.Text = entries.Count == 0 ? "暂无历史记录，监控运行后会自动采集。" : string.Format("在线率 {0:F2}%　故障 {1} 次　平均 {2:F1} ms　峰值 {3} ms　样本 {4}", summary.Availability, summary.Outages, summary.AverageMs, summary.MaximumMs, summary.Samples);
            chart.Entries = entries;
            list.BeginUpdate();
            list.Items.Clear();
            int start = Math.Max(0, entries.Count - 300);
            for (int i = entries.Count - 1; i >= start; i--)
            {
                HistoryEntry entry = entries[i];
                ListViewItem row = new ListViewItem(entry.Time.ToString("yyyy-MM-dd HH:mm:ss"));
                row.SubItems.Add(entry.State == DeviceState.Online ? "在线" : entry.State == DeviceState.Offline ? "离线" : entry.State == DeviceState.Paused ? "已暂停" : "未知");
                row.SubItems.Add(entry.RoundTripMs >= 0 ? entry.RoundTripMs + " ms" : "-");
                row.SubItems.Add(entry.Status);
                row.ForeColor = entry.State == DeviceState.Online ? Color.DarkGreen : entry.State == DeviceState.Offline ? Color.DarkRed : Color.DimGray;
                list.Items.Add(row);
            }
            list.EndUpdate();
        }
    }

    public sealed class ResponseChart : Control
    {
        private List<HistoryEntry> entries = new List<HistoryEntry>();

        public List<HistoryEntry> Entries
        {
            get { return entries; }
            set { entries = value ?? new List<HistoryEntry>(); Invalidate(); }
        }

        public ResponseChart()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle plot = new Rectangle(55, 25, Math.Max(10, Width - 80), Math.Max(10, Height - 65));
            using (Pen border = new Pen(Color.FromArgb(210, 220, 228))) g.DrawRectangle(border, plot);
            using (Font font = new Font("Microsoft YaHei UI", 9f))
            {
                g.DrawString("响应时间（ms）", font, Brushes.DimGray, 8, 5);
                if (entries.Count < 2)
                {
                    using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString("暂无足够的历史数据", font, Brushes.Gray, plot, format);
                    return;
                }
                long maximum = 50;
                int samples = 0;
                for (int i = 0; i < entries.Count; i++) if (entries[i].State == DeviceState.Online && entries[i].RoundTripMs >= 0) { maximum = Math.Max(maximum, entries[i].RoundTripMs); samples++; }
                for (int i = 1; i < 4; i++)
                {
                    int y = plot.Bottom - plot.Height * i / 4;
                    using (Pen grid = new Pen(Color.FromArgb(235, 239, 242))) g.DrawLine(grid, plot.Left, y, plot.Right, y);
                    g.DrawString((maximum * i / 4).ToString(), font, Brushes.Gray, 4, y - 8);
                }
                if (samples == 0)
                {
                    g.DrawString("当前记录中没有在线响应数据", font, Brushes.Gray, plot.Left + 15, plot.Top + 15);
                    return;
                }
                PointF previous = PointF.Empty;
                bool hasPrevious = false;
                using (Pen line = new Pen(Color.FromArgb(35, 137, 240), 2f))
                using (Brush pointBrush = new SolidBrush(Color.FromArgb(35, 137, 240)))
                {
                    for (int i = 0; i < entries.Count; i++)
                    {
                        HistoryEntry entry = entries[i];
                        if (entry.State != DeviceState.Online || entry.RoundTripMs < 0) { hasPrevious = false; continue; }
                        float x = plot.Left + plot.Width * i / (float)(entries.Count - 1);
                        float y = plot.Bottom - plot.Height * entry.RoundTripMs / (float)maximum;
                        PointF point = new PointF(x, y);
                        if (hasPrevious) g.DrawLine(line, previous, point);
                        if (entries.Count <= 300) g.FillEllipse(pointBrush, x - 2, y - 2, 4, 4);
                        previous = point;
                        hasPrevious = true;
                    }
                }
                if (entries.Count > 0)
                {
                    g.DrawString(entries[0].Time.ToString("HH:mm"), font, Brushes.Gray, plot.Left, plot.Bottom + 8);
                    string end = entries[entries.Count - 1].Time.ToString("HH:mm");
                    SizeF size = g.MeasureString(end, font);
                    g.DrawString(end, font, Brushes.Gray, plot.Right - size.Width, plot.Bottom + 8);
                }
            }
        }
    }
}

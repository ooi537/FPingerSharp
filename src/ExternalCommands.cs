using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed class ExternalCommandSetting
    {
        public ExternalCommandSetting()
        {
            Name = "";
            Application = "";
            Arguments = "";
        }
        public string Name { get; set; }
        public string Application { get; set; }
        public string Arguments { get; set; }
        public ExternalCommandSetting Clone()
        {
            return new ExternalCommandSetting { Name = Name, Application = Application, Arguments = Arguments };
        }
    }

    public static class DnsAddressCache
    {
        private static readonly object sync = new object();
        private static readonly Dictionary<string, IPAddress> cache = new Dictionary<string, IPAddress>(StringComparer.OrdinalIgnoreCase);

        public static async Task<string> ResolveAsync(string host, CancellationToken token)
        {
            host = (host ?? "").Trim();
            if (host.Length == 0) return host;
            IPAddress address;
            if (IPAddress.TryParse(host, out address)) return host;
            lock (sync)
            {
                if (cache.TryGetValue(host, out address)) return address.ToString();
            }
            Task<IPAddress[]> task = Dns.GetHostAddressesAsync(host);
            Task completed = await Task.WhenAny(task, Task.Delay(3000, token)).ConfigureAwait(false);
            if (completed != task)
            {
                token.ThrowIfCancellationRequested();
                throw new TimeoutException("DNS 解析超时：" + host);
            }
            IPAddress[] addresses = await task.ConfigureAwait(false);
            address = addresses.FirstOrDefault(delegate(IPAddress a) { return a.AddressFamily == AddressFamily.InterNetwork; });
            if (address == null && addresses.Length > 0) address = addresses[0];
            if (address == null) throw new InvalidOperationException("DNS 未返回地址：" + host);
            lock (sync) cache[host] = address;
            return address.ToString();
        }

        public static string GetCachedOrOriginal(string host)
        {
            IPAddress address;
            lock (sync)
            {
                if (host != null && cache.TryGetValue(host, out address)) return address.ToString();
            }
            return host ?? "";
        }

        public static int Clear()
        {
            lock (sync)
            {
                int count = cache.Count;
                cache.Clear();
                return count;
            }
        }

        public static int Count
        {
            get { lock (sync) return cache.Count; }
        }
    }

    public static class ExternalCommandService
    {
        public static string Expand(string value, DeviceNode device)
        {
            if (device == null) return value ?? "";
            return (value ?? "")
                .Replace("%Name", device.Name ?? "")
                .Replace("%Address", device.Address ?? "")
                .Replace("%IP", DnsAddressCache.GetCachedOrOriginal(device.Address))
                .Replace("%Port", device.Port.ToString())
                .Replace("%State", device.StateText)
                .Replace("%Status", device.StatusText ?? "")
                .Replace("%Time", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        }

        public static void Run(ExternalCommandSetting command, DeviceNode device)
        {
            if (command == null || device == null) return;
            string application = Expand(command.Application, device).Trim();
            if (application.Length == 0) throw new InvalidOperationException("外部命令的程序或网址为空。");
            ProcessStartInfo start = new ProcessStartInfo();
            start.FileName = application;
            start.Arguments = Expand(command.Arguments, device);
            start.UseShellExecute = true;
            try
            {
                if (File.Exists(application)) start.WorkingDirectory = Path.GetDirectoryName(application);
            }
            catch { }
            Process.Start(start);
        }

        public static void RunBuiltIn(string action, DeviceNode device)
        {
            if (device == null) return;
            string address = device.Address;
            switch (action)
            {
                case "Explorer": Process.Start("explorer.exe", "\"\\\\" + address + "\""); break;
                case "Http": Process.Start("http://" + address); break;
                case "Https": Process.Start("https://" + address); break;
                case "Rdp": Process.Start("mstsc.exe", "/v:" + address); break;
                case "Ssh": Process.Start("cmd.exe", "/k ssh " + address); break;
                case "ContinuousPing": Process.Start("cmd.exe", "/k ping -t " + address); break;
                case "CopyAddress": Clipboard.SetText(address ?? ""); break;
                default: throw new InvalidOperationException("未知设备命令：" + action);
            }
        }
    }

    public sealed class ExternalCommandsForm : Form
    {
        private readonly List<ExternalCommandSetting> commands;
        private readonly ListView list = new ListView();

        public ExternalCommandsForm(List<ExternalCommandSetting> commands)
        {
            this.commands = commands;
            Text = "管理外部命令";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(720, 440);
            MinimumSize = new Size(600, 360);
            Font = new Font("Microsoft YaHei UI", 9f);
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.MultiSelect = false;
            list.Columns.Add("名称", 170);
            list.Columns.Add("程序 / 网址", 280);
            list.Columns.Add("参数", 230);
            list.DoubleClick += delegate { EditSelected(); };
            Panel buttons = new Panel { Dock = DockStyle.Right, Width = 135, Padding = new Padding(10) };
            Button add = CreateButton("添加...", 15, delegate { EditCommand(null); });
            Button edit = CreateButton("编辑...", 55, delegate { EditSelected(); });
            Button remove = CreateButton("删除", 95, delegate { RemoveSelected(); });
            Button up = CreateButton("上移", 150, delegate { MoveSelected(-1); });
            Button down = CreateButton("下移", 190, delegate { MoveSelected(1); });
            Label help = new Label
            {
                Text = "可用参数：\r\n%Name\r\n%Address\r\n%IP\r\n%Port\r\n%State\r\n%Status\r\n%Time",
                AutoSize = false,
                Bounds = new Rectangle(10, 250, 115, 140)
            };
            Button close = new Button { Text = "关闭", DialogResult = DialogResult.OK, Bounds = new Rectangle(10, 385, 105, 30), Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
            buttons.Controls.Add(add);
            buttons.Controls.Add(edit);
            buttons.Controls.Add(remove);
            buttons.Controls.Add(up);
            buttons.Controls.Add(down);
            buttons.Controls.Add(help);
            buttons.Controls.Add(close);
            buttons.Resize += delegate { close.Top = buttons.Height - 45; };
            Controls.Add(list);
            Controls.Add(buttons);
            AcceptButton = close;
            CancelButton = close;
            RefreshList();
        }

        private Button CreateButton(string text, int top, EventHandler action)
        {
            Button button = new Button { Text = text, Bounds = new Rectangle(10, top, 105, 32) };
            button.Click += action;
            return button;
        }

        private void RefreshList()
        {
            list.Items.Clear();
            for (int i = 0; i < commands.Count; i++)
            {
                ListViewItem item = new ListViewItem(commands[i].Name);
                item.SubItems.Add(commands[i].Application);
                item.SubItems.Add(commands[i].Arguments);
                item.Tag = commands[i];
                list.Items.Add(item);
            }
        }

        private void EditSelected()
        {
            if (list.SelectedItems.Count == 0) return;
            EditCommand(list.SelectedItems[0].Tag as ExternalCommandSetting);
        }

        private void EditCommand(ExternalCommandSetting command)
        {
            using (ExternalCommandEditForm form = new ExternalCommandEditForm(command))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                if (command == null) commands.Add(form.Command);
                else
                {
                    command.Name = form.Command.Name;
                    command.Application = form.Command.Application;
                    command.Arguments = form.Command.Arguments;
                }
                RefreshList();
                DialogResult = DialogResult.OK;
            }
        }

        private void RemoveSelected()
        {
            if (list.SelectedItems.Count == 0) return;
            ExternalCommandSetting command = list.SelectedItems[0].Tag as ExternalCommandSetting;
            if (MessageBox.Show(this, "删除命令“" + command.Name + "”？", "外部命令", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            commands.Remove(command);
            RefreshList();
            DialogResult = DialogResult.OK;
        }

        private void MoveSelected(int direction)
        {
            if (list.SelectedItems.Count == 0) return;
            ExternalCommandSetting command = list.SelectedItems[0].Tag as ExternalCommandSetting;
            int index = commands.IndexOf(command);
            int target = index + direction;
            if (target < 0 || target >= commands.Count) return;
            commands.RemoveAt(index);
            commands.Insert(target, command);
            RefreshList();
            for (int i = 0; i < list.Items.Count; i++) if (list.Items[i].Tag == command) list.Items[i].Selected = true;
            DialogResult = DialogResult.OK;
        }
    }

    public sealed class ExternalCommandEditForm : Form
    {
        private readonly TextBox name = new TextBox();
        private readonly TextBox application = new TextBox();
        private readonly TextBox arguments = new TextBox();
        public ExternalCommandSetting Command { get; private set; }

        public ExternalCommandEditForm(ExternalCommandSetting existing)
        {
            Command = existing == null ? new ExternalCommandSetting() : existing.Clone();
            Text = existing == null ? "添加外部命令" : "编辑外部命令";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(570, 225);
            Font = new Font("Microsoft YaHei UI", 9f);
            Label nameLabel = new Label { Text = "显示名称", AutoSize = true, Location = new Point(18, 24) };
            Label applicationLabel = new Label { Text = "程序或网址", AutoSize = true, Location = new Point(18, 70) };
            Label argumentsLabel = new Label { Text = "命令参数", AutoSize = true, Location = new Point(18, 116) };
            name.SetBounds(105, 18, 440, 28);
            application.SetBounds(105, 64, 365, 28);
            arguments.SetBounds(105, 110, 440, 28);
            name.Text = Command.Name;
            application.Text = Command.Application;
            arguments.Text = Command.Arguments;
            Button browse = new Button { Text = "浏览...", Bounds = new Rectangle(478, 63, 67, 29) };
            browse.Click += delegate
            {
                using (OpenFileDialog dialog = new OpenFileDialog { Filter = "程序 (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|所有文件|*.*" })
                    if (dialog.ShowDialog(this) == DialogResult.OK) application.Text = dialog.FileName;
            };
            Button ok = new Button { Text = "确定", Bounds = new Rectangle(350, 168, 90, 32) };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Bounds = new Rectangle(455, 168, 90, 32) };
            ok.Click += delegate
            {
                if (string.IsNullOrWhiteSpace(name.Text) || string.IsNullOrWhiteSpace(application.Text))
                {
                    MessageBox.Show(this, "名称和程序/网址不能为空。", "外部命令", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                Command.Name = name.Text.Trim();
                Command.Application = application.Text.Trim();
                Command.Arguments = arguments.Text;
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(nameLabel);
            Controls.Add(applicationLabel);
            Controls.Add(argumentsLabel);
            Controls.Add(name);
            Controls.Add(application);
            Controls.Add(arguments);
            Controls.Add(browse);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}

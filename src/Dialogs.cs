using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed class DeviceEditForm : Form
    {
        private readonly DeviceNode device;
        private readonly TextBox nameText = new TextBox();
        private readonly TextBox addressText = new TextBox();
        private readonly ComboBox iconCombo = new ComboBox();
        private readonly ComboBox methodCombo = new ComboBox();
        private readonly NumericUpDown portNumber = new NumericUpDown();
        private readonly NumericUpDown intervalNumber = new NumericUpDown();
        private readonly NumericUpDown timeoutNumber = new NumericUpDown();
        private readonly NumericUpDown failureNumber = new NumericUpDown();
        private readonly NumericUpDown recoveryNumber = new NumericUpDown();
        private readonly CheckBox pausedCheck = new CheckBox();
        private readonly Button extraAddrButton = new Button();

        private sealed class MethodChoice
        {
            public MonitorMethod Method { get; set; }
            public string Text { get; set; }
            public override string ToString() { return Text; }
        }

        private sealed class IconChoice
        {
            public string Name { get; set; }
            public int Group { get; set; }
            public string Image { get; set; }
            public bool IsCustom { get; set; }
            public override string ToString() { return Name; }
        }

        public DeviceEditForm(DeviceNode device)
        {
            this.device = device;
            Text = "设备属性";
            Font = new Font("Microsoft YaHei UI", 9f);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(480, 500);

            iconCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            methodCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            portNumber.Minimum = 1;
            portNumber.Maximum = 65535;
            portNumber.Value = 80;
            intervalNumber.Maximum = 3600;
            timeoutNumber.Maximum = 60000;
            timeoutNumber.Increment = 500;
            failureNumber.Maximum = 20;
            recoveryNumber.Maximum = 20;
            pausedCheck.Text = "暂停检测此设备（检测参数填 0 表示跟随全局设置）";

            AddMethods();
            AddIcons();

            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.Padding = new Padding(14);
            table.ColumnCount = 2;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            table.RowCount = 12;
            for (int i = 0; i < 10; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            AddRow(table, 0, "显示名称", nameText);
            AddRow(table, 1, "地址 / 路径", addressText);
            AddRow(table, 2, "设备图标", iconCombo);
            AddRow(table, 3, "检测方式", methodCombo);
            AddRow(table, 4, "TCP 端口", portNumber);
            AddRow(table, 5, "检测周期（秒）", intervalNumber);
            AddRow(table, 6, "超时（毫秒）", timeoutNumber);
            AddRow(table, 7, "离线确认次数", failureNumber);
            AddRow(table, 8, "恢复确认次数", recoveryNumber);
            table.SetColumnSpan(pausedCheck, 2);
            pausedCheck.Dock = DockStyle.Fill;
            table.Controls.Add(pausedCheck, 0, 9);
            extraAddrButton.Text = "附加地址...";
            extraAddrButton.Dock = DockStyle.Fill;
            extraAddrButton.Click += ExtraAddrButtonClick;
            table.Controls.Add(new Label { Text = "附加地址", TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill }, 0, 10);
            table.Controls.Add(extraAddrButton, 1, 10);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 82 };
            Button ok = new Button { Text = "确定", Width = 82 };
            ok.Click += OkClick;
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            table.SetColumnSpan(buttons, 2);
            table.Controls.Add(buttons, 0, 11);
            Controls.Add(table);
            AcceptButton = ok;
            CancelButton = cancel;

            nameText.Text = device.Name;
            addressText.Text = device.Address;
            pausedCheck.Checked = device.IsPaused;
            for (int i = 0; i < methodCombo.Items.Count; i++)
                if (((MethodChoice)methodCombo.Items[i]).Method == device.Method) methodCombo.SelectedIndex = i;
            if (methodCombo.SelectedIndex < 0) methodCombo.SelectedIndex = 1;
            portNumber.Value = Math.Max(1, Math.Min(65535, device.Port));
            intervalNumber.Value = Math.Max(0, Math.Min(3600, device.CheckIntervalSeconds));
            timeoutNumber.Value = Math.Max(0, Math.Min(60000, device.TimeoutMilliseconds));
            failureNumber.Value = Math.Max(0, Math.Min(20, device.FailureThreshold));
            recoveryNumber.Value = Math.Max(0, Math.Min(20, device.RecoveryThreshold));
            SelectIcon(device.Group);
        }

        private void AddMethods()
        {
            methodCombo.Items.Add(new MethodChoice { Method = MonitorMethod.None, Text = "不主动检测（装饰或绑定节点）" });
            methodCombo.Items.Add(new MethodChoice { Method = MonitorMethod.Icmp, Text = "ICMP Ping" });
            methodCombo.Items.Add(new MethodChoice { Method = MonitorMethod.Tcp, Text = "TCP 端口连接" });
            methodCombo.Items.Add(new MethodChoice { Method = MonitorMethod.FileExists, Text = "文件是否存在" });
            methodCombo.Items.Add(new MethodChoice { Method = MonitorMethod.FolderExists, Text = "目录是否存在" });
        }

        private void AddIcons()
        {
            AddIcon("服务器", 1, "Server.png", false);
            AddIcon("交换机", 15, "Switch.png", false);
            AddIcon("核心交换机", 34, "Core-Switch.png", false);
            AddIcon("路由器", 8, "Router.png", false);
            AddIcon("防火墙", 19, "Firewall.png", false);
            AppSettings loaded = AppSettings.Load();
            if (loaded.CustomDeviceTypes != null)
            {
                for (int i = 0; i < loaded.CustomDeviceTypes.Count; i++)
                {
                    CustomDeviceType custom = loaded.CustomDeviceTypes[i];
                    if (custom == null || string.IsNullOrWhiteSpace(custom.Name)) continue;
                    AddIcon(custom.Name, custom.Group, custom.IconPath, true);
                }
            }
        }

        private void AddIcon(string name, int group, string image, bool isCustom)
        {
            iconCombo.Items.Add(new IconChoice { Name = name, Group = group, Image = image, IsCustom = isCustom });
        }

        private void SelectIcon(int group)
        {
            for (int i = 0; i < iconCombo.Items.Count; i++)
                if (((IconChoice)iconCombo.Items[i]).Group == group) iconCombo.SelectedIndex = i;
            if (iconCombo.SelectedIndex < 0) iconCombo.SelectedIndex = 0;
        }

        private static void AddRow(TableLayoutPanel table, int row, string label, Control control)
        {
            Label caption = new Label { Text = label, TextAlign = ContentAlignment.MiddleLeft, Dock = DockStyle.Fill };
            control.Dock = DockStyle.Fill;
            table.Controls.Add(caption, 0, row);
            table.Controls.Add(control, 1, row);
        }

        private void ExtraAddrButtonClick(object sender, EventArgs e)
        {
            using (ExtraAddressesForm form = new ExtraAddressesForm(device.AdditionalAddresses))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                    device.AdditionalAddresses = form.Addresses;
            }
        }

        private void OkClick(object sender, EventArgs e)
        {
            MethodChoice method = (MethodChoice)methodCombo.SelectedItem;
            if (string.IsNullOrWhiteSpace(nameText.Text))
            {
                MessageBox.Show(this, "请输入设备名称。", "设备属性", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (method.Method != MonitorMethod.None && string.IsNullOrWhiteSpace(addressText.Text))
            {
                MessageBox.Show(this, "主动检测需要填写地址或路径。", "设备属性", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            IconChoice icon = (IconChoice)iconCombo.SelectedItem;
            device.Name = nameText.Text.Trim();
            device.Address = addressText.Text.Trim();
            device.Group = icon.Group;
            device.CustomIconPath = icon.IsCustom ? icon.Image : "";
            device.OnImage = icon.IsCustom ? icon.Image : "Images\\On\\" + icon.Image;
            device.OffImage = icon.IsCustom ? icon.Image : "Images\\Off\\" + icon.Image;
            device.Method = method.Method;
            device.Port = (int)portNumber.Value;
            device.CheckIntervalSeconds = (int)intervalNumber.Value;
            device.TimeoutMilliseconds = (int)timeoutNumber.Value;
            device.FailureThreshold = (int)failureNumber.Value;
            device.RecoveryThreshold = (int)recoveryNumber.Value;
            device.IsPaused = pausedCheck.Checked;
            if (device.IsPaused) device.State = DeviceState.Paused;
            else if (device.State == DeviceState.Paused) device.State = DeviceState.Unknown;
            device.ConsecutiveFailures = 0;
            device.ConsecutiveSuccesses = 0;
            device.NextCheck = DateTime.MinValue;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public sealed class SettingsForm : Form
    {
        private readonly NumericUpDown intervalNumber = new NumericUpDown();
        private readonly NumericUpDown timeoutNumber = new NumericUpDown();
        private readonly NumericUpDown maxParallelNumber = new NumericUpDown();
        private readonly NumericUpDown failureNumber = new NumericUpDown();
        private readonly NumericUpDown recoveryNumber = new NumericUpDown();
        private readonly NumericUpDown cooldownNumber = new NumericUpDown();
        private readonly CheckBox soundCheck = new CheckBox();
        private readonly CheckBox trayCheck = new CheckBox();
        private readonly CheckBox smtpEnabledCheck = new CheckBox();
        private readonly TextBox smtpServerText = new TextBox();
        private readonly NumericUpDown smtpPortNumber = new NumericUpDown();
        private readonly CheckBox smtpSslCheck = new CheckBox();
        private readonly TextBox smtpUserText = new TextBox();
        private readonly TextBox smtpPasswordText = new TextBox();
        private readonly TextBox mailFromText = new TextBox();
        private readonly TextBox mailToText = new TextBox();
        private readonly Button testMailButton = new Button { Text = "发送测试邮件" };

        public AppSettings Settings { get; private set; }

        public SettingsForm(AppSettings source)
        {
            Settings = new AppSettings();
            source.CopyTo(Settings);
            Text = "监控与通知设置";
            Font = new Font("Microsoft YaHei UI", 9f);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(560, 570);

            intervalNumber.Minimum = 2; intervalNumber.Maximum = 3600;
            timeoutNumber.Minimum = 100; timeoutNumber.Maximum = 60000; timeoutNumber.Increment = 500;
            maxParallelNumber.Minimum = 1; maxParallelNumber.Maximum = 64;
            failureNumber.Minimum = 1; failureNumber.Maximum = 20;
            recoveryNumber.Minimum = 1; recoveryNumber.Maximum = 20;
            cooldownNumber.Minimum = 0; cooldownNumber.Maximum = 86400;
            smtpPortNumber.Minimum = 1; smtpPortNumber.Maximum = 65535;
            soundCheck.Text = "状态变化时播放声音";
            trayCheck.Text = "状态变化时显示托盘通知";
            smtpEnabledCheck.Text = "启用邮件通知";
            smtpSslCheck.Text = "使用 SSL/TLS";
            smtpPasswordText.PasswordChar = '*';

            TabControl tabs = new TabControl { Dock = DockStyle.Fill };
            TabPage general = new TabPage("常规");
            TabPage email = new TabPage("邮件通知");
            tabs.TabPages.Add(general);
            tabs.TabPages.Add(email);

            TableLayoutPanel generalTable = CreateTable(9);
            AddRow(generalTable, 0, "检测周期（秒）", intervalNumber);
            AddRow(generalTable, 1, "超时（毫秒）", timeoutNumber);
            AddRow(generalTable, 2, "最大并行检测数", maxParallelNumber);
            AddRow(generalTable, 3, "离线确认次数", failureNumber);
            AddRow(generalTable, 4, "恢复确认次数", recoveryNumber);
            AddRow(generalTable, 5, "通知冷却（秒）", cooldownNumber);
            AddWide(generalTable, 6, soundCheck);
            AddWide(generalTable, 7, trayCheck);
            Label note = new Label { Text = "提示：0 秒通知冷却表示不限制。设备属性中的参数填 0 时继承这里的全局设置。", Dock = DockStyle.Fill, ForeColor = Color.DimGray };
            AddWide(generalTable, 8, note);
            general.Controls.Add(generalTable);

            TableLayoutPanel emailTable = CreateTable(9);
            AddWide(emailTable, 0, smtpEnabledCheck);
            AddRow(emailTable, 1, "SMTP 服务器", smtpServerText);
            AddRow(emailTable, 2, "端口", smtpPortNumber);
            AddWide(emailTable, 3, smtpSslCheck);
            AddRow(emailTable, 4, "账号", smtpUserText);
            AddRow(emailTable, 5, "密码", smtpPasswordText);
            AddRow(emailTable, 6, "发件人", mailFromText);
            AddRow(emailTable, 7, "收件人（;分隔）", mailToText);
            testMailButton.Dock = DockStyle.Left;
            testMailButton.Width = 140;
            testMailButton.Click += TestMailClick;
            AddWide(emailTable, 8, testMailButton);
            email.Controls.Add(emailTable);

            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 45, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 12, 0) };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 82 };
            Button ok = new Button { Text = "保存", Width = 82 };
            ok.Click += OkClick;
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);

            Controls.Add(tabs);
            Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;

            intervalNumber.Value = Math.Max(2, Math.Min(3600, Settings.CheckIntervalSeconds));
            timeoutNumber.Value = Math.Max(100, Math.Min(60000, Settings.TimeoutMilliseconds));
            maxParallelNumber.Value = Math.Max(1, Math.Min(64, Settings.MaxParallelChecks));
            failureNumber.Value = Math.Max(1, Math.Min(20, Settings.FailureThreshold));
            recoveryNumber.Value = Math.Max(1, Math.Min(20, Settings.RecoveryThreshold));
            cooldownNumber.Value = Math.Max(0, Math.Min(86400, Settings.NotificationCooldownSeconds));
            soundCheck.Checked = Settings.SoundEnabled;
            trayCheck.Checked = Settings.TrayNotifications;
            smtpEnabledCheck.Checked = Settings.SmtpEnabled;
            smtpServerText.Text = Settings.SmtpServer;
            smtpPortNumber.Value = Math.Max(1, Math.Min(65535, Settings.SmtpPort));
            smtpSslCheck.Checked = Settings.SmtpEnableSsl;
            smtpUserText.Text = Settings.SmtpUserName;
            smtpPasswordText.Text = Settings.SmtpPassword;
            mailFromText.Text = Settings.MailFrom;
            mailToText.Text = Settings.MailTo;
        }

        private static TableLayoutPanel CreateTable(int rows)
        {
            TableLayoutPanel table = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(14), ColumnCount = 2, RowCount = rows };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < rows; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
            return table;
        }

        private static void AddRow(TableLayoutPanel table, int row, string text, Control control)
        {
            Label label = new Label { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            control.Dock = DockStyle.Fill;
            table.Controls.Add(label, 0, row);
            table.Controls.Add(control, 1, row);
        }

        private static void AddWide(TableLayoutPanel table, int row, Control control)
        {
            control.Dock = DockStyle.Fill;
            table.SetColumnSpan(control, 2);
            table.Controls.Add(control, 0, row);
        }

        private void TestMailClick(object sender, EventArgs e)
        {
            try
            {
                Settings.SmtpServer = smtpServerText.Text.Trim();
                Settings.SmtpPort = (int)smtpPortNumber.Value;
                Settings.SmtpEnableSsl = smtpSslCheck.Checked;
                Settings.SmtpUserName = smtpUserText.Text.Trim();
                Settings.SmtpPassword = smtpPasswordText.Text;
                Settings.MailFrom = mailFromText.Text.Trim();
                Settings.MailTo = mailToText.Text.Trim();
                Cursor = Cursors.WaitCursor;
                NotificationService.SendTestMail(Settings);
                MessageBox.Show(this, "测试邮件已发送。", "邮件测试", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "测试邮件发送失败：\r\n" + ex.Message, "邮件测试", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { Cursor = Cursors.Default; }
        }

        private void OkClick(object sender, EventArgs e)
        {
            if (smtpEnabledCheck.Checked && (string.IsNullOrWhiteSpace(smtpServerText.Text) || string.IsNullOrWhiteSpace(mailFromText.Text) || string.IsNullOrWhiteSpace(mailToText.Text)))
            {
                MessageBox.Show(this, "启用邮件通知时，SMTP 服务器、发件人和收件人不能为空。", "设置", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Settings.CheckIntervalSeconds = (int)intervalNumber.Value;
            Settings.TimeoutMilliseconds = (int)timeoutNumber.Value;
            Settings.MaxParallelChecks = (int)maxParallelNumber.Value;
            Settings.FailureThreshold = (int)failureNumber.Value;
            Settings.RecoveryThreshold = (int)recoveryNumber.Value;
            Settings.NotificationCooldownSeconds = (int)cooldownNumber.Value;
            Settings.SoundEnabled = soundCheck.Checked;
            Settings.TrayNotifications = trayCheck.Checked;
            Settings.SmtpEnabled = smtpEnabledCheck.Checked;
            Settings.SmtpServer = smtpServerText.Text.Trim();
            Settings.SmtpPort = (int)smtpPortNumber.Value;
            Settings.SmtpEnableSsl = smtpSslCheck.Checked;
            Settings.SmtpUserName = smtpUserText.Text.Trim();
            Settings.SmtpPassword = smtpPasswordText.Text;
            Settings.MailFrom = mailFromText.Text.Trim();
            Settings.MailTo = mailToText.Text.Trim();
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public sealed class ExtraAddressesForm : Form
    {
        private readonly ListView list = new ListView();
        private readonly TextBox addressText = new TextBox();
        private readonly Button addButton = new Button();
        private readonly Button deleteButton = new Button();
        public List<string> Addresses { get; private set; }

        public ExtraAddressesForm(List<string> existing)
        {
            Addresses = new List<string>();
            if (existing != null) Addresses.AddRange(existing);
            Text = "附加地址";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(400, 320);
            Font = new Font("Microsoft YaHei UI", 9f);
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.Columns.Add("附加 IP / 地址", 360);
            RefreshList();
            Panel edit = new Panel { Dock = DockStyle.Top, Height = 70, Padding = new Padding(10) };
            Label caption = new Label { Text = "输入附加地址：", AutoSize = true, Location = new Point(10, 8) };
            addressText.Location = new Point(100, 5);
            addressText.Width = 270;
            addButton.Text = "添加";
            addButton.Location = new Point(10, 36);
            addButton.Size = new Size(80, 28);
            addButton.Click += delegate
            {
                string addr = addressText.Text.Trim();
                if (addr.Length == 0) return;
                if (!Addresses.Contains(addr)) Addresses.Add(addr);
                addressText.Clear();
                RefreshList();
            };
            deleteButton.Text = "删除选中";
            deleteButton.Location = new Point(95, 36);
            deleteButton.Size = new Size(90, 28);
            deleteButton.Click += delegate
            {
                if (list.SelectedIndices.Count == 0) return;
                Addresses.RemoveAt(list.SelectedIndices[0]);
                RefreshList();
            };
            edit.Controls.Add(caption);
            edit.Controls.Add(addressText);
            edit.Controls.Add(addButton);
            edit.Controls.Add(deleteButton);
            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 40, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 12, 0) };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Width = 82 };
            Button ok = new Button { Text = "确定", Width = 82 };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            Controls.Add(list);
            Controls.Add(edit);
            Controls.Add(buttons);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void RefreshList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < Addresses.Count; i++)
            {
                ListViewItem item = new ListViewItem(Addresses[i]);
                item.Tag = i;
                list.Items.Add(item);
            }
            list.EndUpdate();
        }
    }

    public sealed class CustomIconManagerForm : Form
    {
        private readonly NetworkMap map;
        private readonly ListView list = new ListView();
        private readonly CheckBox customOnlyCheck = new CheckBox();
        private readonly Button changeButton = new Button();
        private readonly Button clearButton = new Button();
        private readonly Button clearAllButton = new Button();
        public bool Changed { get; private set; }

        public CustomIconManagerForm(NetworkMap map)
        {
            this.map = map;
            Text = "自定义图标管理";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(680, 460);
            Font = new Font("Microsoft YaHei UI", 9f);

            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.MultiSelect = true;
            list.GridLines = true;
            list.HideSelection = false;
            list.Columns.Add("设备名称", 200);
            list.Columns.Add("自定义图标路径", 300);
            list.Columns.Add("图标状态", 100);
            RefreshList();

            Panel top = new Panel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(10, 6, 10, 0) };
            customOnlyCheck.Text = "仅显示使用自定义图标的设备";
            customOnlyCheck.AutoSize = true;
            customOnlyCheck.Location = new Point(10, 6);
            customOnlyCheck.CheckedChanged += delegate { RefreshList(); };
            top.Controls.Add(customOnlyCheck);

            FlowLayoutPanel buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 48, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(10, 8, 10, 0) };
            changeButton.Text = "更换图标...";
            changeButton.Size = new Size(120, 30);
            changeButton.Click += ChangeIconClick;
            clearButton.Text = "清除自定义图标";
            clearButton.Size = new Size(140, 30);
            clearButton.Click += ClearIconClick;
            clearAllButton.Text = "清除全部自定义图标";
            clearAllButton.Size = new Size(170, 30);
            clearAllButton.Click += ClearAllClick;
            Button closeButton = new Button { Text = "关闭", DialogResult = DialogResult.OK, Size = new Size(90, 30) };
            buttons.Controls.Add(changeButton);
            buttons.Controls.Add(clearButton);
            buttons.Controls.Add(clearAllButton);
            buttons.Controls.Add(closeButton);

            Controls.Add(list);
            Controls.Add(top);
            Controls.Add(buttons);
            AcceptButton = closeButton;
            CancelButton = closeButton;
        }

        private void RefreshList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < map.Devices.Count; i++)
            {
                DeviceNode device = map.Devices[i];
                if (customOnlyCheck.Checked && string.IsNullOrEmpty(device.CustomIconPath)) continue;
                ListViewItem item = new ListViewItem(device.Name ?? "");
                item.SubItems.Add(string.IsNullOrEmpty(device.CustomIconPath) ? "—" : device.CustomIconPath);
                item.SubItems.Add(string.IsNullOrEmpty(device.CustomIconPath) ? "默认图标" : "自定义");
                item.Tag = device;
                list.Items.Add(item);
            }
            list.EndUpdate();
        }

        private IEnumerable<DeviceNode> SelectedDevices()
        {
            for (int i = 0; i < list.SelectedIndices.Count; i++)
                yield return (DeviceNode)list.Items[list.SelectedIndices[i]].Tag;
        }

        private void ChangeIconClick(object sender, EventArgs e)
        {
            if (list.SelectedIndices.Count == 0)
            {
                MessageBox.Show(this, "请先选择一个或多个设备。", "自定义图标管理", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Filter = "图片文件 (*.png;*.jpg;*.bmp;*.gif)|*.png;*.jpg;*.bmp;*.gif|所有文件 (*.*)|*.*";
                dialog.Title = "选择自定义设备图标";
                dialog.Multiselect = true;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string targetDir = Path.Combine(map.RootDirectory, @"Images\Custom");
                Directory.CreateDirectory(targetDir);
                string fileName = Path.GetFileName(dialog.FileNames[0]);
                if (string.IsNullOrEmpty(fileName)) return;
                File.Copy(dialog.FileNames[0], Path.Combine(targetDir, fileName), true);
                string relative = @"Images\Custom\" + fileName;
                foreach (DeviceNode device in SelectedDevices()) ApplyCustomIcon(device, relative);
            }
            Changed = true;
            RefreshList();
        }

        private void ClearIconClick(object sender, EventArgs e)
        {
            if (list.SelectedIndices.Count == 0) return;
            foreach (DeviceNode device in SelectedDevices())
                if (!string.IsNullOrEmpty(device.CustomIconPath)) ClearCustomIcon(device);
            Changed = true;
            RefreshList();
        }

        private void ClearAllClick(object sender, EventArgs e)
        {
            int count = 0;
            for (int i = 0; i < map.Devices.Count; i++)
                if (!string.IsNullOrEmpty(map.Devices[i].CustomIconPath)) count++;
            if (count == 0) return;
            if (MessageBox.Show(this, "确定清除地图中全部 " + count + " 个设备的自定义图标吗？", "自定义图标管理", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            for (int i = 0; i < map.Devices.Count; i++)
                if (!string.IsNullOrEmpty(map.Devices[i].CustomIconPath)) ClearCustomIcon(map.Devices[i]);
            Changed = true;
            RefreshList();
        }

        private static void ApplyCustomIcon(DeviceNode device, string relativePath)
        {
            device.CustomIconPath = relativePath;
            device.OnImage = relativePath;
            device.OffImage = relativePath;
        }

        private static void ClearCustomIcon(DeviceNode device)
        {
            string fileName = ModernIcons.GetIconFileName(device.Group);
            device.CustomIconPath = "";
            device.OnImage = @"Images\On\" + fileName;
            device.OffImage = @"Images\Off\" + fileName;
        }
    }
}

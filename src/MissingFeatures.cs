using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed partial class MainForm : Form
    {
        private ToolStripMenuItem cutMenuItem;
        private ToolStripMenuItem copyMenuItem;
        private ToolStripMenuItem pasteMenuItem;
        private ToolStripMenuItem rotateCWMenuItem;
        private ToolStripMenuItem rotateCCWMenuItem;
        private ToolStripMenuItem flipHMenuItem;
        private ToolStripMenuItem flipVMenuItem;
        private ToolStripMenuItem closeAllMenuItem;
        private ToolStripMenuItem exportBmpMenuItem;
        private ToolStripMenuItem exportGifMenuItem;
        private ToolStripMenuItem groupOpsMenuItem;
        private ToolStripMenuItem wizardMenuItem;
        private ToolStripMenuItem trayHideShowMenuItem;
        private ToolStripMenuItem trayPauseResumeMenuItem;

        private void AddMissingMenuItems(ToolStripMenuItem file, ToolStripMenuItem map, ToolStripMenuItem edit, ToolStripMenuItem tools, ToolStrip toolbar)
        {
            edit.DropDownItems.Add(new ToolStripSeparator());
            cutMenuItem = new ToolStripMenuItem("剪切", null, delegate { CutSelection(); }) { ShortcutKeys = Keys.Control | Keys.X };
            edit.DropDownItems.Add(cutMenuItem);
            copyMenuItem = new ToolStripMenuItem("复制", null, delegate { CopySelection(); }) { ShortcutKeys = Keys.Control | Keys.C };
            edit.DropDownItems.Add(copyMenuItem);
            pasteMenuItem = new ToolStripMenuItem("粘贴", null, delegate { PasteFromClipboard(); }) { ShortcutKeys = Keys.Control | Keys.V };
            edit.DropDownItems.Add(pasteMenuItem);
            edit.DropDownItems.Add(new ToolStripSeparator());
            ToolStripMenuItem transform = new ToolStripMenuItem("变换");
            rotateCWMenuItem = new ToolStripMenuItem("顺时针旋转 90 度", null, delegate { RotateClockwise(); });
            rotateCCWMenuItem = new ToolStripMenuItem("逆时针旋转 90 度", null, delegate { RotateCounterclockwise(); });
            flipHMenuItem = new ToolStripMenuItem("水平翻转", null, delegate { FlipHorizontal(); });
            flipVMenuItem = new ToolStripMenuItem("垂直翻转", null, delegate { FlipVertical(); });
            transform.DropDownItems.Add(rotateCWMenuItem);
            transform.DropDownItems.Add(rotateCCWMenuItem);
            transform.DropDownItems.Add(new ToolStripSeparator());
            transform.DropDownItems.Add(flipHMenuItem);
            transform.DropDownItems.Add(flipVMenuItem);
            edit.DropDownItems.Add(transform);
            edit.DropDownItems.Add(new ToolStripSeparator());
            groupOpsMenuItem = new ToolStripMenuItem("组操作...", null, delegate { OpenGroupOperations(); });
            edit.DropDownItems.Add(groupOpsMenuItem);

            file.DropDownItems.Add(new ToolStripSeparator());
            closeAllMenuItem = new ToolStripMenuItem("关闭全部地图", null, delegate { CloseAllMaps(); });
            file.DropDownItems.Add(closeAllMenuItem);
            file.DropDownItems.Add(new ToolStripSeparator());
            exportBmpMenuItem = new ToolStripMenuItem("导出地图 BMP...", null, delegate { ExportBmp(); });
            file.DropDownItems.Add(exportBmpMenuItem);
            exportGifMenuItem = new ToolStripMenuItem("导出地图 GIF...", null, delegate { ExportGif(); });
            file.DropDownItems.Add(exportGifMenuItem);

            map.DropDownItems.Add(new ToolStripSeparator());
            wizardMenuItem = new ToolStripMenuItem("地图创建向导...", null, delegate { OpenWizard(); });
            map.DropDownItems.Add(wizardMenuItem);

            tools.DropDownItems.Add("扫描端口配置...", null, delegate { OpenScanOptions(); });
            tools.DropDownItems.Add("通知消息模板...", null, delegate { OpenNotificationOptions(); });
            tools.DropDownItems.Add("设备类型配置...", null, delegate { OpenDeviceTypeConfig(); });
            tools.DropDownItems.Add("自定义设备类型...", null, delegate { OpenCustomDeviceTypes(); });
            tools.DropDownItems.Add("增强打印选项...", null, delegate { OpenEnhancedPrint(); });

            toolbar.Items.Add(new ToolStripButton("组操作", null, delegate { OpenGroupOperations(); }));
            toolbar.Items.Add(new ToolStripButton("向导", null, delegate { OpenWizard(); }));
        }

        private void UpdateClipboardMenuStates()
        {
            if (pasteMenuItem != null) pasteMenuItem.Enabled = MapControl.MapClipboard.HasData;
        }

        private void CutSelection()
        {
            if (!canvas.HasSelection) return;
            SaveUndo();
            canvas.CutSelection();
            MarkDirty();
            RefreshDeviceList();
            UpdateClipboardMenuStates();
            AddEvent("系统", "剪切对象", "已剪切选中的地图对象到剪贴板");
        }

        private void CopySelection()
        {
            canvas.CopySelection();
            UpdateClipboardMenuStates();
            AddEvent("系统", "复制对象", "已复制选中的地图对象到剪贴板");
        }

        private void PasteFromClipboard()
        {
            if (!MapControl.MapClipboard.HasData) return;
            SaveUndo();
            canvas.PasteFromClipboard();
            MarkDirty();
            RefreshDeviceList();
            AddEvent("系统", "粘贴对象", "已从剪贴板粘贴地图对象");
        }

        private void RotateClockwise()
        {
            if (!canvas.HasSelection) return;
            SaveUndo();
            canvas.RotateClockwise();
            MarkDirty();
            AddEvent("系统", "旋转对象", "顺时针旋转 90 度");
        }

        private void RotateCounterclockwise()
        {
            if (!canvas.HasSelection) return;
            SaveUndo();
            canvas.RotateCounterclockwise();
            MarkDirty();
            AddEvent("系统", "旋转对象", "逆时针旋转 90 度");
        }

        private void FlipHorizontal()
        {
            if (!canvas.HasSelection) return;
            SaveUndo();
            canvas.FlipHorizontal();
            MarkDirty();
            AddEvent("系统", "翻转对象", "水平翻转");
        }

        private void FlipVertical()
        {
            if (!canvas.HasSelection) return;
            SaveUndo();
            canvas.FlipVertical();
            MarkDirty();
            AddEvent("系统", "翻转对象", "垂直翻转");
        }

        private void CloseAllMaps()
        {
            if (!ConfirmDiscardChanges()) return;
            CreateNewMap();
            AddEvent("系统", "关闭全部地图", "已关闭当前地图并新建空白地图");
        }

        private void ExportBmp()
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "BMP 图片 (*.bmp)|*.bmp";
                dialog.FileName = "FPingerSharp-Map.bmp";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (Bitmap bitmap = canvas.RenderToBitmap()) bitmap.Save(dialog.FileName, ImageFormat.Bmp);
                    AddEvent("系统", "导出 BMP", dialog.FileName);
                    MessageBox.Show(this, "已导出 BMP 图片：" + dialog.FileName, "导出", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(this, "导出失败：" + ex.Message, "导出", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void ExportGif()
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "GIF 图片 (*.gif)|*.gif";
                dialog.FileName = "FPingerSharp-Map.gif";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (Bitmap bitmap = canvas.RenderToBitmap()) bitmap.Save(dialog.FileName, ImageFormat.Gif);
                    AddEvent("系统", "导出 GIF", dialog.FileName);
                    MessageBox.Show(this, "已导出 GIF 图片：" + dialog.FileName, "导出", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(this, "导出失败：" + ex.Message, "导出", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void OpenGroupOperations()
        {
            using (GroupOperationsForm form = new GroupOperationsForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                SaveUndo();
                List<DeviceNode> targets = form.Scope == GroupScope.Selected ? new List<DeviceNode>(canvas.SelectedDevices) : new List<DeviceNode>(currentMap.Devices);
                if (targets.Count == 0)
                {
                    MessageBox.Show(this, "没有可操作的设备。", "组操作", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                switch (form.Operation)
                {
                    case GroupOperation.Arrange:
                        canvas.AutoLayoutGrid();
                        break;
                    case GroupOperation.BatchType:
                        for (int i = 0; i < targets.Count; i++) MapEditing.SetDeviceType(targets[i], form.SelectedGroup);
                        break;
                    case GroupOperation.NamesFromAddresses:
                        for (int i = 0; i < targets.Count; i++)
                        {
                            targets[i].Name = targets[i].Address;
                            targets[i].Hint = (targets[i].Hint ?? "").Replace("%Name", targets[i].Name ?? "");
                        }
                        break;
                    case GroupOperation.AddressesFromNames:
                        for (int i = 0; i < targets.Count; i++)
                        {
                            try
                            {
                                System.Net.IPAddress[] addrs = System.Net.Dns.GetHostAddresses(targets[i].Name);
                                if (addrs.Length > 0) targets[i].Address = addrs[0].ToString();
                            }
                            catch (Exception ex) { AddEvent(targets[i].Name, "名称解析失败", ex.Message); }
                        }
                        break;
                }
                MarkDirty();
                RefreshDeviceList();
                canvas.Invalidate();
                AddEvent("系统", "组操作", form.OperationText + "（范围：" + (form.Scope == GroupScope.Selected ? "选中" : "全部") + "，" + targets.Count + " 台设备）");
            }
        }

        private void OpenWizard()
        {
            using (WizardForm form = new WizardForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK || form.SelectedResults.Count == 0) return;
                if (form.CreateNewMap)
                {
                    if (!ConfirmDiscardChanges()) return;
                    CreateNewMap();
                }
                SaveUndo();
                List<DeviceNode> added = new List<DeviceNode>();
                int columns = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(form.SelectedResults.Count)));
                int startY = 50;
                for (int i = 0; i < form.SelectedResults.Count; i++)
                {
                    NetworkScanResult result = form.SelectedResults[i];
                    bool exists = false;
                    for (int j = 0; j < currentMap.Devices.Count; j++)
                        if (string.Equals(currentMap.Devices[j].Address, result.Address, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                    if (exists) continue;
                    DeviceNode device = new DeviceNode();
                    device.Id = currentMap.NextDeviceId();
                    device.Address = result.Address;
                    device.Name = result.HostName ?? result.Address;
                    device.Location = new Point(50 + (added.Count % columns) * 125, startY + (added.Count / columns) * 105);
                    MapEditing.SetDeviceType(device, 4);
                    if (result.RoundTripMs >= 0) device.Method = MonitorMethod.Icmp;
                    else if (result.OpenPorts.Count > 0) { device.Method = MonitorMethod.Tcp; device.Port = result.OpenPorts[0]; }
                    currentMap.Devices.Add(device);
                    added.Add(device);
                }
                canvas.SelectDevices(added);
                MarkDirty();
                RefreshDeviceList();
                if (added.Count > 0) canvas.FitToWindow();
                AddEvent("系统", "地图创建向导", "新增 " + added.Count + " 台设备");
            }
        }

        private void OpenScanOptions()
        {
            using (ScanOptionsForm form = new ScanOptionsForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { settings.ScanPortList = form.PortList; settings.Save(); }
                catch (Exception ex) { MessageBox.Show(this, "保存失败：" + ex.Message, "扫描端口配置", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                AddEvent("系统", "扫描端口配置", "已保存 " + form.PortList.Count + " 个端口配置");
            }
        }

        private void OpenNotificationOptions()
        {
            using (NotificationOptionsForm form = new NotificationOptionsForm(settings))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { settings.Save(); }
                catch (Exception ex) { MessageBox.Show(this, "保存失败：" + ex.Message, "通知模板", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                AddEvent("系统", "通知模板", "已更新通知消息模板");
            }
        }

        private void OpenDeviceTypeConfig()
        {
            using (DeviceTypeConfigForm form = new DeviceTypeConfigForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { settings.DeviceTypes = form.DeviceTypes; settings.Save(); }
                catch (Exception ex) { MessageBox.Show(this, "保存失败：" + ex.Message, "设备类型配置", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                AddEvent("系统", "设备类型配置", "已保存 " + form.DeviceTypes.Count + " 个设备类型配置");
            }
        }

        private void OpenCustomDeviceTypes()
        {
            using (CustomDeviceTypeForm form = new CustomDeviceTypeForm(settings))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { settings.Save(); }
                catch (Exception ex) { MessageBox.Show(this, "保存失败：" + ex.Message, "自定义设备类型", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                AddEvent("系统", "自定义设备类型", "已保存 " + form.CustomDeviceTypes.Count + " 个自定义设备类型");
            }
        }

        private void OpenCustomIconManager()
        {
            if (currentMap == null) return;
            NetworkMap before = currentMap.DeepClone();
            using (CustomIconManagerForm form = new CustomIconManagerForm(currentMap))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                if (!form.Changed) return;
                PushUndo(before);
                MarkDirty();
                RefreshDeviceList();
                canvas.Invalidate();
                AddEvent("系统", "自定义图标", "已更新设备自定义图标设置");
            }
        }

        private void OpenEnhancedPrint()
        {
            using (EnhancedPrintForm form = new EnhancedPrintForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { settings.PrintSettings = form.Settings; settings.Save(); }
                catch (Exception ex) { MessageBox.Show(this, "保存失败：" + ex.Message, "增强打印", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                AddEvent("系统", "增强打印", "已保存打印选项");
            }
        }

        private void EnhanceTrayIcon()
        {
            if (trayIcon == null || trayIcon.ContextMenuStrip == null) return;
            ContextMenuStrip menu = trayIcon.ContextMenuStrip;
            menu.Items.Clear();
            trayHideShowMenuItem = new ToolStripMenuItem("显示/隐藏主窗口", null, delegate
            {
                if (Visible) { Hide(); trayHideShowMenuItem.Text = "显示主窗口"; }
                else { Show(); WindowState = FormWindowState.Normal; Activate(); trayHideShowMenuItem.Text = "隐藏主窗口"; }
            });
            menu.Items.Add(trayHideShowMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem pingAll = new ToolStripMenuItem("立即检测全部", null, async delegate { await CheckAll(); });
            menu.Items.Add(pingAll);
            trayPauseResumeMenuItem = new ToolStripMenuItem("暂停监控", null, delegate
            {
                if (monitor != null && monitor.Running) { monitor.Running = false; trayPauseResumeMenuItem.Text = "恢复监控"; stateLabel.Text = "监控已暂停"; }
                else { monitor.Running = true; trayPauseResumeMenuItem.Text = "暂停监控"; stateLabel.Text = "监控运行中"; }
            });
            menu.Items.Add(trayPauseResumeMenuItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("打开主窗口", null, delegate { Show(); WindowState = FormWindowState.Normal; Activate(); }));
            menu.Items.Add(new ToolStripMenuItem("退出", null, delegate { Close(); }));
        }

        private void StartLinkFromDevice(DeviceNode device)
        {
            lineButton.Checked = false;
            canvas.StartLinkFromDevice(device);
            stateLabel.Text = "从 " + (device != null ? device.Name : "") + " 开始，点击另一台设备完成连线";
        }

    }

    public enum GroupScope { Selected, All }
    public enum GroupOperation { Arrange, BatchType, NamesFromAddresses, AddressesFromNames }

    public sealed class GroupOperationsForm : Form
    {
        private readonly RadioButton selectedScope = new RadioButton();
        private readonly RadioButton allScope = new RadioButton();
        private readonly ComboBox operationCombo = new ComboBox();
        private readonly ComboBox typeCombo = new ComboBox();
        public GroupScope Scope { get; private set; }
        public GroupOperation Operation { get; private set; }
        public int SelectedGroup { get; private set; }
        public string OperationText { get; private set; }

        public GroupOperationsForm()
        {
            Text = "组操作";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(420, 220);
            Font = new Font("Microsoft YaHei UI", 9f);
            Label scopeLabel = new Label { Text = "操作范围：", AutoSize = true, Location = new Point(20, 20) };
            selectedScope.Text = "仅选中设备";
            selectedScope.Checked = true;
            selectedScope.AutoSize = true;
            selectedScope.Location = new Point(100, 18);
            allScope.Text = "全部设备";
            allScope.AutoSize = true;
            allScope.Location = new Point(210, 18);
            Label opLabel = new Label { Text = "操作类型：", AutoSize = true, Location = new Point(20, 55) };
            operationCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            operationCombo.Items.AddRange(new object[] { "自动网格布局", "批量修改设备类型", "名称改为地址", "根据名称解析地址" });
            operationCombo.SelectedIndex = 0;
            operationCombo.Location = new Point(100, 52);
            operationCombo.Width = 290;
            typeCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            typeCombo.Items.AddRange(new object[] { "1 服务器", "2 工作站", "4 计算机", "5 笔记本", "6 互联网服务", "8 路由器", "9 终端服务器", "11 PDA", "12 共享资源", "19 防火墙", "23 打印机", "34 交换机" });
            typeCombo.SelectedIndex = 2;
            typeCombo.Location = new Point(100, 90);
            typeCombo.Width = 290;
            typeCombo.Enabled = false;
            operationCombo.SelectedIndexChanged += delegate { typeCombo.Enabled = operationCombo.SelectedIndex == 1; };
            Label hint = new Label { Text = "选择设备和操作后点击确定。名称解析需要网络连接。", AutoSize = true, Location = new Point(20, 130), ForeColor = Color.Gray };
            Button ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(250, 165), Size = new Size(80, 32) };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(340, 165), Size = new Size(80, 32) };
            Controls.Add(scopeLabel);
            Controls.Add(selectedScope);
            Controls.Add(allScope);
            Controls.Add(opLabel);
            Controls.Add(operationCombo);
            Controls.Add(typeCombo);
            Controls.Add(hint);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            FormClosing += delegate
            {
                Scope = selectedScope.Checked ? GroupScope.Selected : GroupScope.All;
                Operation = (GroupOperation)operationCombo.SelectedIndex;
                OperationText = operationCombo.Text;
                if (operationCombo.SelectedIndex == 1)
                {
                    string text = typeCombo.Text;
                    int group;
                    int.TryParse(text.Split(' ')[0], out group);
                    SelectedGroup = group;
                }
            };
        }
    }

    public sealed class WizardForm : Form
    {
        private readonly TextBox start = new TextBox();
        private readonly TextBox end = new TextBox();
        private readonly TextBox ports = new TextBox();
        private readonly NumericUpDown timeout = new NumericUpDown();
        private readonly NumericUpDown parallel = new NumericUpDown();
        private readonly CheckBox resolveDns = new CheckBox();
        private readonly CheckBox newMap = new CheckBox();
        private readonly CheckBox removeSuffix = new CheckBox();
        private readonly ListView results = new ListView();
        private readonly ProgressBar progress = new ProgressBar();
        private readonly Label status = new Label();
        private readonly Button scanButton = new Button();
        private readonly Button cancelButton = new Button();
        private readonly Button addButton = new Button();
        private readonly Label stepLabel = new Label();
        private System.Threading.CancellationTokenSource cancellation;
        public List<NetworkScanResult> SelectedResults { get; private set; }
        public bool CreateNewMap { get { return newMap.Checked; } }

        public WizardForm()
        {
            SelectedResults = new List<NetworkScanResult>();
            Text = "地图创建向导";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(850, 620);
            MinimumSize = new Size(700, 500);
            Font = new Font("Microsoft YaHei UI", 9f);
            stepLabel.Text = "第 1 步 / 共 3 步：输入 IP 范围";
            stepLabel.Dock = DockStyle.Top;
            stepLabel.Height = 30;
            stepLabel.TextAlign = ContentAlignment.MiddleLeft;
            stepLabel.Padding = new Padding(14, 0, 0, 0);
            Panel options = new Panel { Dock = DockStyle.Top, Height = 130, Padding = new Padding(12) };
            start.SetBounds(75, 15, 145, 27);
            end.SetBounds(285, 15, 145, 27);
            ports.SetBounds(75, 50, 355, 27);
            ports.Text = "80,443,445,3389,22,23,21,25,110,1433,3306,8080";
            timeout.SetBounds(525, 15, 65, 27);
            timeout.Minimum = 100;
            timeout.Maximum = 10000;
            timeout.Value = 500;
            timeout.Increment = 100;
            parallel.SetBounds(685, 15, 55, 27);
            parallel.Minimum = 1;
            parallel.Maximum = 64;
            parallel.Value = 24;
            resolveDns.Text = "获取 DNS 名称";
            resolveDns.Checked = true;
            resolveDns.SetBounds(470, 50, 140, 25);
            newMap.Text = "添加到新地图";
            newMap.SetBounds(615, 50, 130, 25);
            removeSuffix.Text = "设备名去除 DNS 后缀";
            removeSuffix.Checked = true;
            removeSuffix.SetBounds(470, 85, 190, 25);
            scanButton.Text = "下一步：扫描网络";
            scanButton.SetBounds(470, 100, 160, 28);
            scanButton.Click += StartScan;
            cancelButton.Text = "停止扫描";
            cancelButton.SetBounds(640, 100, 100, 28);
            cancelButton.Enabled = false;
            cancelButton.Click += delegate { if (cancellation != null) cancellation.Cancel(); };
            addButton.Text = "完成：添加到地图";
            addButton.SetBounds(12, 100, 170, 28);
            addButton.Enabled = false;
            addButton.Click += AddSelected;
            Button toggle = new Button { Text = "全选 / 全不选", Bounds = new Rectangle(195, 100, 120, 28) };
            toggle.Click += delegate { bool check = results.CheckedItems.Count < results.Items.Count; for (int i = 0; i < results.Items.Count; i++) results.Items[i].Checked = check; };
            options.Controls.Add(new Label { Text = "起始 IP", AutoSize = true, Location = new Point(12, 19) });
            options.Controls.Add(start);
            options.Controls.Add(new Label { Text = "结束 IP", AutoSize = true, Location = new Point(230, 19) });
            options.Controls.Add(end);
            options.Controls.Add(new Label { Text = "TCP 端口", AutoSize = true, Location = new Point(12, 54) });
            options.Controls.Add(ports);
            options.Controls.Add(resolveDns);
            options.Controls.Add(newMap);
            options.Controls.Add(removeSuffix);
            options.Controls.Add(scanButton);
            options.Controls.Add(cancelButton);
            options.Controls.Add(addButton);
            options.Controls.Add(toggle);
            results.Dock = DockStyle.Fill;
            results.View = View.Details;
            results.FullRowSelect = true;
            results.CheckBoxes = true;
            results.Columns.Add("IP 地址", 150);
            results.Columns.Add("DNS 名称", 250);
            results.Columns.Add("状态", 170);
            results.Columns.Add("开放端口", 220);
            results.ItemChecked += delegate { addButton.Enabled = results.CheckedItems.Count > 0 && cancellation == null; };
            Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = 50 };
            progress.SetBounds(12, 8, 570, 18);
            progress.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            status.Text = "支持 192.168.1.1-254、CIDR，或分别填写起始和结束 IP。";
            status.AutoSize = true;
            status.SetBounds(12, 30, 800, 22);
            bottom.Controls.Add(progress);
            bottom.Controls.Add(status);
            Controls.Add(results);
            Controls.Add(options);
            Controls.Add(bottom);
            Controls.Add(stepLabel);
            string local = GetLocalAddress();
            if (!string.IsNullOrEmpty(local))
            {
                string prefix = local.Substring(0, local.LastIndexOf('.') + 1);
                start.Text = prefix + "1";
                end.Text = prefix + "254";
            }
            FormClosing += delegate { if (cancellation != null) cancellation.Cancel(); };
        }

        private static string GetLocalAddress()
        {
            try
            {
                System.Net.IPAddress[] addresses = System.Net.Dns.GetHostAddresses(System.Net.Dns.GetHostName());
                for (int i = 0; i < addresses.Length; i++)
                    if (addresses[i].AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !System.Net.IPAddress.IsLoopback(addresses[i])) return addresses[i].ToString();
            }
            catch { }
            return "";
        }

        private async void StartScan(object sender, EventArgs e)
        {
            List<System.Net.IPAddress> addresses;
            List<int> portList;
            try
            {
                addresses = NetworkScanner.ParseAddresses(start.Text, end.Text);
                portList = NetworkScanner.ParsePorts(ports.Text);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "扫描设置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            results.Items.Clear();
            SelectedResults.Clear();
            addButton.Enabled = false;
            cancellation = new System.Threading.CancellationTokenSource();
            scanButton.Enabled = false;
            cancelButton.Enabled = true;
            start.Enabled = end.Enabled = ports.Enabled = timeout.Enabled = parallel.Enabled = resolveDns.Enabled = false;
            progress.Maximum = addresses.Count;
            progress.Value = 0;
            stepLabel.Text = "第 2 步 / 共 3 步：正在扫描网络...";
            System.IProgress<NetworkScanProgress> reporter = new System.Progress<NetworkScanProgress>(delegate(NetworkScanProgress p)
            {
                progress.Value = Math.Min(progress.Maximum, p.Completed);
                status.Text = "已扫描 " + p.Completed + "/" + p.Total + "，发现 " + results.Items.Count + " 台设备";
                if (p.Result != null) AddResult(p.Result);
            });
            try
            {
                await NetworkScanner.ScanAsync(addresses, portList, (int)timeout.Value, resolveDns.Checked, (int)parallel.Value, reporter, cancellation.Token);
                status.Text = "扫描完成：共 " + addresses.Count + " 个地址，发现 " + results.Items.Count + " 台设备。";
            }
            catch (OperationCanceledException) { status.Text = "扫描已停止，已发现 " + results.Items.Count + " 台设备。"; }
            catch (Exception ex) { MessageBox.Show(this, "扫描失败：" + ex.Message, "网络扫描", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            finally
            {
                cancellation.Dispose();
                cancellation = null;
                scanButton.Enabled = true;
                cancelButton.Enabled = false;
                start.Enabled = end.Enabled = ports.Enabled = timeout.Enabled = parallel.Enabled = resolveDns.Enabled = true;
                addButton.Enabled = results.CheckedItems.Count > 0;
                stepLabel.Text = "第 3 步 / 共 3 步：选择要添加的设备，点击「完成」";
            }
        }

        private void AddResult(NetworkScanResult result)
        {
            ListViewItem item = new ListViewItem(result.Address);
            item.SubItems.Add(result.HostName);
            item.SubItems.Add(result.StatusText + (result.RoundTripMs >= 0 ? "，" + result.RoundTripMs + " ms" : ""));
            item.SubItems.Add(string.Join(", ", result.OpenPorts.ConvertAll<string>(delegate(int p) { return p.ToString(); }).ToArray()));
            item.Checked = true;
            item.Tag = result;
            results.Items.Add(item);
            addButton.Enabled = cancellation == null && results.CheckedItems.Count > 0;
        }

        private void AddSelected(object sender, EventArgs e)
        {
            SelectedResults.Clear();
            for (int i = 0; i < results.CheckedItems.Count; i++)
            {
                NetworkScanResult result = results.CheckedItems[i].Tag as NetworkScanResult;
                if (result != null) SelectedResults.Add(result);
            }
            if (SelectedResults.Count == 0) return;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    public sealed class ScanPortConfig
    {
        public string Name { get; set; }
        public int Port { get; set; }
        public bool Scan { get; set; }
        public string Icon { get; set; }
        public string OpenCommand { get; set; }
    }

    public sealed class ScanOptionsForm : Form
    {
        private readonly ListView list = new ListView();
        private readonly TextBox nameText = new TextBox();
        private readonly NumericUpDown portNumber = new NumericUpDown();
        private readonly CheckBox scanCheck = new CheckBox();
        private readonly TextBox iconText = new TextBox();
        private readonly TextBox commandText = new TextBox();
        private readonly Button addButton = new Button();
        private readonly Button deleteButton = new Button();
        private readonly Button upButton = new Button();
        private readonly Button downButton = new Button();
        private List<ScanPortConfig> configs;
        public List<int> PortList { get; private set; }

        public ScanOptionsForm()
        {
            Text = "扫描端口配置";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(620, 500);
            Font = new Font("Microsoft YaHei UI", 9f);
            configs = new List<ScanPortConfig>();
            string[] defaults = { "HTTP:80", "HTTPS:443", "SMB:445", "RDP:3389", "SSH:22", "Telnet:23", "FTP:21", "SMTP:25", "POP3:110", "MSSQL:1433", "MySQL:3306", "HTTP-Alt:8080" };
            for (int i = 0; i < defaults.Length; i++)
            {
                string[] parts = defaults[i].Split(':');
                configs.Add(new ScanPortConfig { Name = parts[0], Port = int.Parse(parts[1]), Scan = true, Icon = "Computer", OpenCommand = "" });
            }
            PortList = new List<int>();
            for (int i = 0; i < configs.Count; i++) if (configs[i].Scan) PortList.Add(configs[i].Port);
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.CheckBoxes = true;
            list.Columns.Add("名称", 120);
            list.Columns.Add("端口", 70);
            list.Columns.Add("扫描", 50);
            list.Columns.Add("图标", 100);
            list.Columns.Add("打开命令", 160);
            RefreshList();
            list.SelectedIndexChanged += delegate { LoadSelected(); };
            list.ItemChecked += delegate { SaveFromList(); };
            Panel edit = new Panel { Dock = DockStyle.Top, Height = 120, Padding = new Padding(10) };
            Label nameLabel = new Label { Text = "名称", AutoSize = true, Location = new Point(10, 8) };
            nameText.Location = new Point(55, 5);
            nameText.Width = 120;
            Label portLabel = new Label { Text = "端口", AutoSize = true, Location = new Point(190, 8) };
            portNumber.Location = new Point(235, 5);
            portNumber.Minimum = 1;
            portNumber.Maximum = 65535;
            portNumber.Width = 70;
            scanCheck.Text = "启用扫描";
            scanCheck.Checked = true;
            scanCheck.Location = new Point(320, 8);
            scanCheck.AutoSize = true;
            Label iconLabel = new Label { Text = "图标", AutoSize = true, Location = new Point(10, 42) };
            iconText.Location = new Point(55, 39);
            iconText.Width = 120;
            Label cmdLabel = new Label { Text = "打开命令", AutoSize = true, Location = new Point(190, 42) };
            commandText.Location = new Point(235, 39);
            commandText.Width = 200;
            commandText.Text = "http://%IP%:%Port%";
            addButton.Text = "添加";
            addButton.Location = new Point(10, 78);
            addButton.Size = new Size(70, 28);
            addButton.Click += delegate
            {
                if (string.IsNullOrWhiteSpace(nameText.Text) || portNumber.Value < 1) return;
                configs.Add(new ScanPortConfig { Name = nameText.Text.Trim(), Port = (int)portNumber.Value, Scan = scanCheck.Checked, Icon = iconText.Text.Trim(), OpenCommand = commandText.Text.Trim() });
                RefreshList();
                SaveFromList();
            };
            deleteButton.Text = "删除";
            deleteButton.Location = new Point(85, 78);
            deleteButton.Size = new Size(70, 28);
            deleteButton.Click += delegate
            {
                if (list.SelectedIndices.Count == 0) return;
                configs.RemoveAt(list.SelectedIndices[0]);
                RefreshList();
                SaveFromList();
            };
            upButton.Text = "上移";
            upButton.Location = new Point(160, 78);
            upButton.Size = new Size(60, 28);
            upButton.Click += delegate
            {
                if (list.SelectedIndices.Count == 0) return;
                int idx = list.SelectedIndices[0];
                if (idx == 0) return;
                ScanPortConfig tmp = configs[idx - 1];
                configs[idx - 1] = configs[idx];
                configs[idx] = tmp;
                RefreshList();
                list.SelectedIndices.Clear();
                list.Items[idx - 1].Selected = true;
            };
            downButton.Text = "下移";
            downButton.Location = new Point(225, 78);
            downButton.Size = new Size(60, 28);
            downButton.Click += delegate
            {
                if (list.SelectedIndices.Count == 0) return;
                int idx = list.SelectedIndices[0];
                if (idx >= configs.Count - 1) return;
                ScanPortConfig tmp = configs[idx + 1];
                configs[idx + 1] = configs[idx];
                configs[idx] = tmp;
                RefreshList();
                list.SelectedIndices.Clear();
                list.Items[idx + 1].Selected = true;
            };
            edit.Controls.Add(nameLabel);
            edit.Controls.Add(nameText);
            edit.Controls.Add(portLabel);
            edit.Controls.Add(portNumber);
            edit.Controls.Add(scanCheck);
            edit.Controls.Add(iconLabel);
            edit.Controls.Add(iconText);
            edit.Controls.Add(cmdLabel);
            edit.Controls.Add(commandText);
            edit.Controls.Add(addButton);
            edit.Controls.Add(deleteButton);
            edit.Controls.Add(upButton);
            edit.Controls.Add(downButton);
            Controls.Add(list);
            Controls.Add(edit);
        }

        private void RefreshList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < configs.Count; i++)
            {
                ListViewItem item = new ListViewItem(configs[i].Name);
                item.SubItems.Add(configs[i].Port.ToString());
                item.SubItems.Add(configs[i].Scan ? "是" : "否");
                item.SubItems.Add(configs[i].Icon);
                item.SubItems.Add(configs[i].OpenCommand);
                item.Checked = configs[i].Scan;
                item.Tag = i;
                list.Items.Add(item);
            }
            list.EndUpdate();
        }

        private void LoadSelected()
        {
            if (list.SelectedIndices.Count == 0) return;
            ScanPortConfig config = configs[list.SelectedIndices[0]];
            nameText.Text = config.Name;
            portNumber.Value = config.Port;
            scanCheck.Checked = config.Scan;
            iconText.Text = config.Icon;
            commandText.Text = config.OpenCommand;
        }

        private void SaveFromList()
        {
            PortList.Clear();
            for (int i = 0; i < list.Items.Count; i++)
            {
                configs[i].Scan = list.Items[i].Checked;
                if (configs[i].Scan) PortList.Add(configs[i].Port);
            }
        }

        private void SaveSettings()
        {
            SaveFromList();
        }
    }

    public sealed class NotificationOptionsForm : Form
    {
        private readonly AppSettings settings;
        private readonly TextBox headerTemplate = new TextBox();
        private readonly TextBox bodyTemplate = new TextBox();
        private readonly TextBox htmlTemplate = new TextBox();
        private readonly CheckBox useHtml = new CheckBox();
        public NotificationOptionsForm(AppSettings settings)
        {
            this.settings = settings;
            Text = "通知消息模板";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(560, 320);
            Font = new Font("Microsoft YaHei UI", 9f);
            useHtml.Text = "使用 HTML 格式通知";
            useHtml.Checked = settings.UseHtmlNotifications;
            useHtml.SetBounds(14, 14, 200, 25);
            headerTemplate.SetBounds(14, 48, 520, 28);
            headerTemplate.Text = settings.NotificationHeader ?? "[FPingerSharp] %Name% %State%";
            bodyTemplate.SetBounds(14, 84, 520, 60);
            bodyTemplate.Multiline = true;
            bodyTemplate.ScrollBars = ScrollBars.Vertical;
            bodyTemplate.Text = settings.NotificationBody ?? "设备 %Name% (%Address%) 状态变化：%State%\r\n详情：%Status%\r\n时间：%Time%";
            htmlTemplate.SetBounds(14, 152, 520, 100);
            htmlTemplate.Multiline = true;
            htmlTemplate.ScrollBars = ScrollBars.Vertical;
            htmlTemplate.Text = settings.NotificationHtml ?? "<b>[FPingerSharp]</b> %Name% %State%<br/>%Status%<br/>%Time%";
            htmlTemplate.Enabled = useHtml.Checked;
            useHtml.CheckedChanged += delegate { htmlTemplate.Enabled = useHtml.Checked; };
            Label hint = new Label { Text = "可用变量：%Name% %Address% %IP% %State% %Status% %Time% %Events%", AutoSize = true, Location = new Point(14, 268), ForeColor = Color.Gray };
            Button ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(380, 290), Size = new Size(80, 30) };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(470, 290), Size = new Size(80, 30) };
            Controls.Add(useHtml);
            Controls.Add(new Label { Text = "标题模板", AutoSize = true, Location = new Point(14, 20) });
            Controls.Add(headerTemplate);
            Controls.Add(new Label { Text = "正文模板", AutoSize = true, Location = new Point(14, 72) });
            Controls.Add(bodyTemplate);
            Controls.Add(new Label { Text = "HTML 模板", AutoSize = true, Location = new Point(14, 138) });
            Controls.Add(htmlTemplate);
            Controls.Add(hint);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            FormClosing += delegate
            {
                settings.NotificationHeader = headerTemplate.Text;
                settings.NotificationBody = bodyTemplate.Text;
                settings.NotificationHtml = htmlTemplate.Text;
                settings.UseHtmlNotifications = useHtml.Checked;
            };
        }
    }

    public sealed class DeviceTypeConfigItem
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int PollMode { get; set; }
        public string Options { get; set; }
        public string MainImage { get; set; }
        public string PingImage { get; set; }
    }

    public sealed class DeviceTypeConfigForm : Form
    {
        private readonly ListView list = new ListView();
        private readonly TextBox nameText = new TextBox();
        private readonly NumericUpDown pollMode = new NumericUpDown();
        private readonly TextBox optionsText = new TextBox();
        private readonly TextBox mainImageText = new TextBox();
        private readonly TextBox pingImageText = new TextBox();
        private readonly Button addButton = new Button();
        private readonly Button deleteButton = new Button();
        private readonly Button browseMainButton = new Button();
        private readonly Button browsePingButton = new Button();
        private List<DeviceTypeConfigItem> items;
        public List<DeviceTypeConfigItem> DeviceTypes { get { return items; } }

        public DeviceTypeConfigForm()
        {
            Text = "设备类型配置";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(640, 520);
            Font = new Font("Microsoft YaHei UI", 9f);
            items = new List<DeviceTypeConfigItem>();
            string[][] defaults = {
                new string[] { "1", "服务器", "1", "", @"Images\Modern\Server.png", @"Images\Modern\Server.png" },
                new string[] { "15", "交换机", "1", "", @"Images\Modern\Switch.png", @"Images\Modern\Switch.png" },
                new string[] { "34", "核心交换机", "1", "", @"Images\Modern\Core-Switch.png", @"Images\Modern\Core-Switch.png" },
                new string[] { "8", "路由器", "1", "", @"Images\Modern\Router.png", @"Images\Modern\Router.png" },
                new string[] { "19", "防火墙", "1", "", @"Images\Modern\Firewall.png", @"Images\Modern\Firewall.png" }
            };
            for (int i = 0; i < defaults.Length; i++)
                items.Add(new DeviceTypeConfigItem { Id = int.Parse(defaults[i][0]), Name = defaults[i][1], PollMode = int.Parse(defaults[i][2]), Options = defaults[i][3], MainImage = defaults[i][4], PingImage = defaults[i][5] });
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.Columns.Add("ID", 50);
            list.Columns.Add("名称", 120);
            list.Columns.Add("轮询模式", 80);
            list.Columns.Add("主图", 200);
            list.Columns.Add("Ping 图", 200);
            RefreshList();
            list.SelectedIndexChanged += delegate { LoadSelected(); };
            Panel edit = new Panel { Dock = DockStyle.Top, Height = 130, Padding = new Padding(10) };
            Label nameLabel = new Label { Text = "名称", AutoSize = true, Location = new Point(10, 8) };
            nameText.Location = new Point(55, 5);
            nameText.Width = 120;
            Label pollLabel = new Label { Text = "轮询模式", AutoSize = true, Location = new Point(190, 8) };
            pollMode.Location = new Point(250, 5);
            pollMode.Minimum = 0;
            pollMode.Maximum = 10;
            pollMode.Width = 60;
            Label optLabel = new Label { Text = "选项", AutoSize = true, Location = new Point(325, 8) };
            optionsText.Location = new Point(370, 5);
            optionsText.Width = 120;
            Label mainLabel = new Label { Text = "主图", AutoSize = true, Location = new Point(10, 42) };
            mainImageText.Location = new Point(55, 39);
            mainImageText.Width = 200;
            browseMainButton.Text = "浏览";
            browseMainButton.Location = new Point(260, 39);
            browseMainButton.Size = new Size(60, 28);
            browseMainButton.Click += delegate { BrowseImage(mainImageText); };
            Label pingLabel = new Label { Text = "Ping 图", AutoSize = true, Location = new Point(10, 76) };
            pingImageText.Location = new Point(55, 73);
            pingImageText.Width = 200;
            browsePingButton.Text = "浏览";
            browsePingButton.Location = new Point(260, 73);
            browsePingButton.Size = new Size(60, 28);
            browsePingButton.Click += delegate { BrowseImage(pingImageText); };
            addButton.Text = "添加/更新";
            addButton.Location = new Point(10, 100);
            addButton.Size = new Size(80, 28);
            addButton.Click += delegate
            {
                if (string.IsNullOrWhiteSpace(nameText.Text)) return;
                int id;
                if (list.SelectedIndices.Count > 0) id = items[list.SelectedIndices[0]].Id;
                else { id = 1; for (int i = 0; i < items.Count; i++) id = Math.Max(id, items[i].Id + 1); }
                items.Add(new DeviceTypeConfigItem { Id = id, Name = nameText.Text.Trim(), PollMode = (int)pollMode.Value, Options = optionsText.Text.Trim(), MainImage = mainImageText.Text.Trim(), PingImage = pingImageText.Text.Trim() });
                RefreshList();
            };
            deleteButton.Text = "删除";
            deleteButton.Location = new Point(95, 100);
            deleteButton.Size = new Size(60, 28);
            deleteButton.Click += delegate
            {
                if (list.SelectedIndices.Count == 0) return;
                items.RemoveAt(list.SelectedIndices[0]);
                RefreshList();
            };
            edit.Controls.Add(nameLabel);
            edit.Controls.Add(nameText);
            edit.Controls.Add(pollLabel);
            edit.Controls.Add(pollMode);
            edit.Controls.Add(optLabel);
            edit.Controls.Add(optionsText);
            edit.Controls.Add(mainLabel);
            edit.Controls.Add(mainImageText);
            edit.Controls.Add(browseMainButton);
            edit.Controls.Add(pingLabel);
            edit.Controls.Add(pingImageText);
            edit.Controls.Add(browsePingButton);
            edit.Controls.Add(addButton);
            edit.Controls.Add(deleteButton);
            Controls.Add(list);
            Controls.Add(edit);
        }

        private void BrowseImage(TextBox target)
        {
            using (OpenFileDialog dialog = new OpenFileDialog { Filter = "图片 (*.gif;*.png;*.jpg)|*.gif;*.png;*.jpg|所有文件|*.*" })
                if (dialog.ShowDialog(this) == DialogResult.OK) target.Text = dialog.FileName;
        }

        private void RefreshList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < items.Count; i++)
            {
                ListViewItem item = new ListViewItem(items[i].Id.ToString());
                item.SubItems.Add(items[i].Name);
                item.SubItems.Add(items[i].PollMode.ToString());
                item.SubItems.Add(items[i].MainImage);
                item.SubItems.Add(items[i].PingImage);
                item.Tag = i;
                list.Items.Add(item);
            }
            list.EndUpdate();
        }

        private void LoadSelected()
        {
            if (list.SelectedIndices.Count == 0) return;
            DeviceTypeConfigItem item = items[list.SelectedIndices[0]];
            nameText.Text = item.Name;
            pollMode.Value = item.PollMode;
            optionsText.Text = item.Options;
            mainImageText.Text = item.MainImage;
            pingImageText.Text = item.PingImage;
        }
    }

    public sealed class CustomDeviceTypeForm : Form
    {
        private readonly AppSettings settings;
        private readonly ListView list = new ListView();
        private readonly TextBox nameText = new TextBox();
        private readonly TextBox iconPathText = new TextBox();
        private readonly NumericUpDown groupNumber = new NumericUpDown();
        private readonly NumericUpDown pollMode = new NumericUpDown();
        private readonly Button addButton = new Button();
        private readonly Button updateButton = new Button();
        private readonly Button deleteButton = new Button();
        private readonly Button browseButton = new Button();
        public List<CustomDeviceType> CustomDeviceTypes { get { return settings.CustomDeviceTypes; } }

        public CustomDeviceTypeForm(AppSettings settings)
        {
            this.settings = settings;
            Text = "自定义设备类型";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(620, 460);
            Font = new Font("Microsoft YaHei UI", 9f);
            if (settings.CustomDeviceTypes == null) settings.CustomDeviceTypes = new List<CustomDeviceType>();

            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.Columns.Add("名称", 150);
            list.Columns.Add("图标路径", 240);
            list.Columns.Add("Group ID", 80);
            list.Columns.Add("轮询模式", 80);
            RefreshList();
            list.SelectedIndexChanged += delegate { LoadSelected(); };

            Panel edit = new Panel { Dock = DockStyle.Bottom, Height = 150, Padding = new Padding(10) };
            Label nameLabel = new Label { Text = "名称", AutoSize = true, Location = new Point(10, 10) };
            nameText.Location = new Point(55, 7);
            nameText.Width = 200;
            Label iconLabel = new Label { Text = "图标路径", AutoSize = true, Location = new Point(10, 44) };
            iconPathText.Location = new Point(55, 41);
            iconPathText.Width = 330;
            browseButton.Text = "浏览...";
            browseButton.Location = new Point(392, 40);
            browseButton.Size = new Size(70, 28);
            browseButton.Click += delegate
            {
                using (OpenFileDialog dialog = new OpenFileDialog { Filter = "图片文件 (*.png;*.jpg;*.bmp;*.gif)|*.png;*.jpg;*.bmp;*.gif|所有文件 (*.*)|*.*", Title = "选择设备类型图标" })
                    if (dialog.ShowDialog(this) == DialogResult.OK) iconPathText.Text = dialog.FileName;
            };
            Label groupLabel = new Label { Text = "Group ID", AutoSize = true, Location = new Point(475, 10) };
            groupNumber.Location = new Point(545, 7);
            groupNumber.Minimum = 0;
            groupNumber.Maximum = 999;
            groupNumber.Width = 60;
            Label pollLabel = new Label { Text = "轮询模式", AutoSize = true, Location = new Point(475, 44) };
            pollMode.Location = new Point(545, 41);
            pollMode.Minimum = 0;
            pollMode.Maximum = 10;
            pollMode.Width = 60;
            addButton.Text = "添加";
            addButton.Location = new Point(10, 84);
            addButton.Size = new Size(75, 30);
            addButton.Click += delegate { AddOrUpdate(false); };
            updateButton.Text = "更新";
            updateButton.Location = new Point(90, 84);
            updateButton.Size = new Size(75, 30);
            updateButton.Click += delegate { AddOrUpdate(true); };
            deleteButton.Text = "删除";
            deleteButton.Location = new Point(170, 84);
            deleteButton.Size = new Size(75, 30);
            deleteButton.Click += delegate
            {
                if (list.SelectedIndices.Count == 0) return;
                settings.CustomDeviceTypes.RemoveAt(list.SelectedIndices[0]);
                RefreshList();
            };
            Button closeButton = new Button { Text = "关闭", DialogResult = DialogResult.OK, Location = new Point(535, 112), Size = new Size(70, 30) };
            edit.Controls.Add(nameLabel);
            edit.Controls.Add(nameText);
            edit.Controls.Add(iconLabel);
            edit.Controls.Add(iconPathText);
            edit.Controls.Add(browseButton);
            edit.Controls.Add(groupLabel);
            edit.Controls.Add(groupNumber);
            edit.Controls.Add(pollLabel);
            edit.Controls.Add(pollMode);
            edit.Controls.Add(addButton);
            edit.Controls.Add(updateButton);
            edit.Controls.Add(deleteButton);
            edit.Controls.Add(closeButton);
            Controls.Add(edit);
            Controls.Add(list);
            AcceptButton = closeButton;
            CancelButton = closeButton;
        }

        private void AddOrUpdate(bool updateExisting)
        {
            if (string.IsNullOrWhiteSpace(nameText.Text))
            {
                MessageBox.Show(this, "请输入设备类型名称。", "自定义设备类型", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            CustomDeviceType item = new CustomDeviceType
            {
                Name = nameText.Text.Trim(),
                IconPath = iconPathText.Text.Trim(),
                Group = (int)groupNumber.Value,
                PollMode = (int)pollMode.Value
            };
            if (updateExisting && list.SelectedIndices.Count > 0)
            {
                int index = list.SelectedIndices[0];
                item.Id = settings.CustomDeviceTypes[index].Id;
                settings.CustomDeviceTypes[index] = item;
            }
            else
            {
                item.Id = 1;
                for (int i = 0; i < settings.CustomDeviceTypes.Count; i++) item.Id = Math.Max(item.Id, settings.CustomDeviceTypes[i].Id + 1);
                settings.CustomDeviceTypes.Add(item);
            }
            RefreshList();
            for (int i = 0; i < list.Items.Count; i++)
                if (list.Items[i].Tag != null && (int)list.Items[i].Tag == settings.CustomDeviceTypes.IndexOf(item)) list.Items[i].Selected = true;
        }

        private void LoadSelected()
        {
            if (list.SelectedIndices.Count == 0) return;
            CustomDeviceType item = settings.CustomDeviceTypes[list.SelectedIndices[0]];
            nameText.Text = item.Name;
            iconPathText.Text = item.IconPath;
            groupNumber.Value = Math.Max(0, Math.Min(999, item.Group));
            pollMode.Value = Math.Max(0, Math.Min(10, item.PollMode));
        }

        private void RefreshList()
        {
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < settings.CustomDeviceTypes.Count; i++)
            {
                CustomDeviceType item = settings.CustomDeviceTypes[i];
                ListViewItem listItem = new ListViewItem(item.Name ?? "");
                listItem.SubItems.Add(item.IconPath ?? "");
                listItem.SubItems.Add(item.Group.ToString());
                listItem.SubItems.Add(item.PollMode.ToString());
                listItem.Tag = i;
                list.Items.Add(listItem);
            }
            list.EndUpdate();
        }
    }

    public sealed class PrintSettings
    {
        public bool Landscape { get; set; }
        public bool FitToPage { get; set; }
        public int Copies { get; set; }
        public bool SelectedAreaOnly { get; set; }
        public bool ShowBackground { get; set; }
        public bool ShowBorder { get; set; }
        public bool UniformLineColor { get; set; }
    }

    public sealed class EnhancedPrintForm : Form
    {
        private readonly CheckBox landscape = new CheckBox();
        private readonly CheckBox fitToPage = new CheckBox();
        private readonly NumericUpDown copies = new NumericUpDown();
        private readonly CheckBox selectedArea = new CheckBox();
        private readonly CheckBox showBackground = new CheckBox();
        private readonly CheckBox showBorder = new CheckBox();
        private readonly CheckBox uniformLineColor = new CheckBox();
        public PrintSettings Settings { get; private set; }

        public EnhancedPrintForm()
        {
            Text = "增强打印选项";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(380, 280);
            Font = new Font("Microsoft YaHei UI", 9f);
            Settings = new PrintSettings { Landscape = false, FitToPage = true, Copies = 1, SelectedAreaOnly = false, ShowBackground = true, ShowBorder = false, UniformLineColor = false };
            landscape.Text = "横向打印";
            landscape.Checked = Settings.Landscape;
            landscape.SetBounds(20, 20, 200, 25);
            fitToPage.Text = "适应页面大小";
            fitToPage.Checked = Settings.FitToPage;
            fitToPage.SetBounds(20, 50, 200, 25);
            selectedArea.Text = "仅打印选中区域";
            selectedArea.Checked = Settings.SelectedAreaOnly;
            selectedArea.SetBounds(20, 80, 200, 25);
            showBackground.Text = "显示地图背景";
            showBackground.Checked = Settings.ShowBackground;
            showBackground.SetBounds(20, 110, 200, 25);
            showBorder.Text = "显示边框";
            showBorder.Checked = Settings.ShowBorder;
            showBorder.SetBounds(20, 140, 200, 25);
            uniformLineColor.Text = "统一连线颜色";
            uniformLineColor.Checked = Settings.UniformLineColor;
            uniformLineColor.SetBounds(20, 170, 200, 25);
            Label copiesLabel = new Label { Text = "份数", AutoSize = true, Location = new Point(20, 200) };
            copies.SetBounds(70, 197, 60, 28);
            copies.Minimum = 1;
            copies.Maximum = 99;
            copies.Value = 1;
            Button ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(200, 220), Size = new Size(80, 30) };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(290, 220), Size = new Size(80, 30) };
            Controls.Add(landscape);
            Controls.Add(fitToPage);
            Controls.Add(selectedArea);
            Controls.Add(showBackground);
            Controls.Add(showBorder);
            Controls.Add(uniformLineColor);
            Controls.Add(copiesLabel);
            Controls.Add(copies);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            FormClosing += delegate
            {
                Settings.Landscape = landscape.Checked;
                Settings.FitToPage = fitToPage.Checked;
                Settings.Copies = (int)copies.Value;
                Settings.SelectedAreaOnly = selectedArea.Checked;
                Settings.ShowBackground = showBackground.Checked;
                Settings.ShowBorder = showBorder.Checked;
                Settings.UniformLineColor = uniformLineColor.Checked;
            };
        }
    }
}

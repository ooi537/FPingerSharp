using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed partial class MainForm : Form
    {
        private readonly string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
        private NetworkMap currentMap;
        private MonitorEngine monitor;
        private readonly AppSettings settings;
        private readonly NotificationService notifier;
        private readonly MapControl canvas = new MapControl();
        private readonly ListView deviceList = new ListView();
        private readonly ListView eventList = new ListView();
        private readonly TextBox searchText = new TextBox();
        private readonly ComboBox filterCombo = new ComboBox();
        private readonly DeviceListComparer deviceSorter = new DeviceListComparer();
        private readonly Stack<NetworkMap> undoHistory = new Stack<NetworkMap>();
        private readonly Stack<NetworkMap> redoHistory = new Stack<NetworkMap>();
        private readonly ToolStripStatusLabel stateLabel = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel countLabel = new ToolStripStatusLabel();
        private readonly ToolStripStatusLabel mapLabel = new ToolStripStatusLabel();
        private readonly ToolStripButton editButton = new ToolStripButton();
        private readonly ToolStripButton lineButton = new ToolStripButton();
        private readonly NotifyIcon trayIcon = new NotifyIcon();
        private readonly System.Windows.Forms.Timer checkTimer = new System.Windows.Forms.Timer();
        private readonly SplitContainer mainSplit = new SplitContainer();
        private bool dirty;
        private bool synchronizingSelection;

        public MainForm(string initialMap)
        {
            settings = AppSettings.Load();
            notifier = new NotificationService(baseDirectory);
            Text = "FPingerSharp - 现代网络监控";
            Font = new Font("Microsoft YaHei UI", 9f);
            Size = new Size(1220, 790);
            MinimumSize = new Size(900, 600);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            string iconPath = Path.Combine(baseDirectory, "app.ico");
            if (File.Exists(iconPath)) Icon = new Icon(iconPath);
            else Icon = SystemIcons.Application;

            BuildMenusAndToolbar();
            BuildMainArea();
            BuildStatusAndTray();
            InitializeAdvancedFeatures();

            canvas.DeviceDoubleClicked += delegate(object sender, DeviceEventArgs e) { EditDevice(e.Device); };
            canvas.DeviceDragStarted += delegate { SaveUndo(); };
            canvas.DeviceMoved += delegate { MarkDirty(); };
            canvas.ContextRequested += ContextRequested;
            canvas.LineCreationRequested += LineCreated;
            canvas.SelectionChanged += CanvasSelectionChanged;
            deviceList.DoubleClick += delegate { EditDevice(GetSelectedDevice()); };
            deviceList.SelectedIndexChanged += DeviceListSelectionChanged;
            checkTimer.Interval = 1000;
            checkTimer.Tick += CheckTimerTick;

            string mapPath = string.IsNullOrWhiteSpace(initialMap) ? Path.Combine(baseDirectory, @"Maps\Demo.map") : initialMap;
            if (File.Exists(mapPath)) LoadMap(mapPath);
            else CreateNewMap();
            Shown += InitialCheck;
        }

        private void BuildMenusAndToolbar()
        {
            MenuStrip menu = new MenuStrip();
            ToolStripMenuItem file = new ToolStripMenuItem("文件(&F)");
            file.DropDownItems.Add("新建地图", null, delegate { if (ConfirmDiscardChanges()) CreateNewMap(); });
            ((ToolStripMenuItem)file.DropDownItems.Add("打开地图...", null, delegate { OpenMapDialog(); })).ShortcutKeys = Keys.Control | Keys.O;
            ((ToolStripMenuItem)file.DropDownItems.Add("保存地图", null, delegate { SaveMap(); })).ShortcutKeys = Keys.Control | Keys.S;
            file.DropDownItems.Add("地图另存为...", null, delegate { SaveMapAs(); });
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add("导出地图 PNG...", null, delegate { ExportPng(); });
            file.DropDownItems.Add("导出状态 HTML...", null, delegate { ExportHtml(); });
            file.DropDownItems.Add(new ToolStripSeparator());
            file.DropDownItems.Add("退出", null, delegate { Close(); });

            ToolStripMenuItem map = new ToolStripMenuItem("地图(&M)");
            map.DropDownItems.Add("添加设备", null, delegate { AddDevice(); });
            map.DropDownItems.Add("批量导入 CSV...", null, delegate { ImportCsv(); });
            map.DropDownItems.Add("添加线条", null, delegate { ToggleLineMode(); });
            map.DropDownItems.Add("锁定设备位置", null, delegate { ToggleEditMode(); });
            map.DropDownItems.Add("自动网格布局", null, delegate { AutoLayout(); });
            map.DropDownItems.Add("适应窗口", null, delegate { canvas.FitToWindow(); });
            map.DropDownItems.Add(new ToolStripSeparator());
            ((ToolStripMenuItem)map.DropDownItems.Add("立即检测全部", null, async delegate { await CheckAll(); })).ShortcutKeys = Keys.F5;
            map.DropDownItems.Add("暂停监控", null, delegate { PauseMonitoring(); });
            map.DropDownItems.Add("恢复监控", null, async delegate { await StartMonitoring(); });

            ToolStripMenuItem edit = new ToolStripMenuItem("编辑与视图(&E)");
            ((ToolStripMenuItem)edit.DropDownItems.Add("撤销", null, delegate { Undo(); })).ShortcutKeys = Keys.Control | Keys.Z;
            ((ToolStripMenuItem)edit.DropDownItems.Add("重做", null, delegate { Redo(); })).ShortcutKeys = Keys.Control | Keys.Y;
            edit.DropDownItems.Add(new ToolStripSeparator());
            edit.DropDownItems.Add("自定义图标管理...", null, delegate { OpenCustomIconManager(); });

            ToolStripMenuItem tools = new ToolStripMenuItem("工具(&T)");
            tools.DropDownItems.Add("监控与通知设置...", null, delegate { OpenSettings(); });
            tools.DropDownItems.Add("历史统计与响应曲线...", null, delegate { OpenHistory(); });
            tools.DropDownItems.Add("TraceRoute...", null, delegate { OpenTraceRoute(GetSelectedDevice()); });
            tools.DropDownItems.Add("资产清单查看器...", null, delegate { OpenInventory(); });
            tools.DropDownItems.Add("打开事件日志目录", null, delegate
            {
                Directory.CreateDirectory(AppSettings.SettingsDirectory);
                Process.Start("explorer.exe", AppSettings.SettingsDirectory);
            });

            ToolStripMenuItem help = new ToolStripMenuItem("帮助(&H)");
            help.DropDownItems.Add("关于 FPingerSharp", null, delegate { ShowAbout(); });
            menu.Items.Add(file);
            menu.Items.Add(map);
            menu.Items.Add(edit);
            menu.Items.Add(tools);
            menu.Items.Add(help);
            MainMenuStrip = menu;

            ToolStrip toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, ImageScalingSize = new Size(20, 20) };
            toolbar.Items.Add(new ToolStripButton("新建", null, delegate { if (ConfirmDiscardChanges()) CreateNewMap(); }));
            toolbar.Items.Add(new ToolStripButton("打开", null, delegate { OpenMapDialog(); }));
            toolbar.Items.Add(new ToolStripButton("保存", null, delegate { SaveMap(); }));
            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(new ToolStripButton("添加设备", null, delegate { AddDevice(); }));
            editButton.Text = "锁定位置";
            editButton.CheckOnClick = true;
            editButton.ToolTipText = "默认可直接拖动设备；选中后锁定设备位置";
            editButton.CheckedChanged += delegate { canvas.EditMode = editButton.Checked; };
            toolbar.Items.Add(editButton);
            lineButton.Text = "设备连线";
            lineButton.CheckOnClick = true;
            lineButton.CheckedChanged += delegate { if (lineButton.Checked) canvas.PolylineMode = false; canvas.LinkMode = lineButton.Checked; stateLabel.Text = lineButton.Checked ? "依次点击两台设备完成连线" : "监控就绪"; };
            toolbar.Items.Add(lineButton);
            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(new ToolStripButton("立即检测", null, async delegate { await CheckAll(); }));
            toolbar.Items.Add(new ToolStripButton("放大", null, delegate { canvas.Zoom += 0.1f; }));
            toolbar.Items.Add(new ToolStripButton("缩小", null, delegate { canvas.Zoom -= 0.1f; }));
            toolbar.Items.Add(new ToolStripButton("适应窗口", null, delegate { canvas.FitToWindow(); }));
            toolbar.Items.Add(new ToolStripButton("历史统计", null, delegate { OpenHistory(); }));
            toolbar.Items.Add(new ToolStripButton("设置", null, delegate { OpenSettings(); }));
            AddAdvancedMenuItems(file, map, edit, tools, toolbar);

            Controls.Add(toolbar);
            Controls.Add(menu);
        }

        private void BuildMainArea()
        {
            mainSplit.Dock = DockStyle.Fill;
            mainSplit.Orientation = Orientation.Horizontal;
            mainSplit.Panel2MinSize = 25;
            mainSplit.Panel1MinSize = 25;

            canvas.Dock = DockStyle.Fill;
            canvas.EditMode = false;
            mainSplit.Panel1.Controls.Add(canvas);

            TabControl tabs = new TabControl { Dock = DockStyle.Fill };
            TabPage devicesPage = new TabPage("设备状态");
            TabPage eventsPage = new TabPage("事件记录");
            tabs.TabPages.Add(devicesPage);
            tabs.TabPages.Add(eventsPage);

            deviceList.Dock = DockStyle.Fill;
            deviceList.View = View.Details;
            deviceList.FullRowSelect = true;
            deviceList.GridLines = true;
            deviceList.HideSelection = false;
            deviceList.Columns.Add("设备", 180);
            deviceList.Columns.Add("地址 / 路径", 260);
            deviceList.Columns.Add("检测方式", 150);
            deviceList.Columns.Add("状态", 70);
            deviceList.Columns.Add("响应", 85);
            deviceList.Columns.Add("最后检测", 155);
            deviceList.Columns.Add("详情", 360);
            deviceList.ListViewItemSorter = deviceSorter;
            deviceList.ColumnClick += delegate(object sender, ColumnClickEventArgs e)
            {
                if (deviceSorter.Column == e.Column) deviceSorter.Ascending = !deviceSorter.Ascending;
                else { deviceSorter.Column = e.Column; deviceSorter.Ascending = true; }
                deviceList.Sort();
            };

            Panel filters = new Panel { Dock = DockStyle.Top, Height = 38, Padding = new Padding(8, 5, 8, 4) };
            Label searchCaption = new Label { Text = "搜索", AutoSize = true, Location = new Point(10, 10) };
            searchText.Location = new Point(52, 6);
            searchText.Width = 240;
            searchText.TextChanged += delegate { RefreshDeviceList(); };
            filterCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            filterCombo.Location = new Point(305, 6);
            filterCombo.Width = 130;
            filterCombo.Items.AddRange(new object[] { "全部设备", "仅离线", "仅在线", "未知 / 暂停" });
            filterCombo.SelectedIndex = 0;
            filterCombo.SelectedIndexChanged += delegate { RefreshDeviceList(); };
            filters.Controls.Add(searchCaption);
            filters.Controls.Add(searchText);
            filters.Controls.Add(filterCombo);
            devicesPage.Controls.Add(deviceList);
            devicesPage.Controls.Add(filters);
            filters.BringToFront();

            eventList.Dock = DockStyle.Fill;
            eventList.View = View.Details;
            eventList.FullRowSelect = true;
            eventList.GridLines = true;
            eventList.Columns.Add("时间", 155);
            eventList.Columns.Add("设备", 180);
            eventList.Columns.Add("事件", 150);
            eventList.Columns.Add("详情", 650);
            eventsPage.Controls.Add(eventList);
            mainSplit.Panel2.Controls.Add(tabs);
            Controls.Add(mainSplit);
            mainSplit.BringToFront();
        }

        private void BuildStatusAndTray()
        {
            StatusStrip status = new StatusStrip();
            stateLabel.Text = "正在初始化";
            stateLabel.Width = 160;
            countLabel.Text = "在线 0 / 离线 0 / 未知 0";
            countLabel.Width = 230;
            mapLabel.Spring = true;
            mapLabel.TextAlign = ContentAlignment.MiddleLeft;
            status.Items.Add(stateLabel);
            status.Items.Add(countLabel);
            status.Items.Add(mapLabel);
            Controls.Add(status);
            status.BringToFront();

            trayIcon.Text = "FPingerSharp 网络监控";
            trayIcon.Icon = Icon;
            trayIcon.Visible = true;
            trayIcon.DoubleClick += delegate { RestoreFromTray(); };
            ContextMenuStrip trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("打开主窗口", null, delegate { RestoreFromTray(); });
            trayMenu.Items.Add("立即检测", null, async delegate { await CheckAll(); });
            trayMenu.Items.Add("退出", null, delegate { Close(); });
            trayIcon.ContextMenuStrip = trayMenu;
            EnhanceTrayIcon();
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                mainSplit.Panel1MinSize = 220;
                mainSplit.Panel2MinSize = 145;
                int distance = Math.Max(mainSplit.Panel1MinSize, mainSplit.Height - 225);
                distance = Math.Min(distance, mainSplit.Height - mainSplit.Panel2MinSize);
                mainSplit.SplitterDistance = distance;
            }
            catch { }
        }

        private async void InitialCheck(object sender, EventArgs e)
        {
            Shown -= InitialCheck;
            checkTimer.Start();
            await StartMonitoring();
        }

        private void LoadMap(string path)
        {
            try
            {
                string previousPath = currentMap == null ? "" : currentMap.FilePath;
                currentMap = LegacyMap.Load(path);
                canvas.Map = currentMap;
                SetupMonitor();
                dirty = false;
                RefreshDeviceList();
                UpdateTitle();
                RegisterMapOpened(path, previousPath);
                AddEvent("系统", "加载地图", path);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "地图读取失败：\r\n" + ex.Message, "FPingerSharp", MessageBoxButtons.OK, MessageBoxIcon.Error);
                CreateNewMap();
            }
        }

        private void SetupMonitor()
        {
            if (monitor != null)
            {
                monitor.DeviceChecked -= DeviceChecked;
                monitor.CancelPending();
            }
            monitor = new MonitorEngine(currentMap);
            monitor.IntervalSeconds = settings.CheckIntervalSeconds;
            monitor.TimeoutMilliseconds = settings.TimeoutMilliseconds;
            monitor.ConfigureLimits(settings.MaxParallelChecks, settings.FailureThreshold, settings.RecoveryThreshold);
            monitor.DeviceChecked += DeviceChecked;
        }

        private void CreateNewMap()
        {
            currentMap = new NetworkMap();
            currentMap.RootDirectory = baseDirectory;
            canvas.Map = currentMap;
            SetupMonitor();
            undoHistory.Clear();
            redoHistory.Clear();
            dirty = false;
            RefreshDeviceList();
            UpdateTitle();
            AddEvent("系统", "新建地图", "已创建空白地图");
        }

        private void OpenMapDialog()
        {
            if (!ConfirmDiscardChanges()) return;
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Filter = "FPinger 地图 (*.map)|*.map|所有文件 (*.*)|*.*";
                dialog.InitialDirectory = Path.Combine(baseDirectory, "Maps");
                if (dialog.ShowDialog(this) == DialogResult.OK) LoadMap(dialog.FileName);
            }
        }

        private bool SaveMap()
        {
            if (currentMap == null) return false;
            if (string.IsNullOrWhiteSpace(currentMap.FilePath)) return SaveMapAs();
            try
            {
                LegacyMap.Save(currentMap, currentMap.FilePath);
                dirty = false;
                UpdateTitle();
                AddEvent("系统", "保存地图", currentMap.FilePath);
                RegisterMapSaved(currentMap.FilePath);
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "地图保存失败：\r\n" + ex.Message, "FPingerSharp", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private bool SaveMapAs()
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "FPinger 地图 (*.map)|*.map";
                dialog.FileName = "Network.map";
                dialog.InitialDirectory = Path.Combine(baseDirectory, "Maps");
                if (dialog.ShowDialog(this) != DialogResult.OK) return false;
                currentMap.FilePath = dialog.FileName;
                currentMap.RootDirectory = LegacyMap.GetRootDirectory(dialog.FileName);
                return SaveMap();
            }
        }

        private void AddDevice()
        {
            int nextId = 0;
            for (int i = 0; i < currentMap.Devices.Count; i++) nextId = Math.Max(nextId, currentMap.Devices[i].Id + 1);
            DeviceNode device = new DeviceNode();
            device.Id = nextId;
            device.Group = 4;
            device.Name = "新设备";
            device.Address = "127.0.0.1";
            device.OnImage = @"Images\On\Computer.gif";
            device.OffImage = @"Images\Off\Computer.gif";
            Point center = canvas.MapCenter;
            device.Location = new Point(Math.Max(10, center.X - 18), Math.Max(10, center.Y - 18));
            using (DeviceEditForm form = new DeviceEditForm(device))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
            }
            SaveUndo();
            currentMap.Devices.Add(device);
            canvas.SelectedDevice = device;
            MarkDirty();
            RefreshDeviceList();
        }

        private void EditDevice(DeviceNode device)
        {
            if (device == null) return;
            NetworkMap before = currentMap.DeepClone();
            using (DeviceEditForm form = new DeviceEditForm(device))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
            }
            PushUndo(before);
            MarkDirty();
            RefreshDeviceList();
            canvas.Invalidate();
        }

        private void DeleteDevice(DeviceNode device)
        {
            if (device == null) return;
            if (MessageBox.Show(this, "确定删除设备“" + device.Name + "”吗？", "删除设备", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            SaveUndo();
            currentMap.Devices.Remove(device);
            currentMap.Lines.RemoveAll(delegate(MapLine line) { return line.FirstDeviceId == device.Id || line.SecondDeviceId == device.Id; });
            for (int i = 0; i < currentMap.Devices.Count; i++) currentMap.Devices[i].BoundDevices.Remove(device.Id);
            canvas.SelectedDevice = null;
            MarkDirty();
            RefreshDeviceList();
        }

        private void ContextRequested(object sender, MapContextEventArgs e)
        {
            ShowAdvancedContextMenu(e);
        }

        private void LineCreated(object sender, LineCreationEventArgs e)
        {
            SaveUndo();
            MapLine line = new MapLine();
            line.FirstDeviceId = e.First.Id;
            line.SecondDeviceId = e.Second.Id;
            line.Nodes.Add(e.First.Center);
            line.Nodes.Add(e.Second.Center);
            currentMap.Lines.Add(line);
            lineButton.Checked = false;
            canvas.SelectLine(line);
            MarkDirty();
            AddEvent("系统", "创建设备连线", e.First.Name + " → " + e.Second.Name);
            canvas.Invalidate();
        }

        private void ToggleLineMode()
        {
            lineButton.Checked = !lineButton.Checked;
        }

        private void ToggleEditMode()
        {
            editButton.Checked = !editButton.Checked;
        }

        private async System.Threading.Tasks.Task StartMonitoring()
        {
            monitor.Running = true;
            stateLabel.Text = "监控运行中";
            checkTimer.Start();
            await CheckAll();
        }

        private void PauseMonitoring()
        {
            monitor.Running = false;
            stateLabel.Text = "监控已暂停";
        }

        private async System.Threading.Tasks.Task CheckAll()
        {
            if (monitor == null) return;
            stateLabel.Text = "正在并行检测...";
            try { await monitor.CheckAllAsync(); }
            catch (Exception ex) { AddEvent("系统", "检测异常", ex.Message); }
            stateLabel.Text = monitor.Running ? "监控运行中" : "监控已暂停";
            RefreshVisibleRows();
        }

        private async void CheckTimerTick(object sender, EventArgs e)
        {
            if (monitor == null || !monitor.Running) return;
            try { await monitor.CheckDueAsync(); }
            catch (Exception ex) { AddEvent("系统", "检测异常", ex.Message); }
        }

        private void DeviceChecked(object sender, DeviceCheckedEventArgs e)
        {
            if (IsDisposed || Disposing) return;
            if (InvokeRequired)
            {
                BeginInvoke(new EventHandler<DeviceCheckedEventArgs>(DeviceChecked), new object[] { sender, e });
                return;
            }
            if (currentMap == null || !currentMap.Devices.Contains(e.Device)) return;
            HistoryService.Record(currentMap, e.Device);
            RefreshDeviceRow(e.Device);
            RefreshCounts();
            canvas.Invalidate();
            if (e.StateChanged && e.PreviousState != DeviceState.Unknown && e.PreviousState != DeviceState.Paused)
            {
                AddEvent(e.Device.Name, e.PreviousState.ToString() + " → " + e.Device.StateText, e.Device.StatusText);
                bool notify = notifier.Notify(e.Device, e.PreviousState, settings);
                if (notify && settings.TrayNotifications && (e.Device.State == DeviceState.Online || e.Device.State == DeviceState.Offline))
                    trayIcon.ShowBalloonTip(4000, e.Device.Name + " " + e.Device.StateText, e.Device.Address + "\r\n" + e.Device.StatusText, e.Device.State == DeviceState.Offline ? ToolTipIcon.Error : ToolTipIcon.Info);
            }
        }

        private void RefreshDeviceList()
        {
            if (currentMap == null) return;
            int topIndex = deviceList.Items.Count > 0 && deviceList.TopItem != null ? deviceList.TopItem.Index : 0;
            DeviceNode selected = canvas.SelectedDevice;
            synchronizingSelection = true;
            deviceList.BeginUpdate();
            try
            {
                deviceList.Items.Clear();
                for (int i = 0; i < currentMap.Devices.Count; i++)
                {
                    DeviceNode device = currentMap.Devices[i];
                    if (!MatchesFilter(device)) continue;
                    ListViewItem item = CreateDeviceItem(device);
                    deviceList.Items.Add(item);
                    if (canvas.SelectedDevices.Contains(device)) item.Selected = true;
                }
                if (deviceList.Items.Count > 0 && topIndex >= 0 && topIndex < deviceList.Items.Count)
                {
                    try { deviceList.TopItem = deviceList.Items[topIndex]; } catch { }
                }
            }
            finally
            {
                deviceList.EndUpdate();
                synchronizingSelection = false;
            }
            RefreshCounts();
        }

        private bool MatchesFilter(DeviceNode device)
        {
            string query = searchText.Text.Trim();
            if (query.Length > 0 && (device.Name ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0 && (device.Address ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) return false;
            switch (filterCombo.SelectedIndex)
            {
                case 1: return device.State == DeviceState.Offline;
                case 2: return device.State == DeviceState.Online;
                case 3: return device.State != DeviceState.Online && device.State != DeviceState.Offline;
                default: return true;
            }
        }

        private ListViewItem CreateDeviceItem(DeviceNode device)
        {
            ListViewItem item = new ListViewItem(device.Name.Replace("\n", " "));
            item.SubItems.Add(device.Address);
            item.SubItems.Add(device.MethodText);
            item.SubItems.Add(device.StateText);
            item.SubItems.Add(device.LastRoundTripMs >= 0 ? device.LastRoundTripMs + " ms" : "-");
            item.SubItems.Add(device.LastChecked == DateTime.MinValue ? "-" : device.LastChecked.ToString("yyyy-MM-dd HH:mm:ss"));
            item.SubItems.Add(device.StatusText);
            item.Tag = device;
            item.ForeColor = device.State == DeviceState.Online ? Color.DarkGreen : device.State == DeviceState.Offline ? Color.DarkRed : Color.DimGray;
            return item;
        }

        private void RefreshDeviceRow(DeviceNode device)
        {
            for (int i = 0; i < deviceList.Items.Count; i++)
            {
                ListViewItem item = deviceList.Items[i];
                if (item.Tag != device) continue;
                if (!MatchesFilter(device)) { deviceList.Items.RemoveAt(i); return; }
                ListViewItem updated = CreateDeviceItem(device);
                for (int column = 0; column < updated.SubItems.Count; column++) item.SubItems[column].Text = updated.SubItems[column].Text;
                item.ForeColor = updated.ForeColor;
                return;
            }
            if (MatchesFilter(device)) deviceList.Items.Add(CreateDeviceItem(device));
        }

        private void RefreshVisibleRows()
        {
            if (currentMap == null) return;
            for (int i = 0; i < currentMap.Devices.Count; i++) RefreshDeviceRow(currentMap.Devices[i]);
            RefreshCounts();
        }

        private void RefreshCounts()
        {
            int online = 0, offline = 0, unknown = 0;
            for (int i = 0; i < currentMap.Devices.Count; i++)
            {
                DeviceState state = currentMap.Devices[i].State;
                if (state == DeviceState.Online) online++;
                else if (state == DeviceState.Offline) offline++;
                else unknown++;
            }
            countLabel.Text = "在线 " + online + " / 离线 " + offline + " / 其他 " + unknown;
        }

        private void AddEvent(string device, string action, string details)
        {
            ListViewItem item = new ListViewItem(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            item.SubItems.Add(device ?? "");
            item.SubItems.Add(action ?? "");
            item.SubItems.Add(details ?? "");
            eventList.Items.Insert(0, item);
            while (eventList.Items.Count > 1000) eventList.Items.RemoveAt(eventList.Items.Count - 1);
            NotificationService.AppendEvent((device ?? "") + "\t" + (action ?? "") + "\t" + (details ?? ""));
        }

        private DeviceNode GetSelectedDevice()
        {
            if (canvas.SelectedDevice != null) return canvas.SelectedDevice;
            if (deviceList.SelectedItems.Count > 0) return deviceList.SelectedItems[0].Tag as DeviceNode;
            return null;
        }

        private void CanvasSelectionChanged(object sender, EventArgs e)
        {
            if (synchronizingSelection) return;
            synchronizingSelection = true;
            try
            {
                deviceList.SelectedItems.Clear();
                for (int i = 0; i < deviceList.Items.Count; i++)
                {
                    DeviceNode device = deviceList.Items[i].Tag as DeviceNode;
                    if (device != null && canvas.SelectedDevices.Contains(device)) deviceList.Items[i].Selected = true;
                }
            }
            finally { synchronizingSelection = false; }
            UpdateClipboardMenuStates();
        }

        private void DeviceListSelectionChanged(object sender, EventArgs e)
        {
            if (synchronizingSelection) return;
            List<DeviceNode> selected = new List<DeviceNode>();
            for (int i = 0; i < deviceList.SelectedItems.Count; i++)
            {
                DeviceNode device = deviceList.SelectedItems[i].Tag as DeviceNode;
                if (device != null) selected.Add(device);
            }
            canvas.SelectDevices(selected);
        }

        private void OpenHistory()
        {
            if (currentMap == null || currentMap.Devices.Count == 0)
            {
                MessageBox.Show(this, "当前地图没有设备。", "历史统计", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (HistoryForm form = new HistoryForm(currentMap, GetSelectedDevice())) form.ShowDialog(this);
        }

        private void ImportCsv()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Filter = "CSV 设备清单 (*.csv)|*.csv|所有文件 (*.*)|*.*";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    NetworkMap before = currentMap.DeepClone();
                    int imported = CsvDeviceImporter.Import(currentMap, dialog.FileName);
                    if (imported == 0)
                    {
                        MessageBox.Show(this, "CSV 中没有可导入的设备。前两列应为名称、地址，也支持 name,address,method,port,x,y,group 表头。", "批量导入", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return;
                    }
                    PushUndo(before);
                    MarkDirty();
                    RefreshDeviceList();
                    canvas.FitToWindow();
                    AddEvent("系统", "批量导入设备", dialog.FileName + "，共 " + imported + " 台");
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "CSV 导入失败：\r\n" + ex.Message, "批量导入", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void AutoLayout()
        {
            if (currentMap == null || currentMap.Devices.Count == 0) return;
            SaveUndo();
            canvas.AutoLayoutGrid();
            MarkDirty();
        }

        private void SaveUndo()
        {
            if (currentMap != null) PushUndo(currentMap.DeepClone());
        }

        private void PushUndo(NetworkMap snapshot)
        {
            if (undoHistory.Count >= 30)
            {
                NetworkMap[] items = undoHistory.ToArray();
                undoHistory.Clear();
                for (int i = items.Length - 2; i >= 0; i--) undoHistory.Push(items[i]);
            }
            undoHistory.Push(snapshot);
            redoHistory.Clear();
        }

        private void Undo()
        {
            if (undoHistory.Count == 0) return;
            redoHistory.Push(currentMap.DeepClone());
            RestoreSnapshot(undoHistory.Pop());
        }

        private void Redo()
        {
            if (redoHistory.Count == 0) return;
            undoHistory.Push(currentMap.DeepClone());
            RestoreSnapshot(redoHistory.Pop());
        }

        private void RestoreSnapshot(NetworkMap snapshot)
        {
            currentMap = snapshot;
            canvas.Map = currentMap;
            SetupMonitor();
            dirty = true;
            RefreshDeviceList();
            UpdateTitle();
            AddEvent("系统", "恢复地图编辑状态", "撤销 / 重做");
        }

        private void OpenTraceRoute(DeviceNode device)
        {
            string address = device != null ? device.Address : "127.0.0.1";
            using (TraceRouteForm form = new TraceRouteForm(address)) form.ShowDialog(this);
        }

        private void OpenInventory()
        {
            string directory = currentMap != null ? Path.Combine(currentMap.RootDirectory, "Inventory") : Path.Combine(baseDirectory, "Inventory");
            if (!Directory.Exists(directory)) directory = Path.Combine(baseDirectory, "Inventory");
            using (InventoryForm form = new InventoryForm(directory)) form.ShowDialog(this);
        }

        private void OpenSettings()
        {
            using (SettingsForm form = new SettingsForm(settings))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                form.Settings.CopyTo(settings);
                try { settings.Save(); }
                catch (Exception ex) { MessageBox.Show(this, "设置保存失败：" + ex.Message, "设置", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                monitor.IntervalSeconds = settings.CheckIntervalSeconds;
                monitor.TimeoutMilliseconds = settings.TimeoutMilliseconds;
                monitor.ConfigureLimits(settings.MaxParallelChecks, settings.FailureThreshold, settings.RecoveryThreshold);
                AddEvent("系统", "更新设置", "检测周期 " + settings.CheckIntervalSeconds + " 秒，并发 " + settings.MaxParallelChecks + "，离线确认 " + settings.FailureThreshold + " 次");
            }
        }

        private void ExportPng()
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "PNG 图片 (*.png)|*.png";
                dialog.FileName = "FPingerSharp-Map.png";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using (Bitmap bitmap = canvas.RenderToBitmap()) bitmap.Save(dialog.FileName, ImageFormat.Png);
                    AddEvent("系统", "导出 PNG", dialog.FileName);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void ExportHtml()
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = "HTML 报告 (*.html)|*.html";
                dialog.FileName = "FPingerSharp-Report.html";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    ReportExporter.ExportHtml(currentMap, dialog.FileName);
                    AddEvent("系统", "导出 HTML", dialog.FileName);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "导出失败", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void ShowAbout()
        {
            MessageBox.Show(this,
                "FPingerSharp 0.4\r\n\r\nFriendly Pinger 的 C# 现代化重实现。\r\n\r\n本版按原版操作手册补齐：多选框选、成组拖动与键盘微调、对齐和等间距、标签与自由折线编辑、网段扫描添加设备、最近地图与拖放打开、地图信息、打印预览和打印、外部命令、DNS 缓存清理、事件命令。\r\n\r\n保留新版图标、旧 MAP、ICMP/TCP/文件/目录监控、通知、TraceRoute、资产、历史统计和 PNG/HTML 导出。\r\n\r\n旧版图片和声音版权归原软件作者所有。",
                "关于 FPingerSharp", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void MarkDirty()
        {
            dirty = true;
            UpdateTitle();
            RefreshCounts();
            canvas.Invalidate();
        }

        private void UpdateTitle()
        {
            string path = currentMap == null ? "" : currentMap.FilePath;
            Text = "FPingerSharp - " + (string.IsNullOrEmpty(path) ? "未命名地图" : Path.GetFileName(path)) + (dirty ? " *" : "");
            mapLabel.Text = path;
        }

        private bool ConfirmDiscardChanges()
        {
            if (!dirty) return true;
            DialogResult result = MessageBox.Show(this, "当前地图尚未保存，是否先保存？", "FPingerSharp", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (result == DialogResult.Cancel) return false;
            if (result == DialogResult.Yes && !SaveMap()) return false;
            return true;
        }

        private void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized && settings.TrayNotifications)
            {
                Hide();
                if (trayHideShowMenuItem != null) trayHideShowMenuItem.Text = "显示主窗口";
                trayIcon.ShowBalloonTip(1500, "FPingerSharp", "程序仍在后台监控，双击托盘图标恢复。", ToolTipIcon.Info);
            }
            else if (WindowState == FormWindowState.Normal && trayHideShowMenuItem != null)
            {
                trayHideShowMenuItem.Text = "隐藏主窗口";
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!ConfirmDiscardChanges())
            {
                e.Cancel = true;
                return;
            }
            checkTimer.Stop();
            if (monitor != null) monitor.CancelPending();
            trayIcon.Visible = false;
            base.OnFormClosing(e);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed partial class MainForm : Form
    {
        private ToolStripMenuItem recentMapsMenu;
        private ToolStripMenuItem previousMapMenu;
        private ToolStripMenuItem hintsMenuItem;
        private string previousMapPath = "";

        private void InitializeAdvancedFeatures()
        {
            if (settings.RecentMaps == null) settings.RecentMaps = new List<string>();
            if (settings.ExternalCommands == null) settings.ExternalCommands = new List<ExternalCommandSetting>();
            canvas.ShowHints = settings.ShowHints;
            if (hintsMenuItem != null) hintsMenuItem.Checked = settings.ShowHints;
            RebuildRecentMapsMenu();
            AllowDrop = true;
            DragEnter += MapDragEnter;
            DragDrop += MapDragDrop;
            KeyPreview = true;
            KeyDown += AdvancedMainKeyDown;
            canvas.LabelDoubleClicked += delegate(object sender, LabelEventArgs e) { EditLabel(e.Label); };
            canvas.LineDoubleClicked += delegate(object sender, MapLineEventArgs e) { EditLine(e.Line); };
            canvas.PolylineCreated += delegate(object sender, PolylineEventArgs e) { CreatePolyline(e.Nodes); };
            canvas.DeleteRequested += delegate { DeleteSelectedObjects(); };
            searchText.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                FindDevicesOnMap();
                e.SuppressKeyPress = true;
                e.Handled = true;
            };
            if (searchText.Parent != null)
            {
                Button locate = new Button { Text = "地图定位", Bounds = new Rectangle(445, 5, 82, 28) };
                locate.Click += delegate { FindDevicesOnMap(); };
                searchText.Parent.Controls.Add(locate);
                locate.BringToFront();
            }
        }

        private void AddAdvancedMenuItems(ToolStripMenuItem file, ToolStripMenuItem map, ToolStripMenuItem edit, ToolStripMenuItem tools, ToolStrip toolbar)
        {
            recentMapsMenu = new ToolStripMenuItem("最近地图");
            previousMapMenu = new ToolStripMenuItem("上一张地图", null, delegate { OpenPreviousMap(); }) { Enabled = false };
            file.DropDownItems.Insert(2, recentMapsMenu);
            file.DropDownItems.Insert(3, previousMapMenu);
            int index = file.DropDownItems.Count - 1;
            file.DropDownItems.Insert(index, new ToolStripSeparator());
            file.DropDownItems.Insert(index + 1, new ToolStripMenuItem("地图信息...", null, delegate { ShowMapInfo(); }));
            file.DropDownItems.Insert(index + 2, new ToolStripMenuItem("页面设置...", null, delegate { SetupMapPage(); }));
            file.DropDownItems.Insert(index + 3, new ToolStripMenuItem("打印预览...", null, delegate { PreviewMap(); }));
            ToolStripMenuItem print = new ToolStripMenuItem("打印地图...", null, delegate { PrintMap(); });
            print.ShortcutKeys = Keys.Control | Keys.P;
            file.DropDownItems.Insert(index + 4, print);

            ToolStripMenuItem scan = new ToolStripMenuItem("扫描网络并添加设备...", null, delegate { ScanNetwork(); });
            scan.ShortcutKeys = Keys.Control | Keys.I;
            map.DropDownItems.Add(scan);
            map.DropDownItems.Add("添加标签...", null, delegate { AddLabel(canvas.MapCenter); });
            ToolStripMenuItem polyline = new ToolStripMenuItem("绘制自由折线", null, delegate { StartPolyline(); });
            polyline.ShortcutKeys = Keys.F3;
            map.DropDownItems.Add(polyline);
            map.DropDownItems.Add(new ToolStripSeparator());
            map.DropDownItems.Add(CreateAlignmentMenu());
            map.DropDownItems.Add("批量修改设备类型...", null, delegate { BatchChangeDeviceType(); });
            map.DropDownItems.Add("选中设备名称改为地址", null, delegate { NamesFromAddresses(); });
            map.DropDownItems.Add("根据设备名称解析地址", null, async delegate { await AddressesFromNames(); });

            ToolStripMenuItem selectAll = new ToolStripMenuItem("全选地图对象", null, delegate { canvas.SelectAllObjects(); });
            selectAll.ShortcutKeys = Keys.Control | Keys.A;
            ToolStripMenuItem delete = new ToolStripMenuItem("删除选中对象", null, delegate { DeleteSelectedObjects(); });
            delete.ShortcutKeys = Keys.Delete;
            edit.DropDownItems.Insert(3, selectAll);
            edit.DropDownItems.Insert(4, delete);
            edit.DropDownItems.Insert(5, new ToolStripSeparator());
            ToolStripMenuItem find = new ToolStripMenuItem("查找并定位设备...", null, delegate { searchText.Focus(); searchText.SelectAll(); });
            find.ShortcutKeys = Keys.Control | Keys.F;
            edit.DropDownItems.Add(find);
            hintsMenuItem = new ToolStripMenuItem("显示设备和连线提示") { CheckOnClick = true, Checked = settings.ShowHints };
            hintsMenuItem.CheckedChanged += delegate
            {
                settings.ShowHints = hintsMenuItem.Checked;
                canvas.ShowHints = hintsMenuItem.Checked;
                try { settings.Save(); } catch { }
            };
            edit.DropDownItems.Add(hintsMenuItem);

            tools.DropDownItems.Add("扫描网络...", null, delegate { ScanNetwork(); });
            tools.DropDownItems.Add("管理外部命令...", null, delegate { ManageExternalCommands(); });
            tools.DropDownItems.Add("事件命令与日志保留...", null, delegate { ConfigureEventCommand(); });
            tools.DropDownItems.Add("清除 DNS 缓存", null, delegate { ClearDnsCache(); });
            tools.DropDownItems.Add("地图信息...", null, delegate { ShowMapInfo(); });

            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(new ToolStripButton("扫描", null, delegate { ScanNetwork(); }));
            toolbar.Items.Add(new ToolStripButton("标签", null, delegate { AddLabel(canvas.MapCenter); }));
            toolbar.Items.Add(new ToolStripButton("折线", null, delegate { StartPolyline(); }));
            ToolStripDropDownButton align = new ToolStripDropDownButton("对齐");
            ToolStripMenuItem alignmentItems = CreateAlignmentMenu();
            while (alignmentItems.DropDownItems.Count > 0)
            {
                ToolStripItem item = alignmentItems.DropDownItems[0];
                alignmentItems.DropDownItems.RemoveAt(0);
                align.DropDownItems.Add(item);
            }
            toolbar.Items.Add(align);
            toolbar.Items.Add(new ToolStripButton("打印", null, delegate { PreviewMap(); }));
            AddMissingMenuItems(file, map, edit, tools, toolbar);
        }

        private ToolStripMenuItem CreateAlignmentMenu()
        {
            ToolStripMenuItem menu = new ToolStripMenuItem("对齐与排列");
            AddAlignmentItem(menu, "左对齐", "Left", 2);
            AddAlignmentItem(menu, "水平居中", "HorizontalCenter", 2);
            AddAlignmentItem(menu, "右对齐", "Right", 2);
            AddAlignmentItem(menu, "顶部对齐", "Top", 2);
            AddAlignmentItem(menu, "垂直居中", "VerticalCenter", 2);
            AddAlignmentItem(menu, "底部对齐", "Bottom", 2);
            menu.DropDownItems.Add(new ToolStripSeparator());
            AddAlignmentItem(menu, "对齐到 10×10 网格", "Grid", 1);
            menu.DropDownItems.Add("水平等间距", null, delegate { DistributeSelected(true); });
            menu.DropDownItems.Add("垂直等间距", null, delegate { DistributeSelected(false); });
            menu.DropDownItems.Add("拉直连线节点", null, delegate { StraightenSelectedLines(); });
            return menu;
        }

        private void AddAlignmentItem(ToolStripMenuItem menu, string text, string operation, int minimum)
        {
            menu.DropDownItems.Add(text, null, delegate
            {
                if (canvas.SelectedDevices.Count < minimum)
                {
                    MessageBox.Show(this, "请先在地图上选择至少 " + minimum + " 台设备。", "对齐与排列", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                SaveUndo();
                MapEditing.AlignDevices(currentMap, canvas.SelectedDevices, operation);
                MarkDirty();
            });
        }

        private void DistributeSelected(bool horizontal)
        {
            if (canvas.SelectedDevices.Count < 3)
            {
                MessageBox.Show(this, "等间距排列需要至少选择 3 台设备。", "对齐与排列", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SaveUndo();
            MapEditing.DistributeDevices(currentMap, canvas.SelectedDevices, horizontal);
            MarkDirty();
        }

        private void StraightenSelectedLines()
        {
            List<MapLine> lines = new List<MapLine>(canvas.SelectedLines);
            if (lines.Count == 0 && canvas.SelectedDevices.Count > 0)
            {
                for (int i = 0; i < currentMap.Lines.Count; i++)
                {
                    MapLine line = currentMap.Lines[i];
                    for (int j = 0; j < canvas.SelectedDevices.Count; j++)
                        if (line.FirstDeviceId == canvas.SelectedDevices[j].Id || line.SecondDeviceId == canvas.SelectedDevices[j].Id)
                        {
                            lines.Add(line);
                            break;
                        }
                }
            }
            if (lines.Count == 0) return;
            SaveUndo();
            MapEditing.StraightenLines(currentMap, lines);
            MarkDirty();
        }

        private void AddLabel(Point location)
        {
            MapLabel label = new MapLabel();
            label.Text = "新标签";
            label.FontName = "Microsoft YaHei UI";
            label.FontSize = 14f;
            label.ForeColor = Color.FromArgb(30, 41, 59);
            label.Location = new Point(Math.Max(0, location.X - 40), Math.Max(0, location.Y - 15));
            using (LabelEditForm form = new LabelEditForm(label))
                if (form.ShowDialog(this) != DialogResult.OK) return;
            SaveUndo();
            currentMap.Labels.Add(label);
            canvas.SelectLabel(label);
            MarkDirty();
        }

        private void EditLabel(MapLabel label)
        {
            if (label == null) return;
            NetworkMap before = currentMap.DeepClone();
            using (LabelEditForm form = new LabelEditForm(label))
                if (form.ShowDialog(this) != DialogResult.OK) return;
            PushUndo(before);
            canvas.SelectLabel(label);
            MarkDirty();
        }

        private void StartPolyline()
        {
            lineButton.Checked = false;
            canvas.PolylineMode = true;
            stateLabel.Text = "折线：逐点单击，右键或双击结束，Esc 取消";
            canvas.Focus();
        }

        private void CreatePolyline(List<Point> nodes)
        {
            if (nodes == null || nodes.Count < 2) return;
            SaveUndo();
            MapLine line = new MapLine();
            line.Nodes.AddRange(nodes);
            line.Color = Color.FromArgb(41, 128, 255);
            line.Thickness = 2f;
            line.UseCustomStyle = true;
            currentMap.Lines.Add(line);
            canvas.SelectLine(line);
            stateLabel.Text = monitor.Running ? "监控运行中" : "监控已暂停";
            MarkDirty();
        }

        private void EditLine(MapLine line)
        {
            if (line == null) return;
            NetworkMap before = currentMap.DeepClone();
            using (LineEditForm form = new LineEditForm(line))
                if (form.ShowDialog(this) != DialogResult.OK) return;
            PushUndo(before);
            canvas.SelectLine(line);
            MarkDirty();
        }

        private void DeleteSelectedObjects()
        {
            int count = canvas.SelectedDevices.Count + canvas.SelectedLabels.Count + canvas.SelectedLines.Count;
            if (count == 0) return;
            if (MessageBox.Show(this, "确定删除选中的 " + count + " 个地图对象吗？\r\n删除设备时，其关联连线也会删除。", "删除地图对象", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            SaveUndo();
            List<DeviceNode> devices = new List<DeviceNode>(canvas.SelectedDevices);
            List<MapLabel> labels = new List<MapLabel>(canvas.SelectedLabels);
            List<MapLine> lines = new List<MapLine>(canvas.SelectedLines);
            for (int i = 0; i < devices.Count; i++)
            {
                DeviceNode device = devices[i];
                currentMap.Devices.Remove(device);
                for (int j = 0; j < currentMap.Devices.Count; j++) currentMap.Devices[j].BoundDevices.Remove(device.Id);
                currentMap.Lines.RemoveAll(delegate(MapLine line) { return line.FirstDeviceId == device.Id || line.SecondDeviceId == device.Id; });
            }
            for (int i = 0; i < labels.Count; i++) currentMap.Labels.Remove(labels[i]);
            for (int i = 0; i < lines.Count; i++) currentMap.Lines.Remove(lines[i]);
            canvas.ClearSelection();
            MarkDirty();
            RefreshDeviceList();
        }

        private void BatchChangeDeviceType()
        {
            if (canvas.SelectedDevices.Count == 0)
            {
                MessageBox.Show(this, "请先选择要修改的设备。", "批量修改", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (BatchTypeForm form = new BatchTypeForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                SaveUndo();
                for (int i = 0; i < canvas.SelectedDevices.Count; i++) MapEditing.SetDeviceType(canvas.SelectedDevices[i], form.SelectedGroup);
                MarkDirty();
                RefreshDeviceList();
            }
        }

        private void NamesFromAddresses()
        {
            if (canvas.SelectedDevices.Count == 0) return;
            SaveUndo();
            for (int i = 0; i < canvas.SelectedDevices.Count; i++)
            {
                DeviceNode device = canvas.SelectedDevices[i];
                device.Name = device.Address;
                device.Hint = (device.Hint ?? "").Replace("%Name", device.Name ?? "");
            }
            MarkDirty();
            RefreshDeviceList();
        }

        private async System.Threading.Tasks.Task AddressesFromNames()
        {
            if (canvas.SelectedDevices.Count == 0) return;
            SaveUndo();
            int changed = 0;
            List<DeviceNode> devices = new List<DeviceNode>(canvas.SelectedDevices);
            for (int i = 0; i < devices.Count; i++)
            {
                try
                {
                    devices[i].Address = await DnsAddressCache.ResolveAsync(devices[i].Name, CancellationToken.None);
                    changed++;
                }
                catch (Exception ex) { AddEvent(devices[i].Name, "名称解析失败", ex.Message); }
            }
            MarkDirty();
            RefreshDeviceList();
            stateLabel.Text = "已解析 " + changed + "/" + devices.Count + " 台设备地址";
        }

        private void SetSelectedPaused(bool paused)
        {
            if (canvas.SelectedDevices.Count == 0) return;
            for (int i = 0; i < canvas.SelectedDevices.Count; i++) monitor.SetPaused(canvas.SelectedDevices[i], paused);
            RefreshDeviceList();
            canvas.Invalidate();
        }

        private async System.Threading.Tasks.Task CheckSelectedDevices()
        {
            List<DeviceNode> devices = new List<DeviceNode>(canvas.SelectedDevices);
            for (int i = 0; i < devices.Count; i++) await monitor.CheckDeviceAsync(devices[i]);
            RefreshVisibleRows();
        }

        private void CopySelectedAddresses()
        {
            List<string> addresses = new List<string>();
            for (int i = 0; i < canvas.SelectedDevices.Count; i++) addresses.Add(canvas.SelectedDevices[i].Address ?? "");
            if (addresses.Count > 0) Clipboard.SetText(string.Join(Environment.NewLine, addresses.ToArray()));
        }

        private void ShowAdvancedContextMenu(MapContextEventArgs e)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            if (e.Device != null)
            {
                DeviceNode device = e.Device;
                if (canvas.SelectedDevices.Count > 1)
                {
                    menu.Items.Add("已选择 " + canvas.SelectedDevices.Count + " 台设备", null, null).Enabled = false;
                    menu.Items.Add("立即检测选中设备", null, async delegate { await CheckSelectedDevices(); });
                    menu.Items.Add("暂停选中设备", null, delegate { SetSelectedPaused(true); });
                    menu.Items.Add("恢复选中设备", null, delegate { SetSelectedPaused(false); });
                    menu.Items.Add("批量修改类型...", null, delegate { BatchChangeDeviceType(); });
                    menu.Items.Add("复制全部地址", null, delegate { CopySelectedAddresses(); });
                    menu.Items.Add(CreateAlignmentMenu());
                    menu.Items.Add(new ToolStripSeparator());
                }
                else
                {
                    menu.Items.Add("设备属性...", null, delegate { EditDevice(device); });
                    menu.Items.Add("从此处添加连线", null, delegate { StartLinkFromDevice(device); });
                    menu.Items.Add("立即检测", null, async delegate { await monitor.CheckDeviceAsync(device); });
                    menu.Items.Add("TraceRoute", null, delegate { OpenTraceRoute(device); });
                    menu.Items.Add("历史统计", null, delegate { OpenHistory(); });
                    menu.Items.Add(device.IsPaused ? "恢复检测" : "暂停检测", null, delegate { monitor.SetPaused(device, !device.IsPaused); RefreshDeviceList(); canvas.Invalidate(); });
                }
                ToolStripMenuItem open = new ToolStripMenuItem("打开与外部命令");
                AddDeviceCommand(open, "Windows 共享", "Explorer", device);
                AddDeviceCommand(open, "HTTP 网页", "Http", device);
                AddDeviceCommand(open, "HTTPS 网页", "Https", device);
                AddDeviceCommand(open, "远程桌面 (RDP)", "Rdp", device);
                AddDeviceCommand(open, "SSH 终端", "Ssh", device);
                AddDeviceCommand(open, "持续 Ping", "ContinuousPing", device);
                if (settings.ExternalCommands.Count > 0) open.DropDownItems.Add(new ToolStripSeparator());
                for (int i = 0; i < settings.ExternalCommands.Count; i++)
                {
                    ExternalCommandSetting command = settings.ExternalCommands[i];
                    open.DropDownItems.Add(command.Name, null, delegate { RunDeviceCommand(command, device); });
                }
                open.DropDownItems.Add(new ToolStripSeparator());
                open.DropDownItems.Add("管理外部命令...", null, delegate { ManageExternalCommands(); });
                menu.Items.Add(open);
                menu.Items.Add("复制地址", null, delegate { try { ExternalCommandService.RunBuiltIn("CopyAddress", device); } catch { } });
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("删除选中对象", null, delegate { DeleteSelectedObjects(); });
            }
            else if (e.Label != null)
            {
                menu.Items.Add("标签属性...", null, delegate { EditLabel(e.Label); });
                menu.Items.Add("删除标签", null, delegate { DeleteSelectedObjects(); });
            }
            else if (e.Line != null)
            {
                MapLine line = e.Line;
                Point location = e.MapLocation;
                int node = e.NodeIndex;
                ToolStripMenuItem quickFormat = new ToolStripMenuItem("快速设置线条");
                ToolStripMenuItem colorMenu = new ToolStripMenuItem("线条颜色");
                string[] quickColors = { "蓝色", "绿色", "红色", "橙色", "紫色", "青色", "白色", "黑色" };
                Color[] quickColorValues = { Color.FromArgb(41,128,255), Color.Lime, Color.Firebrick, Color.Orange, Color.Purple, Color.Cyan, Color.White, Color.Black };
                for (int i = 0; i < quickColors.Length; i++)
                {
                    ToolStripMenuItem colorItem = new ToolStripMenuItem(quickColors[i], null, delegate { SaveUndo(); line.Color = quickColorValues[i]; line.UseCustomStyle = true; MarkDirty(); canvas.Invalidate(); }) { CheckOnClick = false };
                    colorItem.Checked = line.UseCustomStyle && line.Color == quickColorValues[i];
                    colorMenu.DropDownItems.Add(colorItem);
                }
                quickFormat.DropDownItems.Add(colorMenu);
                ToolStripMenuItem thicknessMenu = new ToolStripMenuItem("线条粗细");
                string[] thicknessOptions = { "细 (1px)", "中 (2px)", "粗 (3px)", "加粗 (5px)" };
                float[] thicknessValues = { 1f, 2f, 3f, 5f };
                for (int i = 0; i < thicknessOptions.Length; i++)
                {
                    ToolStripMenuItem thickItem = new ToolStripMenuItem(thicknessOptions[i], null, delegate { SaveUndo(); line.Thickness = thicknessValues[i]; line.UseCustomStyle = true; MarkDirty(); canvas.Invalidate(); }) { CheckOnClick = false };
                    thickItem.Checked = line.UseCustomStyle && Math.Abs(line.Thickness - thicknessValues[i]) < 0.01f;
                    thicknessMenu.DropDownItems.Add(thickItem);
                }
                quickFormat.DropDownItems.Add(thicknessMenu);
                menu.Items.Add(quickFormat);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("连线属性...", null, delegate { EditLine(line); });
                menu.Items.Add("在此添加节点", null, delegate { InsertLineNode(line, location); });
                if (node >= 0) menu.Items.Add("删除当前节点", null, delegate { DeleteLineNode(line, node); });
                menu.Items.Add("拉直连线", null, delegate { SaveUndo(); MapEditing.StraightenLines(currentMap, new List<MapLine> { line }); MarkDirty(); });
                menu.Items.Add("删除连线", null, delegate { DeleteSelectedObjects(); });
            }
            else
            {
                Point location = e.MapLocation;
                menu.Items.Add("添加设备", null, delegate { AddDevice(); });
                menu.Items.Add("在此添加标签", null, delegate { AddLabel(location); });
                menu.Items.Add("绘制自由折线", null, delegate { StartPolyline(); });
                menu.Items.Add("添加线条（设备连线）", null, delegate { lineButton.Checked = !lineButton.Checked; });
                menu.Items.Add("扫描网络并添加设备...", null, delegate { ScanNetwork(); });
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("全选地图对象", null, delegate { canvas.SelectAllObjects(); });
                if (canvas.HasSelection)
                {
                    menu.Items.Add(CreateAlignmentMenu());
                    menu.Items.Add("删除选中对象", null, delegate { DeleteSelectedObjects(); });
                }
                menu.Items.Add("适应窗口", null, delegate { canvas.FitToWindow(); });
                menu.Items.Add("自动网格布局", null, delegate { AutoLayout(); });
                menu.Items.Add("立即检测全部", null, async delegate { await CheckAll(); });
            }
            menu.Show(canvas, e.ClientLocation);
        }

        private void AddDeviceCommand(ToolStripMenuItem menu, string name, string action, DeviceNode device)
        {
            menu.DropDownItems.Add(name, null, delegate
            {
                try { ExternalCommandService.RunBuiltIn(action, device); }
                catch (Exception ex) { MessageBox.Show(this, "命令执行失败：" + ex.Message, "设备命令", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            });
        }

        private void RunDeviceCommand(ExternalCommandSetting command, DeviceNode device)
        {
            try { ExternalCommandService.Run(command, device); }
            catch (Exception ex) { MessageBox.Show(this, "外部命令执行失败：" + ex.Message, "外部命令", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void InsertLineNode(MapLine line, Point point)
        {
            SaveUndo();
            int segment = 0;
            float best = float.MaxValue;
            for (int i = 1; i < line.Nodes.Count; i++)
            {
                float distance = PointToSegmentDistance(point, line.Nodes[i - 1], line.Nodes[i]);
                if (distance < best) { best = distance; segment = i; }
            }
            line.Nodes.Insert(segment, point);
            MarkDirty();
        }

        private void DeleteLineNode(MapLine line, int index)
        {
            if (line.Nodes.Count <= 2 || index < 0 || index >= line.Nodes.Count)
            {
                MessageBox.Show(this, "连线至少保留两个端点。", "连线节点", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            SaveUndo();
            line.Nodes.RemoveAt(index);
            if (index == 0) line.FirstDeviceId = -1;
            if (index == line.Nodes.Count) line.SecondDeviceId = -1;
            MarkDirty();
        }

        private static float PointToSegmentDistance(Point point, Point start, Point end)
        {
            float dx = end.X - start.X;
            float dy = end.Y - start.Y;
            if (dx == 0 && dy == 0) return (float)Math.Sqrt((point.X - start.X) * (point.X - start.X) + (point.Y - start.Y) * (point.Y - start.Y));
            float t = ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / (dx * dx + dy * dy);
            t = Math.Max(0, Math.Min(1, t));
            float x = start.X + t * dx;
            float y = start.Y + t * dy;
            return (float)Math.Sqrt((point.X - x) * (point.X - x) + (point.Y - y) * (point.Y - y));
        }

        private void ScanNetwork()
        {
            using (NetworkScanForm form = new NetworkScanForm())
            {
                if (form.ShowDialog(this) != DialogResult.OK || form.SelectedResults.Count == 0) return;
                if (form.CreateNewMap)
                {
                    if (!ConfirmDiscardChanges()) return;
                    CreateNewMap();
                }
                SaveUndo();
                List<DeviceNode> added = new List<DeviceNode>();
                int skipped = 0;
                int columns = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(form.SelectedResults.Count)));
                int startY = 50;
                for (int i = 0; i < currentMap.Devices.Count; i++) startY = Math.Max(startY, currentMap.Devices[i].Location.Y + 100);
                for (int i = 0; i < form.SelectedResults.Count; i++)
                {
                    NetworkScanResult result = form.SelectedResults[i];
                    bool exists = false;
                    for (int j = 0; j < currentMap.Devices.Count; j++)
                        if (string.Equals(currentMap.Devices[j].Address, result.Address, StringComparison.OrdinalIgnoreCase)) { exists = true; break; }
                    if (exists) { skipped++; continue; }
                    DeviceNode device = new DeviceNode();
                    device.Id = currentMap.NextDeviceId();
                    device.Address = result.Address;
                    string name = form.UseDnsNames && !string.IsNullOrWhiteSpace(result.HostName) ? result.HostName : result.Address;
                    if (form.RemoveDnsSuffix && name.Contains(".")) name = name.Substring(0, name.IndexOf('.'));
                    device.Name = name;
                    device.Location = new Point(50 + (added.Count % columns) * 125, startY + (added.Count / columns) * 105);
                    int group = 4;
                    if (result.OpenPorts.Contains(80) || result.OpenPorts.Contains(443) || result.OpenPorts.Contains(8080)) group = 6;
                    if (result.OpenPorts.Contains(445) || result.OpenPorts.Contains(22) || result.OpenPorts.Contains(1433) || result.OpenPorts.Contains(3306)) group = 1;
                    MapEditing.SetDeviceType(device, group);
                    if (result.RoundTripMs >= 0) device.Method = MonitorMethod.Icmp;
                    else if (result.OpenPorts.Count > 0)
                    {
                        device.Method = MonitorMethod.Tcp;
                        device.Port = result.OpenPorts[0];
                    }
                    currentMap.Devices.Add(device);
                    added.Add(device);
                }
                canvas.SelectDevices(added);
                MarkDirty();
                RefreshDeviceList();
                if (added.Count > 0) canvas.FitToWindow();
                AddEvent("系统", "网段扫描添加设备", "新增 " + added.Count + " 台，跳过重复地址 " + skipped + " 台");
                MessageBox.Show(this, "已新增 " + added.Count + " 台设备" + (skipped > 0 ? "，跳过重复地址 " + skipped + " 台" : "") + "。", "网络扫描", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void FindDevicesOnMap()
        {
            string query = searchText.Text.Trim();
            if (query.Length == 0)
            {
                canvas.SelectDevices(currentMap.Devices);
                stateLabel.Text = "已选中全部 " + currentMap.Devices.Count + " 台设备";
                return;
            }
            List<DeviceNode> matches = new List<DeviceNode>();
            for (int i = 0; i < currentMap.Devices.Count; i++)
            {
                DeviceNode device = currentMap.Devices[i];
                string content = (device.Name ?? "") + "\n" + (device.Address ?? "") + "\n" + (device.Hint ?? "");
                if (content.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) matches.Add(device);
            }
            canvas.SelectDevices(matches);
            if (matches.Count > 0) canvas.EnsureDeviceVisible(matches[0]);
            stateLabel.Text = "地图中找到 " + matches.Count + " 台匹配设备";
        }

        private void ShowMapInfo()
        {
            using (MapInfoForm form = new MapInfoForm(currentMap, canvas.SelectedDevices))
            {
                if (form.ShowDialog(this) != DialogResult.OK || string.Equals(currentMap.Author ?? "", form.Author, StringComparison.Ordinal)) return;
                SaveUndo();
                currentMap.Author = form.Author;
                MarkDirty();
            }
        }

        private void PrintMap()
        {
            try { MapPrintService.Print(currentMap, canvas, this, settings); }
            catch (Exception ex) { MessageBox.Show(this, "打印失败：" + ex.Message, "地图打印", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void PreviewMap()
        {
            try { MapPrintService.Preview(currentMap, canvas, this, settings); }
            catch (Exception ex) { MessageBox.Show(this, "打印预览失败：" + ex.Message, "地图打印", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void SetupMapPage()
        {
            try { MapPrintService.PageSetup(currentMap, canvas, this, settings); }
            catch (Exception ex) { MessageBox.Show(this, "页面设置失败：" + ex.Message, "地图打印", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void ManageExternalCommands()
        {
            using (ExternalCommandsForm form = new ExternalCommandsForm(settings.ExternalCommands))
            {
                if (form.ShowDialog(this) != DialogResult.OK) return;
                try { settings.Save(); }
                catch (Exception ex) { MessageBox.Show(this, "外部命令保存失败：" + ex.Message, "外部命令", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            }
        }

        private void ConfigureEventCommand()
        {
            using (NotificationCommandForm form = new NotificationCommandForm(settings))
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    try { settings.Save(); PurgeOldEvents(); }
                    catch (Exception ex) { MessageBox.Show(this, "设置保存失败：" + ex.Message, "事件命令", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                }
        }

        private void ClearDnsCache()
        {
            int count = DnsAddressCache.Clear();
            stateLabel.Text = "DNS 缓存已清除（" + count + " 项）";
            AddEvent("系统", "清除 DNS 缓存", count + " 项");
        }

        private void RegisterMapOpened(string path, string previousPath)
        {
            if (!string.IsNullOrWhiteSpace(previousPath) && !string.Equals(Path.GetFullPath(previousPath), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) previousMapPath = previousPath;
            if (previousMapMenu != null) previousMapMenu.Enabled = !string.IsNullOrWhiteSpace(previousMapPath) && File.Exists(previousMapPath);
            AddRecentMap(path);
        }

        private void RegisterMapSaved(string path)
        {
            AddRecentMap(path);
        }

        private void AddRecentMap(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string full = Path.GetFullPath(path);
            settings.RecentMaps.RemoveAll(delegate(string item) { return string.Equals(item, full, StringComparison.OrdinalIgnoreCase); });
            settings.RecentMaps.Insert(0, full);
            while (settings.RecentMaps.Count > 8) settings.RecentMaps.RemoveAt(settings.RecentMaps.Count - 1);
            RebuildRecentMapsMenu();
            try { settings.Save(); } catch { }
        }

        private void RebuildRecentMapsMenu()
        {
            if (recentMapsMenu == null) return;
            recentMapsMenu.DropDownItems.Clear();
            for (int i = 0; i < settings.RecentMaps.Count; i++)
            {
                string path = settings.RecentMaps[i];
                ToolStripMenuItem item = new ToolStripMenuItem((i + 1) + "  " + path, null, delegate { OpenRecentMap(path); });
                item.ToolTipText = path;
                recentMapsMenu.DropDownItems.Add(item);
            }
            if (settings.RecentMaps.Count == 0) recentMapsMenu.DropDownItems.Add("（暂无）").Enabled = false;
        }

        private void OpenRecentMap(string path)
        {
            if (!File.Exists(path))
            {
                MessageBox.Show(this, "地图文件不存在：\r\n" + path, "最近地图", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                settings.RecentMaps.Remove(path);
                RebuildRecentMapsMenu();
                return;
            }
            if (ConfirmDiscardChanges()) LoadMap(path);
        }

        private void OpenPreviousMap()
        {
            if (!string.IsNullOrWhiteSpace(previousMapPath) && File.Exists(previousMapPath)) OpenRecentMap(previousMapPath);
        }

        private void MapDragEnter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
        }

        private void MapDragDrop(object sender, DragEventArgs e)
        {
            string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files == null || files.Length == 0 || !ConfirmDiscardChanges()) return;
            string path = files[0];
            if (!Path.HasExtension(path)) path += ".map";
            if (File.Exists(path)) LoadMap(path);
            else MessageBox.Show(this, "拖入的文件不是可读取的 MAP 地图。", "打开地图", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void AdvancedMainKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.P)
            {
                PrintMap();
                e.Handled = true;
                return;
            }
            if (e.Control && e.KeyCode == Keys.F)
            {
                searchText.Focus();
                searchText.SelectAll();
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Back && !(ActiveControl is TextBox) && !(ActiveControl is ComboBox))
            {
                OpenPreviousMap();
                e.Handled = true;
            }
        }

        private static void PurgeOldEvents()
        {
            try
            {
                string path = AppSettings.EventLogPath;
                if (!File.Exists(path)) return;
                AppSettings settings = AppSettings.Load();
                DateTime cutoff = DateTime.Now.AddDays(-Math.Max(1, settings.EventRetentionDays));
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                List<string> kept = new List<string>();
                for (int i = 0; i < lines.Length; i++)
                {
                    DateTime time;
                    string[] parts = lines[i].Split('\t');
                    if (parts.Length == 0 || !DateTime.TryParse(parts[0], out time) || time >= cutoff) kept.Add(lines[i]);
                }
                File.WriteAllLines(path, kept.ToArray(), Encoding.UTF8);
            }
            catch { }
        }
    }

    public sealed class NotificationCommandForm : Form
    {
        private readonly AppSettings settings;
        private readonly CheckBox enabled = new CheckBox();
        private readonly TextBox application = new TextBox();
        private readonly TextBox arguments = new TextBox();
        private readonly NumericUpDown retention = new NumericUpDown();

        public NotificationCommandForm(AppSettings settings)
        {
            this.settings = settings;
            Text = "事件命令与日志保留";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(590, 265);
            Font = new Font("Microsoft YaHei UI", 9f);
            enabled.Text = "设备在线/离线状态变化后执行外部命令";
            enabled.Checked = settings.EventCommandEnabled;
            enabled.SetBounds(18, 18, 500, 28);
            application.SetBounds(110, 64, 365, 28);
            application.Text = settings.EventCommandApplication;
            arguments.SetBounds(110, 108, 455, 28);
            arguments.Text = settings.EventCommandArguments;
            retention.SetBounds(110, 154, 80, 28);
            retention.Minimum = 1;
            retention.Maximum = 3650;
            retention.Value = Math.Max(1, Math.Min(3650, settings.EventRetentionDays));
            Button browse = new Button { Text = "浏览...", Bounds = new Rectangle(488, 63, 77, 29) };
            browse.Click += delegate
            {
                using (OpenFileDialog dialog = new OpenFileDialog { Filter = "程序 (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|所有文件|*.*" })
                    if (dialog.ShowDialog(this) == DialogResult.OK) application.Text = dialog.FileName;
            };
            Button ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Bounds = new Rectangle(370, 208, 90, 32) };
            Button cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Bounds = new Rectangle(475, 208, 90, 32) };
            Controls.Add(enabled);
            Controls.Add(new Label { Text = "程序", AutoSize = true, Location = new Point(18, 69) });
            Controls.Add(application);
            Controls.Add(browse);
            Controls.Add(new Label { Text = "参数", AutoSize = true, Location = new Point(18, 113) });
            Controls.Add(arguments);
            Controls.Add(new Label { Text = "日志保留天数", AutoSize = true, Location = new Point(18, 159) });
            Controls.Add(retention);
            Controls.Add(new Label { Text = "支持 %Name %Address %IP %State %Status %Time", AutoSize = true, Location = new Point(205, 159) });
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            FormClosing += delegate
            {
                if (DialogResult != DialogResult.OK) return;
                settings.EventCommandEnabled = enabled.Checked;
                settings.EventCommandApplication = application.Text.Trim();
                settings.EventCommandArguments = arguments.Text;
                settings.EventRetentionDays = (int)retention.Value;
            };
        }
    }
}

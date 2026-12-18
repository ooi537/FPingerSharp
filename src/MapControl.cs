using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed class DeviceEventArgs : EventArgs
    {
        public DeviceNode Device { get; set; }
    }

    public sealed class MapContextEventArgs : EventArgs
    {
        public DeviceNode Device { get; set; }
        public MapLabel Label { get; set; }
        public MapLine Line { get; set; }
        public int NodeIndex { get; set; }
        public Point ClientLocation { get; set; }
        public Point MapLocation { get; set; }
    }

    public sealed class LineCreationEventArgs : EventArgs
    {
        public DeviceNode First { get; set; }
        public DeviceNode Second { get; set; }
    }

    public sealed class LabelEventArgs : EventArgs
    {
        public MapLabel Label { get; set; }
        public Point MapLocation { get; set; }
    }

    public sealed class MapLineEventArgs : EventArgs
    {
        public MapLine Line { get; set; }
    }

    public sealed class PolylineEventArgs : EventArgs
    {
        public List<Point> Nodes { get; set; }
    }

    public class MapControl : Control
    {
        private NetworkMap map;
        private float zoom = 1f;
        private PointF pan = new PointF(24, 24);
        private readonly Dictionary<string, Image> imageCache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private readonly ToolTip toolTip = new ToolTip();
        private readonly List<DeviceNode> selectedDevices = new List<DeviceNode>();
        private readonly List<MapLabel> selectedLabels = new List<MapLabel>();
        private readonly List<MapLine> selectedLines = new List<MapLine>();
        private DeviceNode linkStart;
        private Point mouseCurrent;
        private bool objectDragging;
        private bool objectDragChanged;
        private DeviceNode dragDevice;
        private Point mouseDownClient;
        private readonly Dictionary<DeviceNode, Point> dragDeviceStarts = new Dictionary<DeviceNode, Point>();
        private readonly Dictionary<MapLabel, Point> dragLabelStarts = new Dictionary<MapLabel, Point>();
        private bool nodeDragging;
        private MapLine nodeLine;
        private int nodeIndex = -1;
        private bool panning;
        private Point lastPanMouse;
        private bool rectangleSelecting;
        private Rectangle selectionRectangle;
        private readonly List<DeviceNode> rectangleBaseDevices = new List<DeviceNode>();
        private readonly List<MapLabel> rectangleBaseLabels = new List<MapLabel>();
        private readonly List<MapLine> rectangleBaseLines = new List<MapLine>();
        private bool polylineMode;
        private readonly List<Point> pendingPolyline = new List<Point>();
        private bool rightMouseDown;
        private string lastToolTip = "";

        public MapControl()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Color.Teal;
            UseModernIcons = true;
            ShowHints = true;
            SelectedNodeIndex = -1;
        }

        public NetworkMap Map
        {
            get { return map; }
            set
            {
                map = value;
                ClearImageCache();
                ClearSelection(false);
                linkStart = null;
                pendingPolyline.Clear();
                polylineMode = false;
                pan = new PointF(24, 24);
                zoom = 1f;
                if (map != null)
                {
                    BindLegacyLines();
                    MapEditing.SynchronizeLines(map);
                }
                Invalidate();
            }
        }

        public bool LinkMode { get; set; }
        public bool EditMode { get; set; }
        public bool UseModernIcons { get; set; }
        public bool ShowHints { get; set; }
        public int SelectedNodeIndex { get; private set; }

        public void StartLinkFromDevice(DeviceNode device)
        {
            linkStart = device;
            LinkMode = true;
            PolylineMode = false;
            Invalidate();
        }
        public List<DeviceNode> SelectedDevices { get { return selectedDevices; } }
        public List<MapLabel> SelectedLabels { get { return selectedLabels; } }
        public List<MapLine> SelectedLines { get { return selectedLines; } }
        public DeviceNode SelectedDevice
        {
            get { return selectedDevices.Count > 0 ? selectedDevices[0] : null; }
            set { SetSingleSelection(value, null, null); }
        }
        public MapLabel SelectedLabel { get { return selectedLabels.Count > 0 ? selectedLabels[0] : null; } }
        public MapLine SelectedLine { get { return selectedLines.Count > 0 ? selectedLines[0] : null; } }
        public bool HasSelection { get { return selectedDevices.Count + selectedLabels.Count + selectedLines.Count > 0; } }
        public float Zoom
        {
            get { return zoom; }
            set
            {
                Point center = Width > 0 && Height > 0 ? ToMapPoint(new Point(Width / 2, Height / 2)) : Point.Empty;
                zoom = Math.Max(0.25f, Math.Min(4f, value));
                if (Width > 0 && Height > 0) pan = new PointF(Width / 2f - center.X * zoom, Height / 2f - center.Y * zoom);
                Invalidate();
            }
        }
        public Point MapCenter { get { return ToMapPoint(new Point(Width / 2, Height / 2)); } }
        public bool PolylineMode
        {
            get { return polylineMode; }
            set
            {
                polylineMode = value;
                if (!value) pendingPolyline.Clear();
                linkStart = null;
                LinkMode = false;
                Cursor = value ? Cursors.Cross : Cursors.Default;
                Invalidate();
            }
        }

        public event EventHandler<DeviceEventArgs> DeviceDoubleClicked;
        public event EventHandler<DeviceEventArgs> DeviceDragStarted;
        public event EventHandler<DeviceEventArgs> DeviceMoved;
        public event EventHandler<MapContextEventArgs> ContextRequested;
        public event EventHandler<LineCreationEventArgs> LineCreationRequested;
        public event EventHandler<LabelEventArgs> LabelDoubleClicked;
        public event EventHandler<MapLineEventArgs> LineDoubleClicked;
        public event EventHandler<PolylineEventArgs> PolylineCreated;
        public event EventHandler SelectionChanged;
        public event EventHandler DeleteRequested;
        public event EventHandler ClipboardPasted;

        public static class MapClipboard
        {
            public static List<DeviceNode> Devices = new List<DeviceNode>();
            public static List<MapLabel> Labels = new List<MapLabel>();
            public static List<MapLine> Lines = new List<MapLine>();
            public static bool HasData { get { return Devices.Count + Labels.Count + Lines.Count > 0; } }
            public static void Clear() { Devices.Clear(); Labels.Clear(); Lines.Clear(); }
        }

        public Point ToMapPoint(Point clientPoint)
        {
            return new Point((int)Math.Round((clientPoint.X - pan.X) / zoom), (int)Math.Round((clientPoint.Y - pan.Y) / zoom));
        }

        public Point MapToClient(Point mapPoint)
        {
            return new Point((int)Math.Round(mapPoint.X * zoom + pan.X), (int)Math.Round(mapPoint.Y * zoom + pan.Y));
        }

        public void SelectAllObjects()
        {
            selectedDevices.Clear();
            selectedLabels.Clear();
            selectedLines.Clear();
            if (map != null)
            {
                selectedDevices.AddRange(map.Devices);
                selectedLabels.AddRange(map.Labels);
                selectedLines.AddRange(map.Lines);
            }
            SelectedNodeIndex = -1;
            NotifySelectionChanged();
        }

        public void SelectLabel(MapLabel label)
        {
            SetSingleSelection(null, label, null);
        }

        public void SelectLine(MapLine line)
        {
            SetSingleSelection(null, null, line);
        }

        public void SelectDevices(IEnumerable<DeviceNode> devices)
        {
            selectedDevices.Clear();
            selectedLabels.Clear();
            selectedLines.Clear();
            if (devices != null)
            {
                foreach (DeviceNode device in devices)
                    if (device != null && map != null && map.Devices.Contains(device) && !selectedDevices.Contains(device)) selectedDevices.Add(device);
            }
            SelectedNodeIndex = -1;
            NotifySelectionChanged();
        }

        public void ClearSelection()
        {
            ClearSelection(true);
        }

        private void ClearSelection(bool notify)
        {
            selectedDevices.Clear();
            selectedLabels.Clear();
            selectedLines.Clear();
            SelectedNodeIndex = -1;
            if (notify) NotifySelectionChanged();
        }

        private void SetSingleSelection(DeviceNode device, MapLabel label, MapLine line)
        {
            selectedDevices.Clear();
            selectedLabels.Clear();
            selectedLines.Clear();
            if (device != null) selectedDevices.Add(device);
            if (label != null) selectedLabels.Add(label);
            if (line != null) selectedLines.Add(line);
            SelectedNodeIndex = -1;
            NotifySelectionChanged();
        }

        private void NotifySelectionChanged()
        {
            Invalidate();
            EventHandler handler = SelectionChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void EnsureDeviceVisible(DeviceNode device)
        {
            if (device == null) return;
            Point center = MapToClient(device.Center);
            if (center.X >= 30 && center.Y >= 30 && center.X <= Width - 30 && center.Y <= Height - 30) return;
            pan = new PointF(Width / 2f - device.Center.X * zoom, Height / 2f - device.Center.Y * zoom);
            Invalidate();
        }

        public void FitToWindow()
        {
            Rectangle bounds = GetContentBounds();
            if (bounds.Width <= 0 || bounds.Height <= 0 || Width < 40 || Height < 40) return;
            float zx = (Width - 70f) / bounds.Width;
            float zy = (Height - 70f) / bounds.Height;
            zoom = Math.Max(0.25f, Math.Min(2.5f, Math.Min(zx, zy)));
            pan = new PointF((Width - bounds.Width * zoom) / 2f - bounds.X * zoom, (Height - bounds.Height * zoom) / 2f - bounds.Y * zoom);
            Invalidate();
        }

        private Rectangle GetContentBounds()
        {
            if (map == null) return Rectangle.Empty;
            Rectangle result = Rectangle.Empty;
            for (int i = 0; i < map.Devices.Count; i++)
            {
                Rectangle r = map.Devices[i].Bounds;
                result = result.IsEmpty ? r : Rectangle.Union(result, r);
            }
            for (int i = 0; i < map.Labels.Count; i++)
            {
                Rectangle r = GetLabelBounds(map.Labels[i]);
                result = result.IsEmpty ? r : Rectangle.Union(result, r);
            }
            for (int i = 0; i < map.Lines.Count; i++)
                for (int j = 0; j < map.Lines[i].Nodes.Count; j++)
                {
                    Rectangle r = new Rectangle(map.Lines[i].Nodes[j].X - 2, map.Lines[i].Nodes[j].Y - 2, 4, 4);
                    result = result.IsEmpty ? r : Rectangle.Union(result, r);
                }
            return result;
        }

        public void AutoLayoutGrid()
        {
            if (map == null || map.Devices.Count == 0) return;
            int columns = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(map.Devices.Count)));
            int spacingX = 125;
            int spacingY = 105;
            for (int i = 0; i < map.Devices.Count; i++)
                map.Devices[i].Location = new Point(45 + (i % columns) * spacingX, 45 + (i / columns) * spacingY);
            MapEditing.SynchronizeLines(map);
            FitToWindow();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            DrawContent(e.Graphics);
            if (rectangleSelecting)
            {
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(35, 41, 128, 255))) e.Graphics.FillRectangle(brush, selectionRectangle);
                using (Pen pen = new Pen(Color.FromArgb(41, 128, 255), 1f))
                {
                    pen.DashStyle = DashStyle.Dash;
                    e.Graphics.DrawRectangle(pen, selectionRectangle);
                }
            }
        }

        public Bitmap RenderToBitmap()
        {
            Rectangle content = GetContentBounds();
            if (content.IsEmpty) content = new Rectangle(0, 0, 800, 600);
            content.Inflate(35, 35);
            Bitmap bitmap = new Bitmap(Math.Max(100, content.Width), Math.Max(100, content.Height));
            float previousZoom = zoom;
            PointF previousPan = pan;
            zoom = 1f;
            pan = PointF.Empty;
            try
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.TranslateTransform(-content.X, -content.Y);
                    DrawContent(graphics);
                }
            }
            finally
            {
                zoom = previousZoom;
                pan = previousPan;
            }
            return bitmap;
        }

        private void DrawContent(Graphics graphics)
        {
            if (map == null)
            {
                graphics.Clear(Color.FromArgb(20, 27, 45));
                return;
            }
            graphics.Clear(map.BackgroundColor);
            Image background = LoadImage(map.BackgroundImagePath);
            if (background != null)
            {
                using (Matrix transform = graphics.Transform.Clone())
                {
                    graphics.TranslateTransform(pan.X, pan.Y);
                    graphics.ScaleTransform(zoom, zoom);
                    using (TextureBrush brush = new TextureBrush(background))
                    {
                        brush.WrapMode = WrapMode.Tile;
                        graphics.FillRectangle(brush, new Rectangle(-5000, -5000, 12000, 12000));
                    }
                    graphics.Transform = transform;
                }
            }
            graphics.TranslateTransform(pan.X, pan.Y);
            graphics.ScaleTransform(zoom, zoom);
            for (int i = 0; i < map.Labels.Count; i++) DrawLabel(graphics, map.Labels[i]);
            for (int i = 0; i < map.Lines.Count; i++) DrawLine(graphics, map.Lines[i]);
            DrawPendingLines(graphics);
            for (int i = 0; i < map.Devices.Count; i++) DrawDevice(graphics, map.Devices[i]);
        }

        private void DrawPendingLines(Graphics graphics)
        {
            if (linkStart != null)
            {
                using (Pen pen = new Pen(Color.FromArgb(41, 128, 255), 2f))
                {
                    pen.DashStyle = DashStyle.Dash;
                    graphics.DrawLine(pen, linkStart.Center, mouseCurrent);
                }
            }
            if (pendingPolyline.Count > 0)
            {
                using (Pen pen = new Pen(Color.FromArgb(41, 128, 255), 2f))
                {
                    pen.DashStyle = DashStyle.Dash;
                    for (int i = 1; i < pendingPolyline.Count; i++) graphics.DrawLine(pen, pendingPolyline[i - 1], pendingPolyline[i]);
                    graphics.DrawLine(pen, pendingPolyline[pendingPolyline.Count - 1], mouseCurrent);
                }
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(41, 128, 255)))
                    for (int i = 0; i < pendingPolyline.Count; i++) graphics.FillRectangle(brush, pendingPolyline[i].X - 3, pendingPolyline[i].Y - 3, 6, 6);
            }
        }

        private void DrawLine(Graphics graphics, MapLine line)
        {
            if (line.Nodes.Count < 2) return;
            Color color = line.Color;
            float thickness = 2f;
            DashStyle style = DashStyle.Solid;
            if (line.UseCustomStyle)
            {
                thickness = Math.Max(0.5f, line.Thickness);
                style = line.Style;
            }
            else
            {
                color = Color.FromArgb(71, 103, 137);
            }
            if (selectedLines.Contains(line))
            {
                using (Pen selectedPen = new Pen(Color.FromArgb(105, 41, 128, 255), thickness + 6f)) DrawSegments(graphics, line, selectedPen);
            }
            if (line.UseCustomStyle && line.BorderThickness > 0 && line.BorderColor.A > 0)
            {
                using (Pen border = new Pen(line.BorderColor, thickness + line.BorderThickness * 2f))
                {
                    border.DashStyle = style;
                    DrawSegments(graphics, line, border);
                }
            }
            using (Pen pen = new Pen(color, thickness))
            {
                pen.DashStyle = style;
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                DrawSegments(graphics, line, pen);
            }
            if (selectedLines.Contains(line))
            {
                for (int i = 0; i < line.Nodes.Count; i++)
                {
                    Color fill = i == SelectedNodeIndex ? Color.Gold : Color.White;
                    using (SolidBrush brush = new SolidBrush(fill)) graphics.FillRectangle(brush, line.Nodes[i].X - 4, line.Nodes[i].Y - 4, 8, 8);
                    using (Pen pen = new Pen(Color.FromArgb(41, 128, 255), 1f)) graphics.DrawRectangle(pen, line.Nodes[i].X - 4, line.Nodes[i].Y - 4, 8, 8);
                }
            }
        }

        private static void DrawSegments(Graphics graphics, MapLine line, Pen pen)
        {
            for (int i = 1; i < line.Nodes.Count; i++) graphics.DrawLine(pen, line.Nodes[i - 1], line.Nodes[i]);
        }

        private void DrawDevice(Graphics graphics, DeviceNode device)
        {
            string imagePath = device.State == DeviceState.Online ? device.OnImage : device.OffImage;
            Image image = null;
            if (UseModernIcons)
                image = LoadImage(ModernIcons.GetPath(map, device));
            if (image == null) image = LoadImage(imagePath);
            Rectangle bounds = device.Bounds;
            if (image != null)
            {
                ColorMatrix disabled = device.State == DeviceState.Offline ? CreateOfflineMatrix() : null;
                if (disabled != null)
                {
                    using (ImageAttributes attributes = new ImageAttributes())
                    {
                        attributes.SetColorMatrix(disabled);
                        graphics.DrawImage(image, bounds, 0, 0, image.Width, image.Height, GraphicsUnit.Pixel, attributes);
                    }
                }
                else graphics.DrawImage(image, bounds);
            }
            else
            {
                using (SolidBrush brush = new SolidBrush(device.State == DeviceState.Online ? Color.LimeGreen : device.State == DeviceState.Offline ? Color.Firebrick : Color.Gray)) graphics.FillRectangle(brush, bounds);
            }
            if (device.IsPaused)
            {
                using (Pen pen = new Pen(Color.Gold, 2f)) graphics.DrawRectangle(pen, bounds);
            }
            if (device.AdditionalAddresses != null && device.AdditionalAddresses.Count > 0)
            {
                int count = device.AdditionalAddresses.Count;
                float radius = 5f;
                float spacing = 14f;
                float startX = device.Center.X - (count - 1) * spacing / 2f;
                float startY = bounds.Top - radius * 2 - 2;
                for (int i = 0; i < count; i++)
                {
                    float cx = startX + i * spacing;
                    float cy = startY;
                    using (SolidBrush brush = new SolidBrush(Color.FromArgb(180, 41, 128, 255)))
                        graphics.FillEllipse(brush, cx - radius, cy - radius, radius * 2, radius * 2);
                    using (Pen pen = new Pen(Color.White, 1f))
                        graphics.DrawEllipse(pen, cx - radius, cy - radius, radius * 2, radius * 2);
                }
            }
            if (selectedDevices.Contains(device) || linkStart == device)
            {
                using (Pen pen = new Pen(Color.FromArgb(41, 128, 255), 2f))
                {
                    pen.DashStyle = DashStyle.Dash;
                    Rectangle selected = bounds;
                    selected.Inflate(4, 4);
                    graphics.DrawRectangle(pen, selected);
                }
            }
            string name = device.Name ?? "";
            using (Font font = new Font("Microsoft YaHei UI", 9f))
            {
                SizeF size = graphics.MeasureString(name, font);
                RectangleF textBounds = new RectangleF(device.Center.X - size.Width / 2f, bounds.Bottom + 4, size.Width + 4, size.Height + 2);
                Color textBackground = Color.FromArgb(205, 255, 255, 255);
                using (SolidBrush brush = new SolidBrush(textBackground)) graphics.FillRectangle(brush, textBounds);
                using (SolidBrush brush = new SolidBrush(Color.FromArgb(30, 41, 59))) graphics.DrawString(name, font, brush, textBounds.X + 2, textBounds.Y + 1);
            }
        }

        private void DrawLabel(Graphics graphics, MapLabel label)
        {
            if (string.IsNullOrEmpty(label.Text) && !selectedLabels.Contains(label)) return;
            Rectangle bounds = GetLabelBounds(label);
            if (label.BackColor.A > 0)
            {
                Color background = label.BackColor;
                if (background.A > 0)
                    using (SolidBrush brush = new SolidBrush(background)) graphics.FillRectangle(brush, bounds);
            }
            if (label.ShowBorder && label.BorderColor.A > 0)
                using (Pen pen = new Pen(label.BorderColor, Math.Max(1, label.BorderThickness))) graphics.DrawRectangle(pen, bounds);
            if (selectedLabels.Contains(label))
            {
                using (Pen pen = new Pen(Color.FromArgb(41, 128, 255), 2f))
                {
                    pen.DashStyle = DashStyle.Dash;
                    Rectangle selected = bounds;
                    selected.Inflate(3, 3);
                    graphics.DrawRectangle(pen, selected);
                }
            }
            using (Font font = CreateLabelFont(label))
            using (StringFormat format = CreateLabelFormat(label.TextAlignment))
            using (SolidBrush brush = new SolidBrush(label.ForeColor))
            {
                RectangleF text = new RectangleF(bounds.X + 5, bounds.Y + 4, Math.Max(1, bounds.Width - 10), Math.Max(1, bounds.Height - 8));
                graphics.DrawString(label.Text ?? "", font, brush, text, format);
            }
        }

        private static Font CreateLabelFont(MapLabel label)
        {
            return new Font(label.FontName ?? "Microsoft Sans Serif", Math.Max(4f, label.FontSize), label.Bold ? FontStyle.Bold : FontStyle.Regular);
        }

        private static StringFormat CreateLabelFormat(ContentAlignment alignment)
        {
            StringFormat format = new StringFormat();
            string value = alignment.ToString();
            format.Alignment = value.StartsWith("Top") || value.StartsWith("Middle") || value.StartsWith("Bottom")
                ? (value.EndsWith("Center") ? StringAlignment.Center : value.EndsWith("Right") ? StringAlignment.Far : StringAlignment.Near)
                : StringAlignment.Near;
            format.LineAlignment = value.StartsWith("Middle") ? StringAlignment.Center : value.StartsWith("Bottom") ? StringAlignment.Far : StringAlignment.Near;
            format.Trimming = StringTrimming.EllipsisCharacter;
            return format;
        }

        private static Rectangle GetLabelBounds(MapLabel label)
        {
            Size size = label.Size;
            if (label.AutoSize)
            {
                using (Font font = CreateLabelFont(label))
                {
                    Size measured = TextRenderer.MeasureText(string.IsNullOrEmpty(label.Text) ? " " : label.Text, font, new Size(1000, 1000), TextFormatFlags.WordBreak | TextFormatFlags.ExternalLeading);
                    size = new Size(Math.Max(24, measured.Width + 12), Math.Max(20, measured.Height + 10));
                }
            }
            return new Rectangle(label.Location, new Size(Math.Max(10, size.Width), Math.Max(10, size.Height)));
        }

        private static ColorMatrix CreateOfflineMatrix()
        {
            float gray = 0.35f;
            return new ColorMatrix(new float[][]
            {
                new float[] { gray, gray, gray, 0, 0 },
                new float[] { gray, gray, gray, 0, 0 },
                new float[] { gray, gray, gray, 0, 0 },
                new float[] { 0, 0, 0, 0.72f, 0 },
                new float[] { 0, 0, 0, 0, 1 }
            });
        }

        private Image LoadImage(string resourcePath)
        {
            if (map == null || string.IsNullOrWhiteSpace(resourcePath)) return null;
            string path = LegacyMap.ResolveResourcePath(map, resourcePath);
            if (!File.Exists(path)) return null;
            Image cached;
            if (imageCache.TryGetValue(path, out cached)) return cached;
            try
            {
                using (Image source = Image.FromFile(path))
                {
                    cached = new Bitmap(source);
                    imageCache[path] = cached;
                    return cached;
                }
            }
            catch { return null; }
        }

        private void ClearImageCache()
        {
            foreach (Image image in imageCache.Values) image.Dispose();
            imageCache.Clear();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (map == null) return;
            mouseDownClient = e.Location;
            mouseCurrent = ToMapPoint(e.Location);
            if (e.Button == MouseButtons.Right && polylineMode)
            {
                FinishPolyline();
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                rightMouseDown = true;
                SelectForContext(e.Location);
                return;
            }
            if (e.Button == MouseButtons.Middle)
            {
                panning = true;
                lastPanMouse = e.Location;
                Cursor = Cursors.SizeAll;
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (polylineMode)
            {
                Point point = ToMapPoint(e.Location);
                if (Control.ModifierKeys == Keys.Control) point = SnapPoint(point);
                pendingPolyline.Add(point);
                Invalidate();
                return;
            }
            if (LinkMode)
            {
                DeviceNode target = HitDevice(ToMapPoint(e.Location));
                if (target == null) linkStart = null;
                else if (linkStart == null) linkStart = target;
                else if (linkStart != target)
                {
                    EventHandler<LineCreationEventArgs> handler = LineCreationRequested;
                    if (handler != null) handler(this, new LineCreationEventArgs { First = linkStart, Second = target });
                    linkStart = null;
                }
                Invalidate();
                return;
            }
            Point mapPoint = ToMapPoint(e.Location);
            DeviceNode device = HitDevice(mapPoint);
            if (device != null)
            {
                if (Control.ModifierKeys == Keys.Shift)
                {
                    ToggleSelection(device, null, null);
                    return;
                }
                if (!selectedDevices.Contains(device)) SetSingleSelection(device, null, null);
                BeginObjectDrag(e.Location, device);
                return;
            }
            int hitNode;
            MapLine hitNodeLine = HitSelectedLineNode(mapPoint, out hitNode);
            if (hitNodeLine != null)
            {
                nodeDragging = true;
                objectDragChanged = false;
                nodeLine = hitNodeLine;
                nodeIndex = hitNode;
                SelectedNodeIndex = hitNode;
                EventHandler<DeviceEventArgs> started = DeviceDragStarted;
                if (started != null) started(this, new DeviceEventArgs { Device = null });
                Invalidate();
                return;
            }
            MapLine line = HitLine(mapPoint);
            if (line != null)
            {
                if (Control.ModifierKeys == Keys.Shift) ToggleSelection(null, null, line);
                else if (!selectedLines.Contains(line)) SetSingleSelection(null, null, line);
                SelectedNodeIndex = -1;
                Invalidate();
                return;
            }
            MapLabel label = HitLabel(mapPoint);
            if (label != null)
            {
                if (Control.ModifierKeys == Keys.Shift)
                {
                    ToggleSelection(null, label, null);
                    return;
                }
                if (!selectedLabels.Contains(label)) SetSingleSelection(null, label, null);
                BeginObjectDrag(e.Location, null);
                return;
            }
            if (Control.ModifierKeys == Keys.Control)
            {
                panning = true;
                lastPanMouse = e.Location;
                Cursor = Cursors.SizeAll;
                return;
            }
            BeginRectangleSelection(e.Location);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (map == null) return;
            mouseCurrent = ToMapPoint(e.Location);
            if (panning)
            {
                pan = new PointF(pan.X + e.X - lastPanMouse.X, pan.Y + e.Y - lastPanMouse.Y);
                lastPanMouse = e.Location;
                Invalidate();
                return;
            }
            if (objectDragging)
            {
                UpdateObjectDrag(e.Location);
                return;
            }
            if (nodeDragging && nodeLine != null && nodeIndex >= 0 && nodeIndex < nodeLine.Nodes.Count)
            {
                Point point = ToMapPoint(e.Location);
                if (Control.ModifierKeys == Keys.Control) point = SnapPoint(point);
                nodeLine.Nodes[nodeIndex] = new Point(Math.Max(0, point.X), Math.Max(0, point.Y));
                if (nodeIndex == 0) nodeLine.FirstDeviceId = -1;
                if (nodeIndex == nodeLine.Nodes.Count - 1) nodeLine.SecondDeviceId = -1;
                objectDragChanged = true;
                Invalidate();
                return;
            }
            if (rectangleSelecting)
            {
                UpdateRectangleSelection(e.Location);
                return;
            }
            if (linkStart != null || pendingPolyline.Count > 0) Invalidate();
            UpdateToolTip(e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right && rightMouseDown)
            {
                rightMouseDown = false;
                if (!polylineMode && map != null)
                {
                    MapContextEventArgs args = BuildContextArgs(e.Location);
                    EventHandler<MapContextEventArgs> handler = ContextRequested;
                    if (handler != null) handler(this, args);
                }
                return;
            }
            if (e.Button == MouseButtons.Middle && panning)
            {
                panning = false;
                Cursor = polylineMode ? Cursors.Cross : Cursors.Default;
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            if (panning)
            {
                panning = false;
                Cursor = polylineMode ? Cursors.Cross : Cursors.Default;
            }
            if (objectDragging)
            {
                objectDragging = false;
                if (objectDragChanged)
                {
                    EventHandler<DeviceEventArgs> handler = DeviceMoved;
                    if (handler != null) handler(this, new DeviceEventArgs { Device = dragDevice });
                }
                dragDevice = null;
                dragDeviceStarts.Clear();
                dragLabelStarts.Clear();
            }
            if (nodeDragging)
            {
                nodeDragging = false;
                if (objectDragChanged)
                {
                    EventHandler<DeviceEventArgs> handler = DeviceMoved;
                    if (handler != null) handler(this, new DeviceEventArgs { Device = null });
                }
                nodeLine = null;
                nodeIndex = -1;
            }
            if (rectangleSelecting)
            {
                rectangleSelecting = false;
                NotifySelectionChanged();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (map == null || e.Button != MouseButtons.Left) return;
            if (polylineMode)
            {
                FinishPolyline();
                return;
            }
            Point point = ToMapPoint(e.Location);
            DeviceNode device = HitDevice(point);
            if (device != null)
            {
                EventHandler<DeviceEventArgs> handler = DeviceDoubleClicked;
                if (handler != null) handler(this, new DeviceEventArgs { Device = device });
                return;
            }
            MapLabel label = HitLabel(point);
            if (label != null)
            {
                EventHandler<LabelEventArgs> handler = LabelDoubleClicked;
                if (handler != null) handler(this, new LabelEventArgs { Label = label, MapLocation = point });
                return;
            }
            MapLine line = HitLine(point);
            if (line != null)
            {
                EventHandler<MapLineEventArgs> handler = LineDoubleClicked;
                if (handler != null) handler(this, new MapLineEventArgs { Line = line });
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (map == null) return;
            Point before = ToMapPoint(e.Location);
            float factor = e.Delta > 0 ? 1.12f : 1f / 1.12f;
            zoom = Math.Max(0.25f, Math.Min(4f, zoom * factor));
            pan = new PointF(e.X - before.X * zoom, e.Y - before.Y * zoom);
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (map == null) return;
            if (e.Control && e.KeyCode == Keys.A)
            {
                SelectAllObjects();
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Delete && HasSelection)
            {
                EventHandler handler = DeleteRequested;
                if (handler != null) handler(this, EventArgs.Empty);
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.F3)
            {
                PolylineMode = true;
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Escape)
            {
                PolylineMode = false;
                linkStart = null;
                LinkMode = false;
                ClearSelection();
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Tab && selectedLines.Count == 1 && selectedLines[0].Nodes.Count > 0)
            {
                SelectedNodeIndex = (SelectedNodeIndex + 1) % selectedLines[0].Nodes.Count;
                Invalidate();
                e.Handled = true;
                return;
            }
            if ((e.Shift || e.Control) && (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) && (selectedDevices.Count + selectedLabels.Count > 0))
            {
                int step = e.Control ? 10 : 1;
                int dx = e.KeyCode == Keys.Left ? -step : e.KeyCode == Keys.Right ? step : 0;
                int dy = e.KeyCode == Keys.Up ? -step : e.KeyCode == Keys.Down ? step : 0;
                EventHandler<DeviceEventArgs> started = DeviceDragStarted;
                if (started != null) started(this, new DeviceEventArgs { Device = SelectedDevice });
                MoveSelectedObjects(dx, dy);
                EventHandler<DeviceEventArgs> moved = DeviceMoved;
                if (moved != null) moved(this, new DeviceEventArgs { Device = SelectedDevice });
                e.Handled = true;
            }
        }

        private void BeginObjectDrag(Point client, DeviceNode device)
        {
            if (EditMode) return;
            objectDragging = true;
            objectDragChanged = false;
            dragDevice = device;
            mouseDownClient = client;
            dragDeviceStarts.Clear();
            dragLabelStarts.Clear();
            for (int i = 0; i < selectedDevices.Count; i++) dragDeviceStarts[selectedDevices[i]] = selectedDevices[i].Location;
            for (int i = 0; i < selectedLabels.Count; i++) dragLabelStarts[selectedLabels[i]] = selectedLabels[i].Location;
            EventHandler<DeviceEventArgs> handler = DeviceDragStarted;
            if (handler != null) handler(this, new DeviceEventArgs { Device = device });
        }

        private void UpdateObjectDrag(Point client)
        {
            Point start = ToMapPoint(mouseDownClient);
            Point current = ToMapPoint(client);
            int dx = current.X - start.X;
            int dy = current.Y - start.Y;
            if (Control.ModifierKeys == Keys.Shift)
            {
                if (Math.Abs(dx) > Math.Abs(dy)) dy = 0;
                else dx = 0;
            }
            if (Control.ModifierKeys == Keys.Control)
            {
                dx = (int)Math.Round(dx / 10.0) * 10;
                dy = (int)Math.Round(dy / 10.0) * 10;
            }
            if (dx == 0 && dy == 0) return;
            foreach (KeyValuePair<DeviceNode, Point> pair in dragDeviceStarts)
                pair.Key.Location = new Point(Math.Max(0, pair.Value.X + dx), Math.Max(0, pair.Value.Y + dy));
            foreach (KeyValuePair<MapLabel, Point> pair in dragLabelStarts)
                pair.Key.Location = new Point(Math.Max(0, pair.Value.X + dx), Math.Max(0, pair.Value.Y + dy));
            MapEditing.SynchronizeLines(map);
            objectDragChanged = true;
            Invalidate();
        }

        private void MoveSelectedObjects(int dx, int dy)
        {
            for (int i = 0; i < selectedDevices.Count; i++)
                selectedDevices[i].Location = new Point(Math.Max(0, selectedDevices[i].Location.X + dx), Math.Max(0, selectedDevices[i].Location.Y + dy));
            for (int i = 0; i < selectedLabels.Count; i++)
                selectedLabels[i].Location = new Point(Math.Max(0, selectedLabels[i].Location.X + dx), Math.Max(0, selectedLabels[i].Location.Y + dy));
            MapEditing.SynchronizeLines(map);
            Invalidate();
        }

        private static Point SnapPoint(Point point)
        {
            return new Point((int)Math.Round(point.X / 10.0) * 10, (int)Math.Round(point.Y / 10.0) * 10);
        }

        private void BeginRectangleSelection(Point client)
        {
            rectangleSelecting = true;
            selectionRectangle = new Rectangle(client, Size.Empty);
            rectangleBaseDevices.Clear();
            rectangleBaseLabels.Clear();
            rectangleBaseLines.Clear();
            if (Control.ModifierKeys == Keys.Shift)
            {
                rectangleBaseDevices.AddRange(selectedDevices);
                rectangleBaseLabels.AddRange(selectedLabels);
                rectangleBaseLines.AddRange(selectedLines);
            }
            UpdateRectangleSelection(client);
        }

        private void UpdateRectangleSelection(Point client)
        {
            selectionRectangle = NormalizeRectangle(mouseDownClient, client);
            Rectangle mapRectangle = NormalizeRectangle(ToMapPoint(selectionRectangle.Location), ToMapPoint(new Point(selectionRectangle.Right, selectionRectangle.Bottom)));
            selectedDevices.Clear();
            selectedLabels.Clear();
            selectedLines.Clear();
            selectedDevices.AddRange(rectangleBaseDevices);
            selectedLabels.AddRange(rectangleBaseLabels);
            selectedLines.AddRange(rectangleBaseLines);
            for (int i = 0; i < map.Devices.Count; i++)
                if (mapRectangle.IntersectsWith(map.Devices[i].Bounds) && !selectedDevices.Contains(map.Devices[i])) selectedDevices.Add(map.Devices[i]);
            for (int i = 0; i < map.Labels.Count; i++)
                if (mapRectangle.IntersectsWith(GetLabelBounds(map.Labels[i])) && !selectedLabels.Contains(map.Labels[i])) selectedLabels.Add(map.Labels[i]);
            for (int i = 0; i < map.Lines.Count; i++)
            {
                MapLine line = map.Lines[i];
                for (int j = 0; j < line.Nodes.Count; j++)
                    if (mapRectangle.Contains(line.Nodes[j]))
                    {
                        if (!selectedLines.Contains(line)) selectedLines.Add(line);
                        break;
                    }
            }
            Invalidate();
        }

        private static Rectangle NormalizeRectangle(Point first, Point second)
        {
            return new Rectangle(Math.Min(first.X, second.X), Math.Min(first.Y, second.Y), Math.Abs(first.X - second.X), Math.Abs(first.Y - second.Y));
        }

        private void ToggleSelection(DeviceNode device, MapLabel label, MapLine line)
        {
            if (device != null)
            {
                if (selectedDevices.Contains(device)) selectedDevices.Remove(device); else selectedDevices.Add(device);
            }
            if (label != null)
            {
                if (selectedLabels.Contains(label)) selectedLabels.Remove(label); else selectedLabels.Add(label);
            }
            if (line != null)
            {
                if (selectedLines.Contains(line)) selectedLines.Remove(line); else selectedLines.Add(line);
            }
            SelectedNodeIndex = -1;
            NotifySelectionChanged();
        }

        private void SelectForContext(Point client)
        {
            Point point = ToMapPoint(client);
            DeviceNode device = HitDevice(point);
            if (device != null)
            {
                if (!selectedDevices.Contains(device)) SetSingleSelection(device, null, null);
                return;
            }
            MapLabel label = HitLabel(point);
            if (label != null)
            {
                if (!selectedLabels.Contains(label)) SetSingleSelection(null, label, null);
                return;
            }
            MapLine line = HitLine(point);
            if (line != null && !selectedLines.Contains(line)) SetSingleSelection(null, null, line);
        }

        private MapContextEventArgs BuildContextArgs(Point client)
        {
            Point point = ToMapPoint(client);
            int index;
            MapLine nodeLineHit = HitSelectedLineNode(point, out index);
            return new MapContextEventArgs
            {
                Device = HitDevice(point),
                Label = HitLabel(point),
                Line = nodeLineHit ?? HitLine(point),
                NodeIndex = nodeLineHit != null ? index : -1,
                ClientLocation = client,
                MapLocation = point
            };
        }

        private DeviceNode HitDevice(Point point)
        {
            if (map == null) return null;
            for (int i = map.Devices.Count - 1; i >= 0; i--)
                if (map.Devices[i].Bounds.Contains(point)) return map.Devices[i];
            return null;
        }

        private MapLabel HitLabel(Point point)
        {
            if (map == null) return null;
            for (int i = map.Labels.Count - 1; i >= 0; i--)
                if (GetLabelBounds(map.Labels[i]).Contains(point)) return map.Labels[i];
            return null;
        }

        private MapLine HitLine(Point point)
        {
            if (map == null) return null;
            float threshold = 7f / zoom;
            for (int i = map.Lines.Count - 1; i >= 0; i--)
            {
                MapLine line = map.Lines[i];
                for (int j = 1; j < line.Nodes.Count; j++)
                    if (DistanceToSegment(point, line.Nodes[j - 1], line.Nodes[j]) <= threshold) return line;
            }
            return null;
        }

        private MapLine HitSelectedLineNode(Point point, out int index)
        {
            index = -1;
            float threshold = 8f / zoom;
            for (int i = selectedLines.Count - 1; i >= 0; i--)
            {
                MapLine line = selectedLines[i];
                for (int j = 0; j < line.Nodes.Count; j++)
                    if (Math.Abs(point.X - line.Nodes[j].X) <= threshold && Math.Abs(point.Y - line.Nodes[j].Y) <= threshold)
                    {
                        index = j;
                        return line;
                    }
            }
            return null;
        }

        private static float DistanceToSegment(Point point, Point start, Point end)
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

        private void FinishPolyline()
        {
            if (pendingPolyline.Count >= 2)
            {
                EventHandler<PolylineEventArgs> handler = PolylineCreated;
                if (handler != null) handler(this, new PolylineEventArgs { Nodes = new List<Point>(pendingPolyline) });
            }
            PolylineMode = false;
        }

        private void UpdateToolTip(Point client)
        {
            if (!ShowHints || objectDragging || nodeDragging || panning || rectangleSelecting)
            {
                SetToolTipText("");
                return;
            }
            Point point = ToMapPoint(client);
            DeviceNode device = HitDevice(point);
            string text = "";
            if (device != null)
            {
                string hint = device.Hint ?? "";
                hint = hint.Replace("%Name", device.Name ?? "").Replace("%Address", device.Address ?? "").Replace("%IP", device.Address ?? "");
                text = device.Name + "\r\n" + device.Address + "\r\n状态：" + device.StateText + "　" + device.StatusText;
                if (!string.IsNullOrWhiteSpace(hint)) text += "\r\n" + hint;
            }
            else
            {
                MapLine line = HitLine(point);
                if (line != null && !string.IsNullOrWhiteSpace(line.Hint)) text = line.Hint;
            }
            SetToolTipText(text);
        }

        private void SetToolTipText(string text)
        {
            if (text == lastToolTip) return;
            lastToolTip = text;
            toolTip.SetToolTip(this, text);
        }

        private void BindLegacyLines()
        {
            if (map == null || map.Lines.Count == 0 || map.Devices.Count == 0) return;
            for (int i = 0; i < map.Lines.Count; i++)
            {
                MapLine line = map.Lines[i];
                if (line.Nodes.Count < 2) continue;
                if (line.FirstDeviceId < 0) line.FirstDeviceId = FindNearestDeviceId(line.Nodes[0]);
                if (line.SecondDeviceId < 0) line.SecondDeviceId = FindNearestDeviceId(line.Nodes[line.Nodes.Count - 1]);
            }
        }

        private int FindNearestDeviceId(Point point)
        {
            int bestId = -1;
            double bestDistance = 64;
            for (int i = 0; i < map.Devices.Count; i++)
            {
                DeviceNode device = map.Devices[i];
                double distance = Math.Sqrt((device.Center.X - point.X) * (device.Center.X - point.X) + (device.Center.Y - point.Y) * (device.Center.Y - point.Y));
                if (distance <= bestDistance)
                {
                    bestDistance = distance;
                    bestId = device.Id;
                }
            }
            return bestId;
        }

        public void CutSelection()
        {
            if (map == null || !HasSelection) return;
            CopySelection();
            List<DeviceNode> devices = new List<DeviceNode>(selectedDevices);
            List<MapLabel> labels = new List<MapLabel>(selectedLabels);
            List<MapLine> lines = new List<MapLine>(selectedLines);
            for (int i = 0; i < devices.Count; i++)
            {
                map.Devices.Remove(devices[i]);
                for (int j = 0; j < map.Devices.Count; j++) map.Devices[j].BoundDevices.Remove(devices[i].Id);
                map.Lines.RemoveAll(delegate(MapLine l) { return l.FirstDeviceId == devices[i].Id || l.SecondDeviceId == devices[i].Id; });
            }
            for (int i = 0; i < labels.Count; i++) map.Labels.Remove(labels[i]);
            for (int i = 0; i < lines.Count; i++) map.Lines.Remove(lines[i]);
            ClearSelection();
            Invalidate();
        }

        public void CopySelection()
        {
            if (map == null) return;
            MapClipboard.Clear();
            for (int i = 0; i < selectedDevices.Count; i++) MapClipboard.Devices.Add(selectedDevices[i].Clone());
            for (int i = 0; i < selectedLabels.Count; i++) MapClipboard.Labels.Add(selectedLabels[i].Clone());
            for (int i = 0; i < selectedLines.Count; i++) MapClipboard.Lines.Add(selectedLines[i].Clone());
        }

        public void PasteFromClipboard()
        {
            if (map == null || !MapClipboard.HasData) return;
            Point offset = new Point(30, 30);
            List<DeviceNode> newDevices = new List<DeviceNode>();
            Dictionary<DeviceNode, DeviceNode> idMap = new Dictionary<DeviceNode, DeviceNode>();
            for (int i = 0; i < MapClipboard.Devices.Count; i++)
            {
                DeviceNode copy = MapClipboard.Devices[i].Clone();
                copy.Id = map.NextDeviceId();
                copy.Location = new Point(Math.Max(0, copy.Location.X + offset.X), Math.Max(0, copy.Location.Y + offset.Y));
                copy.BoundDevices.Clear();
                map.Devices.Add(copy);
                newDevices.Add(copy);
                idMap[MapClipboard.Devices[i]] = copy;
            }
            for (int i = 0; i < MapClipboard.Labels.Count; i++)
            {
                MapLabel copy = MapClipboard.Labels[i].Clone();
                copy.Location = new Point(Math.Max(0, copy.Location.X + offset.X), Math.Max(0, copy.Location.Y + offset.Y));
                map.Labels.Add(copy);
            }
            for (int i = 0; i < MapClipboard.Lines.Count; i++)
            {
                MapLine copy = MapClipboard.Lines[i].Clone();
                if (copy.FirstDeviceId >= 0)
                {
                    for (int j = 0; j < MapClipboard.Devices.Count; j++)
                        if (MapClipboard.Devices[j].Id == copy.FirstDeviceId) { copy.FirstDeviceId = idMap[MapClipboard.Devices[j]].Id; break; }
                }
                if (copy.SecondDeviceId >= 0)
                {
                    for (int j = 0; j < MapClipboard.Devices.Count; j++)
                        if (MapClipboard.Devices[j].Id == copy.SecondDeviceId) { copy.SecondDeviceId = idMap[MapClipboard.Devices[j]].Id; break; }
                }
                for (int j = 0; j < copy.Nodes.Count; j++)
                    copy.Nodes[j] = new Point(Math.Max(0, copy.Nodes[j].X + offset.X), Math.Max(0, copy.Nodes[j].Y + offset.Y));
                map.Lines.Add(copy);
            }
            SelectDevices(newDevices);
            MapEditing.SynchronizeLines(map);
            Invalidate();
            EventHandler handler = ClipboardPasted;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        public void RotateClockwise()
        {
            if (map == null || !HasSelection) return;
            Rectangle bounds = GetSelectionBounds();
            int maxX = bounds.Right, maxY = bounds.Bottom;
            for (int i = 0; i < selectedDevices.Count; i++)
            {
                Point loc = selectedDevices[i].Location;
                selectedDevices[i].Location = new Point(maxY - loc.Y - 36, loc.X);
            }
            for (int i = 0; i < selectedLabels.Count; i++)
            {
                Point loc = selectedLabels[i].Location;
                Size sz = selectedLabels[i].Size;
                selectedLabels[i].Location = new Point(maxY - loc.Y - sz.Height, loc.X);
            }
            for (int i = 0; i < selectedLines.Count; i++)
            {
                MapLine line = selectedLines[i];
                for (int j = 0; j < line.Nodes.Count; j++)
                    line.Nodes[j] = new Point(maxY - line.Nodes[j].Y, line.Nodes[j].X);
            }
            MapEditing.SynchronizeLines(map);
            Invalidate();
        }

        public void RotateCounterclockwise()
        {
            if (map == null || !HasSelection) return;
            Rectangle bounds = GetSelectionBounds();
            int maxX = bounds.Right, maxY = bounds.Bottom;
            for (int i = 0; i < selectedDevices.Count; i++)
            {
                Point loc = selectedDevices[i].Location;
                selectedDevices[i].Location = new Point(loc.Y, maxX - loc.X - 36);
            }
            for (int i = 0; i < selectedLabels.Count; i++)
            {
                Point loc = selectedLabels[i].Location;
                Size sz = selectedLabels[i].Size;
                selectedLabels[i].Location = new Point(loc.Y, maxX - loc.X - sz.Width);
            }
            for (int i = 0; i < selectedLines.Count; i++)
            {
                MapLine line = selectedLines[i];
                for (int j = 0; j < line.Nodes.Count; j++)
                    line.Nodes[j] = new Point(line.Nodes[j].Y, maxX - line.Nodes[j].X);
            }
            MapEditing.SynchronizeLines(map);
            Invalidate();
        }

        public void FlipHorizontal()
        {
            if (map == null || !HasSelection) return;
            Rectangle bounds = GetSelectionBounds();
            int maxX = bounds.Right;
            for (int i = 0; i < selectedDevices.Count; i++)
            {
                Point loc = selectedDevices[i].Location;
                selectedDevices[i].Location = new Point(maxX - loc.X - 36, loc.Y);
            }
            for (int i = 0; i < selectedLabels.Count; i++)
            {
                Point loc = selectedLabels[i].Location;
                Size sz = selectedLabels[i].Size;
                selectedLabels[i].Location = new Point(maxX - loc.X - sz.Width, loc.Y);
            }
            for (int i = 0; i < selectedLines.Count; i++)
            {
                MapLine line = selectedLines[i];
                for (int j = 0; j < line.Nodes.Count; j++)
                    line.Nodes[j] = new Point(maxX - line.Nodes[j].X, line.Nodes[j].Y);
            }
            MapEditing.SynchronizeLines(map);
            Invalidate();
        }

        public void FlipVertical()
        {
            if (map == null || !HasSelection) return;
            Rectangle bounds = GetSelectionBounds();
            int maxY = bounds.Bottom;
            for (int i = 0; i < selectedDevices.Count; i++)
            {
                Point loc = selectedDevices[i].Location;
                selectedDevices[i].Location = new Point(loc.X, maxY - loc.Y - 36);
            }
            for (int i = 0; i < selectedLabels.Count; i++)
            {
                Point loc = selectedLabels[i].Location;
                Size sz = selectedLabels[i].Size;
                selectedLabels[i].Location = new Point(loc.X, maxY - loc.Y - sz.Height);
            }
            for (int i = 0; i < selectedLines.Count; i++)
            {
                MapLine line = selectedLines[i];
                for (int j = 0; j < line.Nodes.Count; j++)
                    line.Nodes[j] = new Point(line.Nodes[j].X, maxY - line.Nodes[j].Y);
            }
            MapEditing.SynchronizeLines(map);
            Invalidate();
        }

        private Rectangle GetSelectionBounds()
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
            for (int i = 0; i < selectedDevices.Count; i++)
            {
                Rectangle b = selectedDevices[i].Bounds;
                minX = Math.Min(minX, b.Left); minY = Math.Min(minY, b.Top);
                maxX = Math.Max(maxX, b.Right); maxY = Math.Max(maxY, b.Bottom);
            }
            for (int i = 0; i < selectedLabels.Count; i++)
            {
                Rectangle b = GetLabelBounds(selectedLabels[i]);
                minX = Math.Min(minX, b.Left); minY = Math.Min(minY, b.Top);
                maxX = Math.Max(maxX, b.Right); maxY = Math.Max(maxY, b.Bottom);
            }
            for (int i = 0; i < selectedLines.Count; i++)
            {
                MapLine line = selectedLines[i];
                for (int j = 0; j < line.Nodes.Count; j++)
                {
                    minX = Math.Min(minX, line.Nodes[j].X); minY = Math.Min(minY, line.Nodes[j].Y);
                    maxX = Math.Max(maxX, line.Nodes[j].X); maxY = Math.Max(maxY, line.Nodes[j].Y);
                }
            }
            if (minX == int.MaxValue) return new Rectangle(0, 0, 100, 100);
            return new Rectangle(minX, minY, maxX - minX, maxY - minY);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearImageCache();
                toolTip.Dispose();
            }
            base.Dispose(disposing);
        }

        public static class InternalDragProbe
        {
            public static bool TryDrag(string mapPath, out string diagnostic)
            {
                diagnostic = "";
                MapControl control = new MapControl();
                try
                {
                    control.Size = new Size(1000, 760);
                    control.Map = LegacyMap.Load(mapPath);
                    control.FitToWindow();
                    DeviceNode device = control.Map.Devices[0];
                    MapLine line = control.Map.Lines.Find(delegate(MapLine l) { return l.FirstDeviceId == device.Id || l.SecondDeviceId == device.Id; });
                    if (line == null) { diagnostic = "没有可用于测试的设备连线"; return false; }
                    Point before = device.Location;
                    Point beforeFirst = line.Nodes[0];
                    Point beforeLast = line.Nodes[line.Nodes.Count - 1];
                    control.SelectedDevice = device;
                    Point client = control.MapToClient(device.Center);
                    MethodInvoker down = delegate { typeof(MapControl).GetMethod("OnMouseDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(control, new object[] { new MouseEventArgs(MouseButtons.Left, 1, client.X, client.Y, 0) }); };
                    down();
                    typeof(MapControl).GetMethod("OnMouseMove", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(control, new object[] { new MouseEventArgs(MouseButtons.Left, 0, client.X + 90, client.Y + 70, 0) });
                    typeof(MapControl).GetMethod("OnMouseUp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(control, new object[] { new MouseEventArgs(MouseButtons.Left, 0, client.X + 90, client.Y + 70, 0) });
                    bool moved = device.Location != before;
                    bool synchronized = line.Nodes[0] != beforeFirst || line.Nodes[line.Nodes.Count - 1] != beforeLast;
                    diagnostic = "设备移动=" + moved + "，连线同步=" + synchronized + "，缩放=" + control.Zoom.ToString("F2");
                    return moved && synchronized;
                }
                catch (Exception ex) { diagnostic = ex.Message; return false; }
                finally { control.Dispose(); }
            }
        }
    }
}

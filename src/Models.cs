using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FPingerSharp
{
    public enum MonitorMethod
    {
        None,
        Icmp,
        Tcp,
        FileExists,
        FolderExists
    }

    public enum DeviceState
    {
        Unknown,
        Online,
        Offline,
        Paused
    }

    public sealed class DeviceDefinition
    {
        public DeviceDefinition()
        {
            Name = "Device";
            MainImage = "";
            PingImage = "";
            Plugin = "";
        }

        public int Id { get; set; }
        public string Name { get; set; }
        public int PollMode { get; set; }
        public string Plugin { get; set; }
        public string MainImage { get; set; }
        public string PingImage { get; set; }
    }

    public sealed class DeviceNode
    {
        public DeviceNode()
        {
            Name = "New device";
            Address = "127.0.0.1";
            Hint = "";
            OnImage = "";
            OffImage = "";
            Method = MonitorMethod.Icmp;
            Port = 80;
            State = DeviceState.Unknown;
            StatusText = "等待检测";
            LastRoundTripMs = -1;
            LastChecked = DateTime.MinValue;
            NextCheck = DateTime.MinValue;
            LastNotificationUtc = DateTime.MinValue;
            BoundDevices = new List<int>();
            AdditionalAddresses = new List<string>();
            CustomIconPath = "";
        }

        public int Id { get; set; }
        public int Group { get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public string Hint { get; set; }
        public Point Location { get; set; }
        public string OnImage { get; set; }
        public string OffImage { get; set; }
        public MonitorMethod Method { get; set; }
        public int Port { get; set; }
        public int CheckIntervalSeconds { get; set; }
        public int TimeoutMilliseconds { get; set; }
        public int FailureThreshold { get; set; }
        public int RecoveryThreshold { get; set; }
        public bool IsPaused { get; set; }
        public DeviceState State { get; set; }
        public string StatusText { get; set; }
        public long LastRoundTripMs { get; set; }
        public DateTime LastChecked { get; set; }
        public DateTime NextCheck { get; set; }
        public int ConsecutiveFailures { get; set; }
        public int ConsecutiveSuccesses { get; set; }
        public DateTime LastNotificationUtc { get; set; }
        public List<int> BoundDevices { get; set; }
        public List<string> AdditionalAddresses { get; set; }
        public string CustomIconPath { get; set; }

        public Rectangle Bounds
        {
            get { return new Rectangle(Location, new Size(36, 36)); }
        }

        public Point Center
        {
            get { return new Point(Location.X + 18, Location.Y + 18); }
        }

        public string MethodText
        {
            get
            {
                switch (Method)
                {
                    case MonitorMethod.Icmp: return "ICMP Ping";
                    case MonitorMethod.Tcp: return "TCP 端口 " + Port;
                    case MonitorMethod.FileExists: return "文件存在";
                    case MonitorMethod.FolderExists: return "目录存在";
                    default: return "不检测";
                }
            }
        }

        public string StateText
        {
            get
            {
                if (IsPaused || State == DeviceState.Paused) return "已暂停";
                switch (State)
                {
                    case DeviceState.Online: return "在线";
                    case DeviceState.Offline: return "离线";
                    default: return "未知";
                }
            }
        }

        public DeviceNode Clone()
        {
            DeviceNode copy = (DeviceNode)MemberwiseClone();
            copy.BoundDevices = new List<int>(BoundDevices);
            copy.AdditionalAddresses = new List<string>(AdditionalAddresses);
            return copy;
        }
    }

    public sealed class MapLine
    {
        public MapLine()
        {
            Color = Color.Lime;
            Nodes = new List<Point>();
            FirstDeviceId = -1;
            SecondDeviceId = -1;
            LineType = "";
            CablingDate = "";
            Hint = "";
            Thickness = 2f;
            Style = DashStyle.Solid;
            BorderColor = Color.Transparent;
            BorderThickness = 1;
        }

        public Color Color { get; set; }
        public List<Point> Nodes { get; set; }
        public int FirstDeviceId { get; set; }
        public int SecondDeviceId { get; set; }
        public string LineType { get; set; }
        public double LengthMeters { get; set; }
        public string CablingDate { get; set; }
        public DashStyle Style { get; set; }
        public float Thickness { get; set; }
        public string Hint { get; set; }
        public bool UseCustomStyle { get; set; }
        public Color BorderColor { get; set; }
        public int BorderThickness { get; set; }

        public MapLine Clone()
        {
            MapLine copy = (MapLine)MemberwiseClone();
            copy.Nodes = new List<Point>(Nodes);
            return copy;
        }
    }

    public sealed class MapLabel
    {
        public MapLabel()
        {
            Text = "";
            FontName = "Microsoft Sans Serif";
            FontSize = 16f;
            ForeColor = Color.White;
            BackColor = Color.Transparent;
            Bold = false;
            AutoSize = true;
            Size = new Size(180, 80);
            TextAlignment = ContentAlignment.TopLeft;
            BorderColor = Color.Transparent;
            BorderThickness = 1;
        }

        public string Text { get; set; }
        public Point Location { get; set; }
        public string FontName { get; set; }
        public float FontSize { get; set; }
        public Color ForeColor { get; set; }
        public Color BackColor { get; set; }
        public bool Bold { get; set; }
        public Size Size { get; set; }
        public bool AutoSize { get; set; }
        public bool ShowBorder { get; set; }
        public Color BorderColor { get; set; }
        public int BorderThickness { get; set; }
        public ContentAlignment TextAlignment { get; set; }

        public MapLabel Clone()
        {
            return (MapLabel)MemberwiseClone();
        }
    }

    public sealed class NetworkMap
    {
        public NetworkMap()
        {
            Devices = new List<DeviceNode>();
            Lines = new List<MapLine>();
            Labels = new List<MapLabel>();
            FilePath = "";
            RootDirectory = AppDomain.CurrentDomain.BaseDirectory;
            BackgroundColor = Color.Teal;
            BackgroundImagePath = "";
            Author = "";
            ModifiedUtc = DateTime.MinValue;
        }

        public List<DeviceNode> Devices { get; set; }
        public List<MapLine> Lines { get; set; }
        public List<MapLabel> Labels { get; set; }
        public string FilePath { get; set; }
        public string RootDirectory { get; set; }
        public Color BackgroundColor { get; set; }
        public string BackgroundImagePath { get; set; }
        public string Author { get; set; }
        public DateTime ModifiedUtc { get; set; }

        public DeviceNode FindById(int id)
        {
            for (int i = 0; i < Devices.Count; i++)
                if (Devices[i].Id == id) return Devices[i];
            return null;
        }

        public int NextDeviceId()
        {
            int id = 0;
            for (int i = 0; i < Devices.Count; i++) id = Math.Max(id, Devices[i].Id + 1);
            return id;
        }

        public NetworkMap DeepClone()
        {
            NetworkMap copy = new NetworkMap();
            copy.FilePath = FilePath;
            copy.RootDirectory = RootDirectory;
            copy.BackgroundColor = BackgroundColor;
            copy.BackgroundImagePath = BackgroundImagePath;
            copy.Author = Author;
            copy.ModifiedUtc = ModifiedUtc;
            for (int i = 0; i < Devices.Count; i++) copy.Devices.Add(Devices[i].Clone());
            for (int i = 0; i < Lines.Count; i++) copy.Lines.Add(Lines[i].Clone());
            for (int i = 0; i < Labels.Count; i++) copy.Labels.Add(Labels[i].Clone());
            return copy;
        }
    }
}

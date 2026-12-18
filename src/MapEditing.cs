using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace FPingerSharp
{
    public static class MapEditing
    {
        public static void SynchronizeLines(NetworkMap map)
        {
            if (map == null) return;
            for (int i = 0; i < map.Lines.Count; i++)
            {
                MapLine line = map.Lines[i];
                if (line.Nodes.Count < 2) continue;
                DeviceNode first = map.FindById(line.FirstDeviceId);
                DeviceNode second = map.FindById(line.SecondDeviceId);
                if (first != null) line.Nodes[0] = first.Center;
                if (second != null) line.Nodes[line.Nodes.Count - 1] = second.Center;
            }
        }

        public static void AlignDevices(NetworkMap map, IList<DeviceNode> devices, string operation)
        {
            if (map == null || devices == null || devices.Count == 0) return;
            int minLeft = int.MaxValue, minTop = int.MaxValue;
            int maxRight = int.MinValue, maxBottom = int.MinValue;
            for (int i = 0; i < devices.Count; i++)
            {
                Rectangle bounds = devices[i].Bounds;
                minLeft = Math.Min(minLeft, bounds.Left);
                minTop = Math.Min(minTop, bounds.Top);
                maxRight = Math.Max(maxRight, bounds.Right);
                maxBottom = Math.Max(maxBottom, bounds.Bottom);
            }
            int centerX = (minLeft + maxRight) / 2;
            int centerY = (minTop + maxBottom) / 2;
            for (int i = 0; i < devices.Count; i++)
            {
                DeviceNode device = devices[i];
                int x = device.Location.X;
                int y = device.Location.Y;
                switch (operation)
                {
                    case "Left": x = minLeft; break;
                    case "Right": x = maxRight - device.Bounds.Width; break;
                    case "HorizontalCenter": x = centerX - device.Bounds.Width / 2; break;
                    case "Top": y = minTop; break;
                    case "Bottom": y = maxBottom - device.Bounds.Height; break;
                    case "VerticalCenter": y = centerY - device.Bounds.Height / 2; break;
                    case "Grid":
                        x = (int)Math.Round(x / 10.0) * 10;
                        y = (int)Math.Round(y / 10.0) * 10;
                        break;
                }
                device.Location = new Point(Math.Max(0, x), Math.Max(0, y));
            }
            SynchronizeLines(map);
        }

        public static void DistributeDevices(NetworkMap map, IList<DeviceNode> devices, bool horizontal)
        {
            if (map == null || devices == null || devices.Count < 3) return;
            List<DeviceNode> ordered = devices.OrderBy(delegate(DeviceNode d) { return horizontal ? d.Center.X : d.Center.Y; }).ToList();
            double first = horizontal ? ordered[0].Center.X : ordered[0].Center.Y;
            double last = horizontal ? ordered[ordered.Count - 1].Center.X : ordered[ordered.Count - 1].Center.Y;
            double step = (last - first) / (ordered.Count - 1);
            for (int i = 1; i < ordered.Count - 1; i++)
            {
                int center = (int)Math.Round(first + step * i);
                DeviceNode device = ordered[i];
                device.Location = horizontal
                    ? new Point(Math.Max(0, center - device.Bounds.Width / 2), device.Location.Y)
                    : new Point(device.Location.X, Math.Max(0, center - device.Bounds.Height / 2));
            }
            SynchronizeLines(map);
        }

        public static void StraightenLines(NetworkMap map, IList<MapLine> lines)
        {
            if (map == null || lines == null) return;
            for (int i = 0; i < lines.Count; i++)
            {
                MapLine line = lines[i];
                if (line.Nodes.Count < 2) continue;
                Point first = line.Nodes[0];
                Point last = line.Nodes[line.Nodes.Count - 1];
                line.Nodes.Clear();
                line.Nodes.Add(first);
                line.Nodes.Add(last);
            }
            SynchronizeLines(map);
        }

        public static void SetDeviceType(DeviceNode device, int group)
        {
            string image = "Computer";
            switch (group)
            {
                case 1: image = "Server"; break;
                case 2: image = "WorkStation"; break;
                case 3: image = "WorkStationSmall"; break;
                case 4: image = "Computer"; break;
                case 5: image = "Laptop"; break;
                case 6: image = "InternetServer"; break;
                case 7: image = "MailServer"; break;
                case 8: image = "Router"; break;
                case 9: image = "TerminalServer"; break;
                case 10: image = "MiniComputer"; break;
                case 11: image = "PDA"; break;
                case 12: image = "SharedResource"; break;
                case 13: image = "Folder"; break;
                case 14: image = "InternetShortcut"; break;
                case 15: image = "Hub"; break;
                case 16: image = "Bridge"; break;
                case 17: image = "Multiplexer"; break;
                case 18: image = "Repeater"; break;
                case 19: image = "Firewall"; break;
                case 20: image = "MainFrame"; break;
                case 21: image = "Modem"; break;
                case 22: image = "Card"; break;
                case 23: image = "Printer"; break;
                case 24: image = "Plotter"; break;
                case 25: image = "Scanner"; break;
                case 26: image = "Fax"; break;
                case 27: image = "Telephone"; break;
                case 28: image = "CommTower"; break;
                case 29: image = "Satellite"; break;
                case 30: image = "SatelliteDish"; break;
                case 31: image = "Network"; break;
                case 32: image = "City"; break;
                case 33: image = "Town"; break;
                case 34: image = "Switch"; break;
                case 35: image = "FiberConverter"; break;
                case 36: image = "RadioModem"; break;
                case 37: image = "Printer"; break;
            }
            device.Group = group;
            device.OnImage = @"Images\On\" + image + ".gif";
            device.OffImage = @"Images\Off\" + image + ".gif";
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace FPingerSharp
{
    public sealed class IniSection
    {
        public IniSection(string name)
        {
            Name = name;
            Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        public string Name { get; private set; }
        public Dictionary<string, string> Values { get; private set; }

        public string Get(string key, string defaultValue)
        {
            string value;
            return Values.TryGetValue(key, out value) ? value : defaultValue;
        }

        public int GetInt(string key, int defaultValue)
        {
            int value;
            return int.TryParse(Get(key, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : defaultValue;
        }
    }

    public sealed class IniDocument
    {
        public IniDocument()
        {
            Sections = new List<IniSection>();
        }

        public List<IniSection> Sections { get; private set; }

        public static IniDocument Load(string path)
        {
            return Load(path, Encoding.Default);
        }

        public static IniDocument Load(string path, Encoding encoding)
        {
            IniDocument document = new IniDocument();
            IniSection current = null;
            using (StreamReader reader = new StreamReader(path, encoding, true))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string trimmed = line.Trim();
                    if (trimmed.Length == 0 || trimmed.StartsWith("#") || trimmed.StartsWith(";")) continue;
                    if (trimmed.StartsWith("[") && trimmed.EndsWith("]"))
                    {
                        current = new IniSection(trimmed.Substring(1, trimmed.Length - 2).Trim());
                        document.Sections.Add(current);
                        continue;
                    }
                    if (current == null) continue;
                    int equals = line.IndexOf('=');
                    if (equals <= 0) continue;
                    string key = line.Substring(0, equals).Trim();
                    string value = line.Substring(equals + 1).Trim();
                    current.Values[key] = value;
                }
            }
            return document;
        }

        public IniSection FindSection(string name)
        {
            for (int i = 0; i < Sections.Count; i++)
                if (string.Equals(Sections[i].Name, name, StringComparison.OrdinalIgnoreCase)) return Sections[i];
            return null;
        }

        public static string[] GetIndexedValues(IniSection section)
        {
            SortedList<int, string> values = new SortedList<int, string>();
            foreach (KeyValuePair<string, string> pair in section.Values)
            {
                if (!pair.Key.StartsWith("Item", StringComparison.OrdinalIgnoreCase)) continue;
                int index;
                if (int.TryParse(pair.Key.Substring(4), out index)) values[index] = pair.Value;
            }
            string[] result = new string[values.Count];
            values.Values.CopyTo(result, 0);
            return result;
        }
    }

    public static class LegacyMap
    {
        public static Dictionary<int, DeviceDefinition> LoadDefinitions(string path)
        {
            Dictionary<int, DeviceDefinition> definitions = new Dictionary<int, DeviceDefinition>();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return definitions;
            IniDocument document = IniDocument.Load(path);
            for (int i = 0; i < document.Sections.Count; i++)
            {
                IniSection section = document.Sections[i];
                if (!section.Name.StartsWith("Device", StringComparison.OrdinalIgnoreCase)) continue;
                DeviceDefinition definition = new DeviceDefinition();
                definition.Id = section.GetInt("ID", definitions.Count + 1);
                definition.Name = section.Get("Name", "Device " + definition.Id);
                definition.PollMode = section.GetInt("PollMode", 2);
                definition.Plugin = section.Get("Plugin", "");
                definition.MainImage = section.Get("MainImage", "");
                definition.PingImage = section.Get("PingImage", "");
                definitions[definition.Id] = definition;
            }
            return definitions;
        }

        public static NetworkMap Load(string mapPath)
        {
            return Load(mapPath, null);
        }

        public static NetworkMap Load(string mapPath, string definitionsPath)
        {
            mapPath = Path.GetFullPath(mapPath);
            string root = GetRootDirectory(mapPath);
            if (string.IsNullOrEmpty(definitionsPath))
            {
                definitionsPath = Path.Combine(root, "FPinger.ini");
                if (!File.Exists(definitionsPath))
                    definitionsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FPinger.ini");
            }

            Dictionary<int, DeviceDefinition> definitions = LoadDefinitions(definitionsPath);
            NetworkMap map = new NetworkMap();
            map.FilePath = mapPath;
            map.RootDirectory = root;

            if (File.Exists(definitionsPath))
            {
                IniDocument configDocument = IniDocument.Load(definitionsPath);
                IniSection config = configDocument.FindSection("Config");
                if (config != null)
                {
                    map.BackgroundColor = ParseColor(config.Get("BackGroundColor", "clTeal"), Color.Teal);
                    map.BackgroundImagePath = config.Get("BackGroundFileName", "");
                }
            }

            IniDocument document = IniDocument.Load(mapPath);
            DeviceNode lastDevice = null;
            MapLabel lastLabel = null;
            for (int i = 0; i < document.Sections.Count; i++)
            {
                IniSection section = document.Sections[i];
                if (string.Equals(section.Name, "FPingerSharp", StringComparison.OrdinalIgnoreCase))
                {
                    map.BackgroundColor = ParseColor(section.Get("BackgroundColor", ""), map.BackgroundColor);
                    map.Author = section.Get("Author", "");
                    DateTime modified;
                    if (DateTime.TryParse(section.Get("ModifiedUtc", ""), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out modified)) map.ModifiedUtc = modified;
                    lastDevice = null;
                    lastLabel = null;
                }
                else if (section.Name.StartsWith("Device", StringComparison.OrdinalIgnoreCase))
                {
                    DeviceNode device = ReadDevice(section, definitions);
                    map.Devices.Add(device);
                    lastDevice = device;
                    lastLabel = null;
                }
                else if (section.Name.StartsWith("Line", StringComparison.OrdinalIgnoreCase))
                {
                    MapLine line = new MapLine();
                    line.Color = ParseColor(section.Get("Color", "clLime"), Color.Lime);
                    line.FirstDeviceId = section.GetInt("FirstDevice", -1);
                    line.SecondDeviceId = section.GetInt("SecondDevice", -1);
                    line.LineType = section.Get("LineType", "");
                    line.CablingDate = section.Get("Date", "");
                    line.Hint = section.Get("Hint", "");
                    line.UseCustomStyle = section.GetInt("CustomStyle", 0) != 0;
                    line.BorderColor = ParseColor(section.Get("BorderColor", ""), line.BorderColor);
                    line.BorderThickness = Math.Max(0, section.GetInt("BorderThickness", 0));
                    double length;
                    if (double.TryParse(section.Get("Length", "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out length)) line.LengthMeters = Math.Max(0, length);
                    float thickness;
                    if (float.TryParse(section.Get("Thickness", "2"), NumberStyles.Float, CultureInfo.InvariantCulture, out thickness)) line.Thickness = Math.Max(0.5f, Math.Min(20f, thickness));
                    int dash;
                    if (int.TryParse(section.Get("Style", "0"), out dash) && Enum.IsDefined(typeof(System.Drawing.Drawing2D.DashStyle), dash)) line.Style = (System.Drawing.Drawing2D.DashStyle)dash;
                    line.Nodes.AddRange(ParseNodes(section.Get("Nodes", "")));
                    if (line.Nodes.Count >= 2) map.Lines.Add(line);
                    lastDevice = null;
                    lastLabel = null;
                }
                else if (section.Name.StartsWith("Label", StringComparison.OrdinalIgnoreCase))
                {
                    MapLabel label = new MapLabel();
                    label.Location = new Point(section.GetInt("Left", 20), section.GetInt("Top", 20));
                    label.ForeColor = ParseColor(section.Get("Color", "clWhite"), Color.White);
                    label.BackColor = ParseColor(section.Get("BrushColor", ""), Color.Transparent);
                    int alpha = section.GetInt("BrushAlpha", label.BackColor.A);
                    label.BackColor = Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), label.BackColor);
                    label.AutoSize = section.GetInt("AutoSize", 1) != 0;
                    label.Size = new Size(Math.Max(10, section.GetInt("Width", 180)), Math.Max(10, section.GetInt("Height", 80)));
                    label.ShowBorder = section.GetInt("Border", 0) != 0;
                    label.BorderColor = ParseColor(section.Get("BorderColor", ""), label.BorderColor);
                    label.BorderThickness = Math.Max(1, section.GetInt("BorderThickness", 1));
                    int alignment = section.GetInt("Align", (int)ContentAlignment.TopLeft);
                    if (Enum.IsDefined(typeof(ContentAlignment), alignment)) label.TextAlignment = (ContentAlignment)alignment;
                    ParseFont(section.Get("Font", ""), label);
                    map.Labels.Add(label);
                    lastLabel = label;
                    lastDevice = null;
                }
                else if (string.Equals(section.Name, "Name", StringComparison.OrdinalIgnoreCase) && lastDevice != null)
                {
                    string[] lines = IniDocument.GetIndexedValues(section);
                    if (lines.Length > 0) lastDevice.Name = string.Join("\n", lines);
                }
                else if (string.Equals(section.Name, "Hint", StringComparison.OrdinalIgnoreCase) && lastDevice != null)
                {
                    lastDevice.Hint = string.Join("\n", IniDocument.GetIndexedValues(section));
                }
                else if (string.Equals(section.Name, "Text", StringComparison.OrdinalIgnoreCase) && lastLabel != null)
                {
                    lastLabel.Text = string.Join("\n", IniDocument.GetIndexedValues(section));
                }
            }
            return map;
        }

        private static DeviceNode ReadDevice(IniSection section, Dictionary<int, DeviceDefinition> definitions)
        {
            DeviceNode device = new DeviceNode();
            device.Id = section.GetInt("ID", 0);
            device.Group = section.GetInt("Group", 0);
            DeviceDefinition definition;
            definitions.TryGetValue(device.Group, out definition);

            device.Name = section.Get("Name", definition != null ? definition.Name : "Device " + device.Id);
            device.Address = section.Get("Address", "");
            device.Hint = section.Get("Hint", "");
            device.Location = new Point(section.GetInt("Left", 40), section.GetInt("Top", 40));
            device.OffImage = section.Get("OffImage", definition != null ? definition.MainImage : "");
            device.OnImage = section.Get("OnImage", section.Get("Image", definition != null ? definition.PingImage : ""));
            device.CustomIconPath = section.Get("CustomIcon", "");
            device.Port = section.GetInt("Port", GetDefaultPort(definition));
            device.CheckIntervalSeconds = section.GetInt("CheckInterval", 0);
            device.TimeoutMilliseconds = section.GetInt("Timeout", 0);
            device.FailureThreshold = section.GetInt("FailureThreshold", 0);
            device.RecoveryThreshold = section.GetInt("RecoveryThreshold", 0);
            string[] bindings = section.Get("Binded", "").Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < bindings.Length; i++)
            {
                int id;
                if (int.TryParse(bindings[i], out id)) device.BoundDevices.Add(id);
            }
            string[] extraAddrs = section.Get("ExtraAddr", "").Split(new char[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < extraAddrs.Length; i++)
            {
                string trimmed = extraAddrs[i].Trim();
                if (trimmed.Length > 0 && !device.AdditionalAddresses.Contains(trimmed)) device.AdditionalAddresses.Add(trimmed);
            }

            string modernMethod = section.Get("Monitor", "");
            if (!string.IsNullOrEmpty(modernMethod))
            {
                MonitorMethod parsed;
                if (Enum.TryParse<MonitorMethod>(modernMethod, true, out parsed)) device.Method = parsed;
            }
            else if (definition != null && definition.PollMode == 0)
            {
                device.Method = MonitorMethod.None;
            }
            else if (definition != null && definition.Plugin.IndexOf("FileExist", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                device.Method = MonitorMethod.FileExists;
            }
            else if (definition != null && definition.Plugin.IndexOf("FolderExist", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                device.Method = MonitorMethod.FolderExists;
            }
            else if (definition != null && definition.Plugin.IndexOf("Connect", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                device.Method = MonitorMethod.Tcp;
            }
            else
            {
                device.Method = MonitorMethod.Icmp;
            }

            if (string.IsNullOrWhiteSpace(device.Address) && device.BoundDevices.Count > 0)
                device.Method = MonitorMethod.None;
            return device;
        }

        private static int GetDefaultPort(DeviceDefinition definition)
        {
            if (definition == null) return 80;
            string name = definition.Name.ToLowerInvariant();
            if (name.Contains("mail")) return 25;
            if (name.Contains("ftp")) return 21;
            if (name.Contains("terminal")) return 23;
            return 80;
        }

        public static void Save(NetworkMap map, string mapPath)
        {
            mapPath = Path.GetFullPath(mapPath);
            string directory = Path.GetDirectoryName(mapPath);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            map.ModifiedUtc = DateTime.UtcNow;
            StringBuilder text = new StringBuilder();
            text.AppendLine("[FPingerSharp]");
            text.AppendLine(" Version=0.4");
            text.AppendLine(" BackgroundColor=" + ToDelphiColor(map.BackgroundColor));
            text.AppendLine(" Author=" + (map.Author ?? "").Replace("\r", " ").Replace("\n", " "));
            text.AppendLine(" ModifiedUtc=" + map.ModifiedUtc.ToString("o", CultureInfo.InvariantCulture));
            text.AppendLine();

            for (int i = 0; i < map.Devices.Count; i++)
            {
                DeviceNode device = map.Devices[i];
                text.AppendLine("[Device" + i + "]");
                text.AppendLine(" ID=" + device.Id);
                text.AppendLine(" Group=" + device.Group);
                text.AppendLine(" Name=" + device.Name.Replace("\r", " ").Replace("\n", " "));
                text.AppendLine(" Left=" + device.Location.X);
                text.AppendLine(" Top=" + device.Location.Y);
                text.AppendLine(" Address=" + device.Address);
                text.AppendLine(" Monitor=" + device.Method);
                if (device.Method == MonitorMethod.Tcp) text.AppendLine(" Port=" + device.Port);
                if (device.CheckIntervalSeconds > 0) text.AppendLine(" CheckInterval=" + device.CheckIntervalSeconds);
                if (device.TimeoutMilliseconds > 0) text.AppendLine(" Timeout=" + device.TimeoutMilliseconds);
                if (device.FailureThreshold > 0) text.AppendLine(" FailureThreshold=" + device.FailureThreshold);
                if (device.RecoveryThreshold > 0) text.AppendLine(" RecoveryThreshold=" + device.RecoveryThreshold);
                text.AppendLine(" Image=" + device.OnImage);
                text.AppendLine(" OnImage=" + device.OnImage);
                text.AppendLine(" OffImage=" + device.OffImage);
                if (!string.IsNullOrEmpty(device.CustomIconPath)) text.AppendLine(" CustomIcon=" + device.CustomIconPath);
                if (!string.IsNullOrEmpty(device.Hint)) text.AppendLine(" Hint=" + device.Hint.Replace("\r", " ").Replace("\n", " "));
                if (device.BoundDevices.Count > 0)
                    text.AppendLine(" Binded=" + string.Join(";", device.BoundDevices.ConvertAll<string>(delegate(int id) { return id.ToString(); }).ToArray()));
                if (device.AdditionalAddresses.Count > 0)
                    text.AppendLine(" ExtraAddr=" + string.Join(",", device.AdditionalAddresses.ToArray()));
                text.AppendLine();
            }

            for (int i = 0; i < map.Labels.Count; i++)
            {
                MapLabel label = map.Labels[i];
                text.AppendLine("[Label" + i + "]");
                text.AppendLine(" Left=" + label.Location.X);
                text.AppendLine(" Top=" + label.Location.Y);
                text.AppendLine(" Font=" + label.FontName + "," + label.FontSize.ToString(CultureInfo.InvariantCulture) + (label.Bold ? ",B" : ""));
                text.AppendLine(" Color=" + ToDelphiColor(label.ForeColor));
                text.AppendLine(" BrushColor=" + ToDelphiColor(label.BackColor));
                text.AppendLine(" BrushAlpha=" + label.BackColor.A);
                text.AppendLine(" AutoSize=" + (label.AutoSize ? 1 : 0));
                text.AppendLine(" Width=" + label.Size.Width);
                text.AppendLine(" Height=" + label.Size.Height);
                text.AppendLine(" Border=" + (label.ShowBorder ? 1 : 0));
                text.AppendLine(" BorderColor=" + ToDelphiColor(label.BorderColor));
                text.AppendLine(" BorderThickness=" + label.BorderThickness);
                text.AppendLine(" Align=" + (int)label.TextAlignment);
                text.AppendLine(" [Text]");
                string[] lines = label.Text.Replace("\r", "").Split('\n');
                text.AppendLine("  Count=" + lines.Length);
                for (int j = 0; j < lines.Length; j++) text.AppendLine("  Item" + j + "=" + lines[j]);
                text.AppendLine();
            }

            for (int i = 0; i < map.Lines.Count; i++)
            {
                MapLine line = map.Lines[i];
                text.AppendLine("[Line" + i + "]");
                text.AppendLine(" Color=" + ToDelphiColor(line.Color));
                if (line.FirstDeviceId >= 0) text.AppendLine(" FirstDevice=" + line.FirstDeviceId);
                if (line.SecondDeviceId >= 0) text.AppendLine(" SecondDevice=" + line.SecondDeviceId);
                text.AppendLine(" LineType=" + (line.LineType ?? "").Replace("\r", " ").Replace("\n", " "));
                text.AppendLine(" Length=" + line.LengthMeters.ToString(CultureInfo.InvariantCulture));
                text.AppendLine(" Date=" + (line.CablingDate ?? "").Replace("\r", " ").Replace("\n", " "));
                text.AppendLine(" Style=" + (int)line.Style);
                text.AppendLine(" Thickness=" + line.Thickness.ToString(CultureInfo.InvariantCulture));
                text.AppendLine(" Hint=" + (line.Hint ?? "").Replace("\r", " ").Replace("\n", " "));
                text.AppendLine(" CustomStyle=" + (line.UseCustomStyle ? 1 : 0));
                text.AppendLine(" BorderColor=" + ToDelphiColor(line.BorderColor));
                text.AppendLine(" BorderThickness=" + line.BorderThickness);
                StringBuilder nodes = new StringBuilder();
                for (int j = 0; j < line.Nodes.Count; j++) nodes.Append("[").Append(line.Nodes[j].X).Append(";").Append(line.Nodes[j].Y).Append("]");
                text.AppendLine(" Nodes=" + nodes);
                text.AppendLine();
            }

            File.WriteAllText(mapPath, text.ToString(), Encoding.Default);
            map.FilePath = mapPath;
            map.RootDirectory = GetRootDirectory(mapPath);
        }

        public static string ResolveResourcePath(NetworkMap map, string resourcePath)
        {
            if (string.IsNullOrWhiteSpace(resourcePath)) return "";
            if (Path.IsPathRooted(resourcePath)) return resourcePath;
            string normalized = resourcePath.Replace('/', '\\');
            string rootCandidate = Path.Combine(map.RootDirectory, normalized);
            if (File.Exists(rootCandidate)) return rootCandidate;
            string mapCandidate = Path.Combine(Path.GetDirectoryName(map.FilePath) ?? map.RootDirectory, normalized);
            if (File.Exists(mapCandidate)) return mapCandidate;
            string appCandidate = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, normalized);
            if (File.Exists(appCandidate)) return appCandidate;
            return rootCandidate;
        }

        public static string GetRootDirectory(string mapPath)
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(mapPath));
            if (string.Equals(Path.GetFileName(directory), "Maps", StringComparison.OrdinalIgnoreCase))
                return Directory.GetParent(directory).FullName;
            return directory;
        }

        public static List<Point> ParseNodes(string value)
        {
            List<Point> points = new List<Point>();
            MatchCollection matches = Regex.Matches(value, @"\[\s*(-?\d+)\s*;\s*(-?\d+)\s*\]");
            for (int i = 0; i < matches.Count; i++)
                points.Add(new Point(int.Parse(matches[i].Groups[1].Value), int.Parse(matches[i].Groups[2].Value)));
            return points;
        }

        public static Color ParseColor(string value, Color defaultColor)
        {
            if (string.IsNullOrWhiteSpace(value)) return defaultColor;
            value = value.Trim();
            if (value.StartsWith("cl", StringComparison.OrdinalIgnoreCase))
            {
                switch (value.Substring(2).ToLowerInvariant())
                {
                    case "teal": return Color.Teal;
                    case "lime": return Color.Lime;
                    case "white": return Color.White;
                    case "black": return Color.Black;
                    case "yellow": return Color.Yellow;
                    case "silver": return Color.Silver;
                    case "red": return Color.Red;
                    case "green": return Color.Green;
                    case "blue": return Color.Blue;
                    case "gray": return Color.Gray;
                    case "transparent": return Color.Transparent;
                    default: return defaultColor;
                }
            }
            try
            {
                int color = value.StartsWith("$") ? Convert.ToInt32(value.Substring(1), 16) : int.Parse(value);
                return Color.FromArgb(color & 255, (color >> 8) & 255, (color >> 16) & 255);
            }
            catch { return defaultColor; }
        }

        private static string ToDelphiColor(Color color)
        {
            int value = color.R | (color.G << 8) | (color.B << 16);
            return "$" + value.ToString("X8", CultureInfo.InvariantCulture);
        }

        private static void ParseFont(string value, MapLabel label)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            string[] parts = value.Split(',');
            if (parts.Length > 0 && parts[0].Trim().Length > 0) label.FontName = parts[0].Trim();
            float size;
            if (parts.Length > 1 && float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out size)) label.FontSize = size;
            for (int i = 2; i < parts.Length; i++) if (string.Equals(parts[i].Trim(), "B", StringComparison.OrdinalIgnoreCase)) label.Bold = true;
            if (parts.Length > 4) label.ForeColor = ParseColor(parts[4], label.ForeColor);
        }
    }
}

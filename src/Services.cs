using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Management;
using System.Net;
using System.Net.Mail;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FPingerSharp
{
    public sealed class CustomDeviceType
    {
        public CustomDeviceType()
        {
            Name = "";
            IconPath = "";
        }

        public int Id { get; set; }
        public string Name { get; set; }
        public string IconPath { get; set; }
        public int Group { get; set; }
        public int PollMode { get; set; }

        public CustomDeviceType Clone()
        {
            return new CustomDeviceType { Id = Id, Name = Name, IconPath = IconPath, Group = Group, PollMode = PollMode };
        }
    }

    public sealed class AppSettings
    {
        public AppSettings()
        {
            CheckIntervalSeconds = 60;
            TimeoutMilliseconds = 3000;
            MaxParallelChecks = 8;
            FailureThreshold = 2;
            RecoveryThreshold = 1;
            NotificationCooldownSeconds = 300;
            SoundEnabled = true;
            TrayNotifications = true;
            SmtpEnabled = false;
            SmtpServer = "";
            SmtpPort = 25;
            SmtpEnableSsl = false;
            SmtpUserName = "";
            SmtpPassword = "";
            SmtpPasswordProtected = "";
            MailFrom = "";
            MailTo = "";
            ShowHints = true;
            RecentMaps = new List<string>();
            ExternalCommands = new List<ExternalCommandSetting>();
            EventCommandEnabled = false;
            EventCommandApplication = "";
            EventCommandArguments = "";
            EventRetentionDays = 30;
            ScanPortList = new List<int> { 80, 443, 445, 3389, 22, 23, 21, 25, 110, 1433, 3306, 8080 };
            NotificationHeader = "[FPingerSharp] %Name% %State%";
            NotificationBody = "设备 %Name% (%Address%) 状态变化：%State%\r\n详情：%Status%\r\n时间：%Time%";
            NotificationHtml = "<b>[FPingerSharp]</b> %Name% %State%<br/>%Status%<br/>%Time%";
            UseHtmlNotifications = false;
            DeviceTypes = new List<DeviceTypeConfigItem>();
            CustomDeviceTypes = new List<CustomDeviceType>();
            PrintSettings = new PrintSettings { Landscape = false, FitToPage = true, Copies = 1, SelectedAreaOnly = false, ShowBackground = true, ShowBorder = false, UniformLineColor = false };
        }

        public int CheckIntervalSeconds { get; set; }
        public int TimeoutMilliseconds { get; set; }
        public int MaxParallelChecks { get; set; }
        public int FailureThreshold { get; set; }
        public int RecoveryThreshold { get; set; }
        public int NotificationCooldownSeconds { get; set; }
        public bool SoundEnabled { get; set; }
        public bool TrayNotifications { get; set; }
        public bool SmtpEnabled { get; set; }
        public string SmtpServer { get; set; }
        public int SmtpPort { get; set; }
        public bool SmtpEnableSsl { get; set; }
        public string SmtpUserName { get; set; }
        [XmlIgnore]
        public string SmtpPassword { get; set; }
        public string SmtpPasswordProtected { get; set; }
        public string MailFrom { get; set; }
        public string MailTo { get; set; }
        public bool ShowHints { get; set; }
        public List<string> RecentMaps { get; set; }
        public List<ExternalCommandSetting> ExternalCommands { get; set; }
        public bool EventCommandEnabled { get; set; }
        public string EventCommandApplication { get; set; }
        public string EventCommandArguments { get; set; }
        public int EventRetentionDays { get; set; }
        public List<int> ScanPortList { get; set; }
        public string NotificationHeader { get; set; }
        public string NotificationBody { get; set; }
        public string NotificationHtml { get; set; }
        public bool UseHtmlNotifications { get; set; }
        public List<DeviceTypeConfigItem> DeviceTypes { get; set; }
        public List<CustomDeviceType> CustomDeviceTypes { get; set; }
        public PrintSettings PrintSettings { get; set; }

        public static string SettingsDirectory
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FPingerSharp"); }
        }

        private static string SettingsPath
        {
            get { return Path.Combine(SettingsDirectory, "settings.xml"); }
        }

        public static string EventLogPath
        {
            get { return Path.Combine(SettingsDirectory, "events.log"); }
        }

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                    using (FileStream stream = File.OpenRead(SettingsPath))
                    {
                        AppSettings settings = (AppSettings)serializer.Deserialize(stream);
                        if (!string.IsNullOrEmpty(settings.SmtpPasswordProtected))
                        {
                            try
                            {
                                byte[] data = ProtectedData.Unprotect(Convert.FromBase64String(settings.SmtpPasswordProtected), null, DataProtectionScope.CurrentUser);
                                settings.SmtpPassword = Encoding.UTF8.GetString(data);
                            }
                            catch { settings.SmtpPassword = ""; }
                        }
                        if (settings.RecentMaps == null) settings.RecentMaps = new List<string>();
                        if (settings.ExternalCommands == null) settings.ExternalCommands = new List<ExternalCommandSetting>();
                        if (settings.CustomDeviceTypes == null) settings.CustomDeviceTypes = new List<CustomDeviceType>();
                        if (settings.EventRetentionDays <= 0) settings.EventRetentionDays = 30;
                        return settings;
                    }
                }
            }
            catch { }
            return new AppSettings();
        }

        public void Save()
        {
            Directory.CreateDirectory(SettingsDirectory);
            if (!string.IsNullOrEmpty(SmtpPassword))
            {
                byte[] data = ProtectedData.Protect(Encoding.UTF8.GetBytes(SmtpPassword), null, DataProtectionScope.CurrentUser);
                SmtpPasswordProtected = Convert.ToBase64String(data);
            }
            else SmtpPasswordProtected = "";
            XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
            using (FileStream stream = File.Create(SettingsPath)) serializer.Serialize(stream, this);
        }

        public void CopyTo(AppSettings other)
        {
            other.CheckIntervalSeconds = CheckIntervalSeconds;
            other.TimeoutMilliseconds = TimeoutMilliseconds;
            other.MaxParallelChecks = MaxParallelChecks;
            other.FailureThreshold = FailureThreshold;
            other.RecoveryThreshold = RecoveryThreshold;
            other.NotificationCooldownSeconds = NotificationCooldownSeconds;
            other.SoundEnabled = SoundEnabled;
            other.TrayNotifications = TrayNotifications;
            other.SmtpEnabled = SmtpEnabled;
            other.SmtpServer = SmtpServer;
            other.SmtpPort = SmtpPort;
            other.SmtpEnableSsl = SmtpEnableSsl;
            other.SmtpUserName = SmtpUserName;
            other.SmtpPassword = SmtpPassword;
            other.MailFrom = MailFrom;
            other.MailTo = MailTo;
            other.ShowHints = ShowHints;
            other.RecentMaps = RecentMaps == null ? new List<string>() : new List<string>(RecentMaps);
            other.ExternalCommands = new List<ExternalCommandSetting>();
            if (ExternalCommands != null)
                for (int i = 0; i < ExternalCommands.Count; i++) other.ExternalCommands.Add(ExternalCommands[i].Clone());
            other.EventCommandEnabled = EventCommandEnabled;
            other.EventCommandApplication = EventCommandApplication;
            other.EventCommandArguments = EventCommandArguments;
            other.EventRetentionDays = EventRetentionDays;
            other.CustomDeviceTypes = new List<CustomDeviceType>();
            if (CustomDeviceTypes != null)
                for (int i = 0; i < CustomDeviceTypes.Count; i++) other.CustomDeviceTypes.Add(CustomDeviceTypes[i].Clone());
        }
    }

    public sealed class NotificationService
    {
        private readonly string resourceRoot;
        private static readonly object eventLogSync = new object();

        public NotificationService(string resourceRoot)
        {
            this.resourceRoot = resourceRoot;
        }

        public bool Notify(DeviceNode device, DeviceState previous, AppSettings settings)
        {
            if (previous == DeviceState.Unknown || previous == DeviceState.Paused) return false;
            DateTime now = DateTime.UtcNow;
            if (device.LastNotificationUtc != DateTime.MinValue && (now - device.LastNotificationUtc).TotalSeconds < settings.NotificationCooldownSeconds) return false;
            device.LastNotificationUtc = now;
            if (settings.SoundEnabled)
            {
                string file = device.State == DeviceState.Offline ? "Notify1.wav" : "Notify2.wav";
                string path = Path.Combine(Path.Combine(resourceRoot, "Sounds"), file);
                if (File.Exists(path))
                {
                    try
                    {
                        System.Media.SoundPlayer player = new System.Media.SoundPlayer(path);
                        player.Play();
                    }
                    catch { }
                }
            }
            if (settings.EventCommandEnabled && !string.IsNullOrWhiteSpace(settings.EventCommandApplication))
            {
                ExternalCommandSetting command = new ExternalCommandSetting
                {
                    Name = "状态事件命令",
                    Application = settings.EventCommandApplication,
                    Arguments = settings.EventCommandArguments
                };
                Task.Run(delegate()
                {
                    try { ExternalCommandService.Run(command, device); }
                    catch (Exception ex) { AppendEvent("事件命令执行失败：" + ex.Message); }
                });
            }
            if (settings.SmtpEnabled && (device.State == DeviceState.Online || device.State == DeviceState.Offline))
                Task.Run(delegate() { SendMail(device, settings); });
            return true;
        }

        public static void SendTestMail(AppSettings settings)
        {
            DeviceNode test = new DeviceNode();
            test.Name = "测试消息";
            test.Address = "SMTP 配置测试";
            test.State = DeviceState.Online;
            test.StatusText = "这是一封 FPingerSharp 测试邮件。";
            SendMail(test, settings, true);
        }

        private static void SendMail(DeviceNode device, AppSettings settings)
        {
            SendMail(device, settings, false);
        }

        private static void SendMail(DeviceNode device, AppSettings settings, bool throwOnError)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(settings.SmtpServer) || string.IsNullOrWhiteSpace(settings.MailFrom) || string.IsNullOrWhiteSpace(settings.MailTo))
                {
                    if (throwOnError) throw new InvalidOperationException("SMTP 服务器、发件人和收件人不能为空。");
                    return;
                }
                using (MailMessage message = new MailMessage())
                {
                    message.From = new MailAddress(settings.MailFrom);
                    string[] recipients = settings.MailTo.Split(new char[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < recipients.Length; i++) message.To.Add(recipients[i].Trim());
                    message.Subject = "[FPingerSharp] " + device.Name + " " + device.StateText;
                    message.Body = "设备：" + device.Name + "\r\n地址：" + device.Address + "\r\n状态：" + device.StateText + "\r\n时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n详情：" + device.StatusText;
                    message.BodyEncoding = Encoding.UTF8;
                    message.SubjectEncoding = Encoding.UTF8;
                    using (SmtpClient client = new SmtpClient(settings.SmtpServer, settings.SmtpPort))
                    {
                        client.EnableSsl = settings.SmtpEnableSsl;
                        if (!string.IsNullOrWhiteSpace(settings.SmtpUserName))
                            client.Credentials = new NetworkCredential(settings.SmtpUserName, settings.SmtpPassword);
                        client.Send(message);
                    }
                }
            }
            catch (Exception ex)
            {
                AppendEvent("邮件发送失败：" + ex.Message);
                if (throwOnError) throw;
            }
        }

        public static void AppendEvent(string text)
        {
            try
            {
                lock (eventLogSync)
                {
                    Directory.CreateDirectory(AppSettings.SettingsDirectory);
                    RotateLogFile(AppSettings.EventLogPath, 2L * 1024L * 1024L);
                    File.AppendAllText(AppSettings.EventLogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + text + Environment.NewLine, Encoding.UTF8);
                }
            }
            catch { }
        }

        public static void RotateLogFile(string path, long maximumBytes)
        {
            if (!File.Exists(path) || new FileInfo(path).Length < maximumBytes) return;
            string backup = path + ".1";
            if (File.Exists(backup)) File.Delete(backup);
            File.Move(path, backup);
        }
    }

    public static class ReportExporter
    {
        public static void ExportHtml(NetworkMap map, string path)
        {
            StringBuilder html = new StringBuilder();
            int online = 0, offline = 0;
            for (int i = 0; i < map.Devices.Count; i++)
            {
                if (map.Devices[i].State == DeviceState.Online) online++;
                else if (map.Devices[i].State == DeviceState.Offline) offline++;
            }
            List<HistoryEntry> history = HistoryService.ReadEntries(map.FilePath, null, 24);
            html.AppendLine("<!DOCTYPE html><html lang=\"zh-CN\"><head><meta charset=\"utf-8\"><title>FPingerSharp 网络状态报告</title>");
            html.AppendLine("<style>body{font-family:'Microsoft YaHei',sans-serif;margin:28px;background:#f5f7fa;color:#263238}.cards{display:flex;gap:12px;margin:16px 0}.card{background:white;border-radius:8px;padding:14px 22px;box-shadow:0 1px 4px #ccd4da;font-size:20px}table{border-collapse:collapse;width:100%;background:white;font-size:13px}th,td{padding:9px;border:1px solid #d8dee4;text-align:left}th{background:#e9eef2;position:sticky;top:0}.on{color:#16813a;font-weight:bold}.off{color:#c62828;font-weight:bold}.unknown{color:#777}</style></head><body>");
            html.AppendLine("<h1>FPingerSharp 网络状态报告</h1><p>生成时间：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "　历史统计范围：最近 24 小时</p>");
            html.AppendLine("<div class=\"cards\"><div class=\"card\">设备 " + map.Devices.Count + "</div><div class=\"card on\">在线 " + online + "</div><div class=\"card off\">离线 " + offline + "</div></div>");
            html.AppendLine("<table><tr><th>设备</th><th>地址</th><th>检测方式</th><th>状态</th><th>响应</th><th>24小时在线率</th><th>平均/峰值</th><th>故障次数</th><th>最后检测</th><th>详情</th></tr>");
            for (int i = 0; i < map.Devices.Count; i++)
            {
                DeviceNode device = map.Devices[i];
                List<HistoryEntry> deviceHistory = history.FindAll(delegate(HistoryEntry entry) { return entry.DeviceId == device.Id; });
                HistorySummary summary = HistoryService.Summarize(deviceHistory);
                string css = device.State == DeviceState.Online ? "on" : device.State == DeviceState.Offline ? "off" : "unknown";
                html.AppendLine("<tr><td>" + Enc(device.Name) + "</td><td>" + Enc(device.Address) + "</td><td>" + Enc(device.MethodText) + "</td><td class=\"" + css + "\">" + Enc(device.StateText) + "</td><td>" + (device.LastRoundTripMs >= 0 ? device.LastRoundTripMs + " ms" : "-") + "</td><td>" + (deviceHistory.Count > 0 ? summary.Availability.ToString("F2") + "%" : "-") + "</td><td>" + (deviceHistory.Count > 0 ? summary.AverageMs.ToString("F1") + " / " + summary.MaximumMs + " ms" : "-") + "</td><td>" + (deviceHistory.Count > 0 ? summary.Outages.ToString() : "-") + "</td><td>" + (device.LastChecked == DateTime.MinValue ? "-" : device.LastChecked.ToString("yyyy-MM-dd HH:mm:ss")) + "</td><td>" + Enc(device.StatusText) + "</td></tr>");
            }
            html.AppendLine("</table></body></html>");
            File.WriteAllText(path, html.ToString(), new UTF8Encoding(true));
        }

        private static string Enc(string value)
        {
            return WebUtility.HtmlEncode(value ?? "");
        }
    }

    public static class InventoryCollector
    {
        public static string CollectLocal(string outputDirectory)
        {
            Directory.CreateDirectory(outputDirectory);
            StringBuilder text = new StringBuilder();
            text.AppendLine("[DateTime]").AppendLine(" DateTime=" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            text.AppendLine("[General]");
            text.AppendLine(" UserName=" + Environment.UserName);
            text.AppendLine(" HostName=" + Environment.MachineName);
            text.AppendLine(" WindowsName=" + Clean(WmiScalar("Win32_OperatingSystem", "Caption")));
            text.AppendLine(" WindowsSP=" + Clean(WmiScalar("Win32_OperatingSystem", "CSDVersion")));

            List<string> addresses = new List<string>();
            List<string> macs = new List<string>();
            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            for (int i = 0; i < interfaces.Length; i++)
            {
                NetworkInterface adapter = interfaces[i];
                if (adapter.OperationalStatus != OperationalStatus.Up || adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                string mac = adapter.GetPhysicalAddress().ToString();
                if (mac.Length == 12) macs.Add(string.Join("-", EnumerableChunk(mac)));
                UnicastIPAddressInformationCollection unicast = adapter.GetIPProperties().UnicastAddresses;
                for (int j = 0; j < unicast.Count; j++)
                    if (unicast[j].Address.AddressFamily == AddressFamily.InterNetwork) addresses.Add(unicast[j].Address.ToString());
            }
            text.AppendLine(" IPAddresses=" + string.Join(";", addresses.ToArray()));
            text.AppendLine(" MACAddresses=" + string.Join(";", macs.ToArray()));

            text.AppendLine("[Processor]");
            text.AppendLine(" Name=" + Clean(WmiScalar("Win32_Processor", "Name")));
            text.AppendLine(" Speed=" + Clean(WmiScalar("Win32_Processor", "MaxClockSpeed")));
            text.AppendLine(" Count=" + Environment.ProcessorCount);
            text.AppendLine(" MemoryBytes=" + Clean(WmiScalar("Win32_ComputerSystem", "TotalPhysicalMemory")));

            DriveInfo[] drives = DriveInfo.GetDrives();
            int driveIndex = 0;
            for (int i = 0; i < drives.Length; i++)
            {
                if (!drives[i].IsReady || drives[i].DriveType != DriveType.Fixed) continue;
                text.AppendLine("[Drive" + driveIndex + "]");
                text.AppendLine(" Drive=" + drives[i].Name.TrimEnd('\\', ':'));
                text.AppendLine(" Type=Fixed");
                text.AppendLine(" Size=" + drives[i].TotalSize);
                text.AppendLine(" Free=" + drives[i].AvailableFreeSpace);
                text.AppendLine(" FileSystem=" + drives[i].DriveFormat);
                driveIndex++;
            }

            int hardware = 0;
            hardware = AppendWmiHardware(text, hardware, "Win32_VideoController", "Display", "Name");
            hardware = AppendWmiHardware(text, hardware, "Win32_DiskDrive", "DiskDrive", "Model");
            hardware = AppendWmiHardware(text, hardware, "Win32_NetworkAdapter", "Net", "Name");

            int software = 0;
            software = AppendRegistrySoftware(text, software, RegistryView.Registry64);
            software = AppendRegistrySoftware(text, software, RegistryView.Registry32);

            string path = Path.Combine(outputDirectory, Environment.MachineName + ".ini");
            File.WriteAllText(path, text.ToString(), Encoding.Default);
            return path;
        }

        private static int AppendWmiHardware(StringBuilder text, int index, string wmiClass, string category, string property)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT " + property + " FROM " + wmiClass))
                using (ManagementObjectCollection results = searcher.Get())
                    foreach (ManagementObject item in results)
                    {
                        string value = Clean(Convert.ToString(item[property]));
                        if (value.Length == 0) continue;
                        text.AppendLine("[HW" + index + "]").AppendLine(" Class=" + category).AppendLine(" Name=" + value);
                        index++;
                    }
            }
            catch { }
            return index;
        }

        private static int AppendRegistrySoftware(StringBuilder text, int index, RegistryView view)
        {
            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
                using (RegistryKey uninstall = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"))
                {
                    if (uninstall == null) return index;
                    string[] names = uninstall.GetSubKeyNames();
                    for (int i = 0; i < names.Length; i++)
                        using (RegistryKey key = uninstall.OpenSubKey(names[i]))
                        {
                            string name = Clean(Convert.ToString(key.GetValue("DisplayName", "")));
                            if (name.Length == 0) continue;
                            text.AppendLine("[SW" + index + "]").AppendLine(" Name=" + name);
                            text.AppendLine(" Version=" + Clean(Convert.ToString(key.GetValue("DisplayVersion", ""))));
                            text.AppendLine(" Developer=" + Clean(Convert.ToString(key.GetValue("Publisher", ""))));
                            index++;
                        }
                }
            }
            catch { }
            return index;
        }

        private static IEnumerable<string> EnumerableChunk(string value)
        {
            for (int i = 0; i < value.Length; i += 2) yield return value.Substring(i, 2);
        }

        private static string WmiScalar(string wmiClass, string property)
        {
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher("SELECT " + property + " FROM " + wmiClass))
                using (ManagementObjectCollection results = searcher.Get())
                    foreach (ManagementObject item in results) return Convert.ToString(item[property]);
            }
            catch { }
            return "";
        }

        private static string Clean(string value)
        {
            return (value ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        }
    }

    public static class SelfTest
    {
        private sealed class MapControlProbe : MapControl
        {
            public void TestDrag(Point from, Point to)
            {
                OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, from.X, from.Y, 0));
                OnMouseMove(new MouseEventArgs(MouseButtons.Left, 1, to.X, to.Y, 0));
                OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, to.X, to.Y, 0));
            }
        }

        public static string Run(string baseDirectory)
        {
            StringBuilder log = new StringBuilder();
            try { File.Delete(Path.Combine(baseDirectory, "selftest-progress.txt")); } catch { }
            string mapPath = Path.Combine(baseDirectory, @"Maps\Demo.map");
            Require(File.Exists(mapPath), "找不到演示地图");
            NetworkMap map = LegacyMap.Load(mapPath);
            Require(map.Devices.Count == 37, "旧地图设备数量不正确：" + map.Devices.Count);
            Require(map.Lines.Count >= 10, "旧地图连线读取失败");
            log.AppendLine("PASS 旧 MAP：37 个节点，" + map.Lines.Count + " 条连线");

            string tempMap = Path.Combine(Path.GetTempPath(), "FPingerSharp-" + Guid.NewGuid().ToString("N") + ".map");
            string tempFile = Path.GetTempFileName();
            TcpListener listener = null;
            try
            {
                LegacyMap.Save(map, tempMap);
                NetworkMap reloaded = LegacyMap.Load(tempMap, Path.Combine(baseDirectory, "FPinger.ini"));
                Require(reloaded.Devices.Count == map.Devices.Count, "MAP 保存后设备数量变化");
                Require(reloaded.Lines.Count == map.Lines.Count, "MAP 保存后连线数量变化");
                log.AppendLine("PASS MAP 保存并重新加载");

                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                DeviceNode tcp = new DeviceNode { Address = "127.0.0.1", Method = MonitorMethod.Tcp, Port = port };
                ProbeResult tcpResult = MonitorEngine.ProbeDeviceAsync(tcp, 2000).GetAwaiter().GetResult();
                Require(tcpResult.State == DeviceState.Online, "TCP 探测失败：" + tcpResult.Message);
                log.AppendLine("PASS TCP 真实连接探测");

                DeviceNode icmp = new DeviceNode { Address = "127.0.0.1", Method = MonitorMethod.Icmp };
                ProbeResult pingResult = MonitorEngine.ProbeDeviceAsync(icmp, 2000).GetAwaiter().GetResult();
                Require(pingResult.State == DeviceState.Online, "ICMP 探测失败：" + pingResult.Message);
                log.AppendLine("PASS ICMP 本机探测");

                NetworkMap monitorMap = new NetworkMap();
                DeviceNode monitored = new DeviceNode { Address = "127.0.0.1", Method = MonitorMethod.Tcp, Port = port };
                monitorMap.Devices.Add(monitored);
                MonitorEngine engine = new MonitorEngine(monitorMap);
                engine.ConfigureLimits(2, 2, 1);
                engine.CheckDeviceAsync(monitored).GetAwaiter().GetResult();
                Require(monitored.State == DeviceState.Online, "防抖测试初始在线状态失败");
                listener.Stop();
                listener = null;
                engine.CheckDeviceAsync(monitored).GetAwaiter().GetResult();
                Require(monitored.State == DeviceState.Online, "一次失败不应立即确认离线");
                engine.CheckDeviceAsync(monitored).GetAwaiter().GetResult();
                Require(monitored.State == DeviceState.Offline, "连续失败后未确认离线");
                engine.CancelPending();
                log.AppendLine("PASS 连续失败确认防抖");

                DeviceNode file = new DeviceNode { Address = tempFile, Method = MonitorMethod.FileExists };
                Require(MonitorEngine.ProbeDeviceAsync(file, 2000).GetAwaiter().GetResult().State == DeviceState.Online, "文件存在探测失败");
                DeviceNode folder = new DeviceNode { Address = baseDirectory, Method = MonitorMethod.FolderExists };
                Require(MonitorEngine.ProbeDeviceAsync(folder, 2000).GetAwaiter().GetResult().State == DeviceState.Online, "目录存在探测失败");
                log.AppendLine("PASS 文件与目录探测");

                MapControlProbe dragCanvas = new MapControlProbe();
                dragCanvas.Map = map;
                Require(dragCanvas.UseModernIcons, "新版 PNG 图标不是默认选项");
                for (int i = 0; i < map.Devices.Count; i++)
                    Require(File.Exists(ModernIcons.GetPath(map, map.Devices[i])), "设备缺少新版 PNG 图标：" + map.Devices[i].Name);
                log.AppendLine("PASS 默认优先使用新版 PNG 图标");

                int boundLines = 0;
                for (int i = 0; i < map.Lines.Count; i++)
                    if (map.FindById(map.Lines[i].FirstDeviceId) != null && map.FindById(map.Lines[i].SecondDeviceId) != null) boundLines++;
                Require(boundLines == map.Lines.Count, "旧地图连线端点自动绑定不完整：" + boundLines + "/" + map.Lines.Count);
                log.AppendLine("PASS 旧地图连线端点自动绑定：" + boundLines + " 条");

                DeviceNode dragged = map.Devices[0];
                Point original = dragged.Location;
                dragCanvas.Zoom = 1.75f;
                Point from = dragCanvas.MapToClient(dragged.Center);
                Point target = new Point(dragged.Center.X + 65, dragged.Center.Y + 35);
                Point to = dragCanvas.MapToClient(target);
                dragCanvas.TestDrag(from, to);
                Require(dragged.Location != original, "缩放状态下设备无法自由拖动");
                int synchronizedLines = 0;
                for (int i = 0; i < map.Lines.Count; i++)
                {
                    MapLine line = map.Lines[i];
                    if (line.FirstDeviceId == dragged.Id)
                    {
                        Require(line.Nodes[0] == dragged.Center, "缩放拖动后连线起点未跟随设备");
                        synchronizedLines++;
                    }
                    if (line.SecondDeviceId == dragged.Id)
                    {
                        Require(line.Nodes[line.Nodes.Count - 1] == dragged.Center, "缩放拖动后连线终点未跟随设备");
                        synchronizedLines++;
                    }
                }
                Require(synchronizedLines > 0, "测试设备没有可验证的连线");
                dragCanvas.Zoom = 0.5f;
                dragCanvas.Zoom = 2f;
                for (int i = 0; i < map.Lines.Count; i++)
                {
                    MapLine line = map.Lines[i];
                    if (line.FirstDeviceId == dragged.Id) Require(line.Nodes[0] == dragged.Center, "再次缩放后连线起点偏离设备");
                    if (line.SecondDeviceId == dragged.Id) Require(line.Nodes[line.Nodes.Count - 1] == dragged.Center, "再次缩放后连线终点偏离设备");
                }
                LegacyMap.Save(map, tempMap);
                NetworkMap boundReload = LegacyMap.Load(tempMap, Path.Combine(baseDirectory, "FPinger.ini"));
                for (int i = 0; i < boundReload.Lines.Count; i++)
                    Require(boundReload.FindById(boundReload.Lines[i].FirstDeviceId) != null && boundReload.FindById(boundReload.Lines[i].SecondDeviceId) != null, "连线设备绑定保存失败");
                dragCanvas.Dispose();
                log.AppendLine("PASS 默认自由拖动及缩放连线同步：" + synchronizedLines + " 个端点");
                log.AppendLine("PASS 连线设备绑定保存与重载");

                System.Collections.Generic.List<string> csv = CsvDeviceImporter.ParseLine("\"核心,服务器\",192.168.1.10,tcp,443");
                Require(csv.Count == 4 && csv[0] == "核心,服务器" && csv[3] == "443", "CSV 引号解析失败");
                log.AppendLine("PASS CSV 批量导入解析");

                System.Collections.Generic.List<IPAddress> scanned = NetworkScanner.ParseAddresses("192.168.1.10-12", "");
                Require(scanned.Count == 3 && scanned[0].ToString() == "192.168.1.10" && scanned[2].ToString() == "192.168.1.12", "IP 尾段范围解析失败");
                Require(NetworkScanner.ParseAddresses("10.0.0.0/30", "").Count == 4, "CIDR 网段解析失败");
                Require(NetworkScanner.ParsePorts("80,443,80;3389").Count == 3, "扫描端口解析或去重失败");
                log.AppendLine("PASS 网段、CIDR 与扫描端口解析");

                NetworkMap editing = new NetworkMap();
                editing.RootDirectory = baseDirectory;
                editing.Author = "专项自测";
                for (int i = 0; i < 3; i++)
                {
                    DeviceNode device = new DeviceNode { Id = i, Group = i == 0 ? 1 : 4, Name = "N" + i, Address = "127.0.0." + (i + 1), Location = new Point(50 + i * 120, 60 + i * 30) };
                    editing.Devices.Add(device);
                }
                MapLine editableLine = new MapLine();
                editableLine.FirstDeviceId = 0;
                editableLine.SecondDeviceId = 1;
                editableLine.Nodes.Add(editing.Devices[0].Center);
                editableLine.Nodes.Add(new Point(180, 180));
                editableLine.Nodes.Add(editing.Devices[1].Center);
                editableLine.LineType = "Cat6";
                editableLine.LengthMeters = 12.5;
                editableLine.CablingDate = "2026-12-18";
                editableLine.Hint = "测试线路";
                editableLine.UseCustomStyle = true;
                editableLine.Style = System.Drawing.Drawing2D.DashStyle.DashDot;
                editableLine.Thickness = 3.5f;
                editableLine.BorderThickness = 1;
                editing.Lines.Add(editableLine);
                MapLabel editableLabel = new MapLabel { Text = "测试标签", Location = new Point(220, 35), AutoSize = false, Size = new Size(160, 60), ShowBorder = true, BorderThickness = 2, TextAlignment = ContentAlignment.BottomRight, BackColor = Color.FromArgb(180, Color.White) };
                editing.Labels.Add(editableLabel);

                MapControlProbe editCanvas = new MapControlProbe();
                editCanvas.Size = new Size(800, 600);
                editCanvas.Map = editing;
                editCanvas.TestDrag(editCanvas.MapToClient(new Point(0, 0)), editCanvas.MapToClient(new Point(390, 210)));
                Require(editCanvas.SelectedDevices.Count == 3 && editCanvas.SelectedLabels.Count == 1 && editCanvas.SelectedLines.Count == 1, "框选未覆盖设备、标签和连线");
                Point secondBefore = editing.Devices[1].Location;
                Point thirdBefore = editing.Devices[2].Location;
                Point labelBefore = editableLabel.Location;
                editCanvas.TestDrag(editCanvas.MapToClient(editing.Devices[0].Center), editCanvas.MapToClient(new Point(editing.Devices[0].Center.X + 30, editing.Devices[0].Center.Y + 20)));
                Require(editing.Devices[1].Location != secondBefore && editing.Devices[2].Location != thirdBefore && editableLabel.Location != labelBefore, "多选对象没有成组拖动");
                Require(editableLine.Nodes[0] == editing.Devices[0].Center && editableLine.Nodes[editableLine.Nodes.Count - 1] == editing.Devices[1].Center, "多选拖动后连线未同步");
                double expectedMiddle = (editing.Devices[0].Center.X + editing.Devices[2].Center.X) / 2.0;
                MapEditing.DistributeDevices(editing, editCanvas.SelectedDevices, true);
                Require(Math.Abs(editing.Devices[1].Center.X - expectedMiddle) <= 1, "水平等间距排列失败");
                MapEditing.AlignDevices(editing, editCanvas.SelectedDevices, "Left");
                Require(editing.Devices[0].Location.X == editing.Devices[1].Location.X && editing.Devices[1].Location.X == editing.Devices[2].Location.X, "左对齐失败");
                MapEditing.StraightenLines(editing, editCanvas.SelectedLines);
                Require(editableLine.Nodes.Count == 2, "连线节点拉直失败");
                editCanvas.Dispose();
                log.AppendLine("PASS 框选、多选拖动、连线同步与对齐排列");

                LegacyMap.Save(editing, tempMap);
                NetworkMap editingReload = LegacyMap.Load(tempMap, Path.Combine(baseDirectory, "FPinger.ini"));
                Require(editingReload.Author == "专项自测", "地图作者保存失败");
                Require(editingReload.Labels.Count == 1 && !editingReload.Labels[0].AutoSize && editingReload.Labels[0].Size == new Size(160, 60) && editingReload.Labels[0].ShowBorder && editingReload.Labels[0].BorderThickness == 2 && editingReload.Labels[0].TextAlignment == ContentAlignment.BottomRight && editingReload.Labels[0].BackColor.A == 180, "标签扩展属性保存失败");
                Require(editingReload.Lines.Count == 1 && editingReload.Lines[0].LineType == "Cat6" && editingReload.Lines[0].LengthMeters == 12.5 && editingReload.Lines[0].Style == System.Drawing.Drawing2D.DashStyle.DashDot && editingReload.Lines[0].Thickness == 3.5f && editingReload.Lines[0].Hint == "测试线路" && editingReload.Lines[0].UseCustomStyle, "折线扩展属性保存失败");
                log.AppendLine("PASS 标签、折线与地图信息保存重载");

                string resolved = DnsAddressCache.ResolveAsync("localhost", System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                IPAddress parsedAddress;
                Require(IPAddress.TryParse(resolved, out parsedAddress) && DnsAddressCache.Count > 0, "DNS 缓存解析失败");
                Require(DnsAddressCache.Clear() > 0 && DnsAddressCache.Count == 0, "DNS 缓存清理失败");
                DeviceNode commandDevice = new DeviceNode { Name = "服务器", Address = "127.0.0.1", Port = 443 };
                Require(ExternalCommandService.Expand("%Name|%Address|%IP|%Port", commandDevice) == "服务器|127.0.0.1|127.0.0.1|443", "外部命令参数替换失败");
                log.AppendLine("PASS DNS 缓存与外部命令参数");

                using (MapControl printCanvas = new MapControl())
                {
                    printCanvas.Map = editingReload;
                    using (System.Drawing.Printing.PrintDocument printDocument = MapPrintService.CreateDocument(editingReload, printCanvas, null))
                        Require(!string.IsNullOrWhiteSpace(printDocument.DocumentName), "打印文档创建失败");
                }
                log.AppendLine("PASS 地图打印文档生成");

                for (int i = 0; i < map.Devices.Count; i++)
                    map.Devices[i].State = i % 3 == 0 ? DeviceState.Online : i % 3 == 1 ? DeviceState.Offline : DeviceState.Unknown;
                MapControl canvas = new MapControl();
                canvas.Map = map;
                using (Bitmap bitmap = canvas.RenderToBitmap())
                {
                    Require(bitmap.Width > 500 && bitmap.Height > 400, "地图导出尺寸异常");
                    bitmap.Save(Path.Combine(baseDirectory, "modern-preview.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                log.AppendLine("PASS 地图图像渲染");
            }
            finally
            {
                if (listener != null) listener.Stop();
                try { File.Delete(tempMap); } catch { }
                try { File.Delete(tempFile); } catch { }
            }
            log.AppendLine("SELFTEST OK");
            return log.ToString();
        }

        private static void Require(bool condition, string message)
        {
            try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "selftest-progress.txt"), DateTime.Now.ToString("HH:mm:ss.fff") + "\t" + condition + "\t" + message + Environment.NewLine, Encoding.UTF8); } catch { }
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}

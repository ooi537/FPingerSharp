using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;

namespace FPingerSharp
{
    public sealed class NetworkScanResult
    {
        public NetworkScanResult()
        {
            OpenPorts = new List<int>();
            HostName = "";
        }
        public string Address { get; set; }
        public string HostName { get; set; }
        public bool Alive { get; set; }
        public long RoundTripMs { get; set; }
        public List<int> OpenPorts { get; set; }
        public string StatusText { get { return OpenPorts.Count > 0 ? "在线，开放 " + OpenPorts.Count + " 个端口" : Alive ? "Ping 在线" : "未发现"; } }
    }

    public sealed class NetworkScanProgress
    {
        public int Completed { get; set; }
        public int Total { get; set; }
        public NetworkScanResult Result { get; set; }
    }

    public static class NetworkScanner
    {
        public static List<IPAddress> ParseAddresses(string startText, string endText)
        {
            string startValue = (startText ?? "").Trim();
            string endValue = (endText ?? "").Trim();
            List<IPAddress> addresses = new List<IPAddress>();
            if (startValue.Length == 0) throw new ArgumentException("请输入起始 IP 地址或网段。");
            if (startValue.Contains("/") && endValue.Length == 0)
            {
                string[] parts = startValue.Split('/');
                int prefix;
                if (parts.Length != 2 || !int.TryParse(parts[1], out prefix) || prefix < 0 || prefix > 32) throw new ArgumentException("CIDR 网段格式不正确。");
                IPAddress network = ParseIPv4(parts[0]);
                uint ip = ToUInt(network);
                uint mask = prefix == 0 ? 0 : uint.MaxValue << (32 - prefix);
                uint first = ip & mask;
                uint last = first | ~mask;
                return Range(first, last);
            }
            if (startValue.Contains("-") && endValue.Length == 0)
            {
                string[] parts = startValue.Split(new char[] { '-' }, 2);
                startValue = parts[0].Trim();
                endValue = parts[1].Trim();
                if (!endValue.Contains("."))
                {
                    int lastDot = startValue.LastIndexOf('.');
                    if (lastDot < 0) throw new ArgumentException("IP 范围格式不正确。");
                    endValue = startValue.Substring(0, lastDot + 1) + endValue;
                }
            }
            IPAddress start = ParseIPv4(startValue);
            if (endValue.Length == 0)
            {
                addresses.Add(start);
                return addresses;
            }
            IPAddress end = ParseIPv4(endValue);
            return Range(ToUInt(start), ToUInt(end));
        }

        private static List<IPAddress> Range(uint first, uint last)
        {
            if (last < first) throw new ArgumentException("结束 IP 不能小于起始 IP。");
            ulong count = (ulong)last - first + 1UL;
            if (count > 4096) throw new ArgumentException("单次最多扫描 4096 个地址，请缩小范围。");
            List<IPAddress> result = new List<IPAddress>((int)count);
            for (ulong value = first; value <= (ulong)last; value++) result.Add(FromUInt((uint)value));
            return result;
        }

        private static IPAddress ParseIPv4(string value)
        {
            IPAddress address;
            if (!IPAddress.TryParse(value, out address) || address.AddressFamily != AddressFamily.InterNetwork)
                throw new ArgumentException("不是有效的 IPv4 地址：" + value);
            return address;
        }

        private static uint ToUInt(IPAddress address)
        {
            byte[] bytes = address.GetAddressBytes();
            return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
        }

        private static IPAddress FromUInt(uint value)
        {
            return new IPAddress(new byte[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value });
        }

        public static List<int> ParsePorts(string text)
        {
            List<int> ports = new List<int>();
            string[] parts = (text ?? "").Split(new char[] { ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                int port;
                if (!int.TryParse(parts[i], out port) || port < 1 || port > 65535) throw new ArgumentException("端口格式不正确：" + parts[i]);
                if (!ports.Contains(port)) ports.Add(port);
            }
            return ports;
        }

        public static async Task ScanAsync(IList<IPAddress> addresses, IList<int> ports, int timeoutMs, bool resolveDns, int parallelism, IProgress<NetworkScanProgress> progress, CancellationToken token)
        {
            int completed = 0;
            using (SemaphoreSlim limiter = new SemaphoreSlim(Math.Max(1, Math.Min(64, parallelism))))
            {
                List<Task> tasks = new List<Task>();
                for (int i = 0; i < addresses.Count; i++)
                {
                    IPAddress address = addresses[i];
                    tasks.Add(Task.Run(async delegate
                    {
                        await limiter.WaitAsync(token);
                        try
                        {
                            NetworkScanResult result = await ScanHost(address, ports, timeoutMs, resolveDns, token);
                            int done = Interlocked.Increment(ref completed);
                            if (progress != null) progress.Report(new NetworkScanProgress { Completed = done, Total = addresses.Count, Result = result.Alive ? result : null });
                        }
                        finally { limiter.Release(); }
                    }, token));
                }
                await Task.WhenAll(tasks.ToArray());
            }
        }

        private static async Task<NetworkScanResult> ScanHost(IPAddress address, IList<int> ports, int timeoutMs, bool resolveDns, CancellationToken token)
        {
            NetworkScanResult result = new NetworkScanResult { Address = address.ToString(), RoundTripMs = -1 };
            Task<PingReply> pingTask = null;
            using (Ping ping = new Ping())
            {
                try { pingTask = ping.SendPingAsync(address, Math.Max(100, timeoutMs)); }
                catch { }
                List<Task<int>> portTasks = new List<Task<int>>();
                for (int i = 0; i < ports.Count; i++) portTasks.Add(ProbePort(address, ports[i], timeoutMs, token));
                if (pingTask != null)
                {
                    try
                    {
                        Task completed = await Task.WhenAny(pingTask, Task.Delay(timeoutMs + 100, token));
                        if (completed == pingTask)
                        {
                            PingReply reply = await pingTask;
                            if (reply.Status == IPStatus.Success)
                            {
                                result.Alive = true;
                                result.RoundTripMs = reply.RoundtripTime;
                            }
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { }
                }
                int[] open = await Task.WhenAll(portTasks.ToArray());
                for (int i = 0; i < open.Length; i++) if (open[i] > 0) result.OpenPorts.Add(open[i]);
            }
            if (result.OpenPorts.Count > 0) result.Alive = true;
            if (resolveDns && result.Alive)
            {
                try
                {
                    Task<IPHostEntry> dns = Dns.GetHostEntryAsync(address);
                    Task completed = await Task.WhenAny(dns, Task.Delay(900, token));
                    if (completed == dns)
                    {
                        IPHostEntry entry = await dns;
                        result.HostName = entry.HostName ?? "";
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch { }
            }
            return result;
        }

        private static async Task<int> ProbePort(IPAddress address, int port, int timeoutMs, CancellationToken token)
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    Task connect = client.ConnectAsync(address, port);
                    Task completed = await Task.WhenAny(connect, Task.Delay(Math.Max(100, timeoutMs), token));
                    if (completed != connect)
                    {
                        token.ThrowIfCancellationRequested();
                        return -1;
                    }
                    await connect;
                    return client.Connected ? port : -1;
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { return -1; }
        }
    }

    public sealed class NetworkScanForm : Form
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
        private CancellationTokenSource cancellation;

        public List<NetworkScanResult> SelectedResults { get; private set; }
        public bool UseDnsNames { get { return resolveDns.Checked; } }
        public bool CreateNewMap { get { return newMap.Checked; } }
        public bool RemoveDnsSuffix { get { return removeSuffix.Checked; } }

        public NetworkScanForm()
        {
            SelectedResults = new List<NetworkScanResult>();
            Text = "扫描网络并添加设备";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(850, 610);
            MinimumSize = new Size(700, 500);
            Font = new Font("Microsoft YaHei UI", 9f);
            Panel options = new Panel { Dock = DockStyle.Top, Height = 150, Padding = new Padding(12) };
            start.SetBounds(75, 15, 145, 27);
            end.SetBounds(285, 15, 145, 27);
            ports.SetBounds(75, 55, 355, 27);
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
            resolveDns.SetBounds(470, 55, 140, 25);
            newMap.Text = "添加到新地图";
            newMap.SetBounds(615, 55, 130, 25);
            removeSuffix.Text = "设备名去除 DNS 后缀";
            removeSuffix.Checked = true;
            removeSuffix.SetBounds(470, 90, 190, 25);
            scanButton.Text = "开始扫描";
            scanButton.SetBounds(470, 112, 100, 30);
            scanButton.Click += StartScan;
            cancelButton.Text = "停止扫描";
            cancelButton.SetBounds(580, 112, 100, 30);
            cancelButton.Enabled = false;
            cancelButton.Click += delegate { if (cancellation != null) cancellation.Cancel(); };
            addButton.Text = "将勾选设备加入地图";
            addButton.SetBounds(12, 112, 170, 30);
            addButton.Enabled = false;
            addButton.Click += AddSelected;
            Button toggle = new Button { Text = "全选 / 全不选", Bounds = new Rectangle(195, 112, 120, 30) };
            toggle.Click += delegate { bool check = results.CheckedItems.Count < results.Items.Count; for (int i = 0; i < results.Items.Count; i++) results.Items[i].Checked = check; };
            options.Controls.Add(new Label { Text = "起始 IP", AutoSize = true, Location = new Point(12, 19) });
            options.Controls.Add(start);
            options.Controls.Add(new Label { Text = "结束 IP", AutoSize = true, Location = new Point(230, 19) });
            options.Controls.Add(end);
            options.Controls.Add(new Label { Text = "超时 ms", AutoSize = true, Location = new Point(470, 19) });
            options.Controls.Add(timeout);
            options.Controls.Add(new Label { Text = "并发", AutoSize = true, Location = new Point(640, 19) });
            options.Controls.Add(parallel);
            options.Controls.Add(new Label { Text = "TCP 端口", AutoSize = true, Location = new Point(12, 59) });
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
            Panel bottom = new Panel { Dock = DockStyle.Bottom, Height = 55 };
            progress.SetBounds(12, 10, 570, 20);
            progress.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            status.Text = "支持 192.168.1.1-254、CIDR，或分别填写起始和结束 IP。";
            status.AutoSize = true;
            status.SetBounds(12, 34, 800, 22);
            bottom.Controls.Add(progress);
            bottom.Controls.Add(status);
            Controls.Add(results);
            Controls.Add(options);
            Controls.Add(bottom);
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
                IPAddress[] addresses = Dns.GetHostAddresses(Dns.GetHostName());
                for (int i = 0; i < addresses.Length; i++)
                    if (addresses[i].AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addresses[i])) return addresses[i].ToString();
            }
            catch { }
            return "";
        }

        private async void StartScan(object sender, EventArgs e)
        {
            List<IPAddress> addresses;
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
            cancellation = new CancellationTokenSource();
            scanButton.Enabled = false;
            cancelButton.Enabled = true;
            start.Enabled = end.Enabled = ports.Enabled = timeout.Enabled = parallel.Enabled = resolveDns.Enabled = false;
            progress.Maximum = addresses.Count;
            progress.Value = 0;
            Progress<NetworkScanProgress> reporter = new Progress<NetworkScanProgress>(delegate(NetworkScanProgress p)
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
}

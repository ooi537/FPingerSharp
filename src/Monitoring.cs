using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace FPingerSharp
{
    public sealed class ProbeResult
    {
        public DeviceState State { get; set; }
        public string Message { get; set; }
        public long RoundTripMs { get; set; }
    }

    public sealed class DeviceCheckedEventArgs : EventArgs
    {
        public DeviceNode Device { get; set; }
        public DeviceState PreviousState { get; set; }
        public bool StateChanged { get; set; }
        public ProbeResult Result { get; set; }
    }

    public sealed class MonitorEngine
    {
        private readonly NetworkMap map;
        private readonly HashSet<DeviceNode> activeChecks = new HashSet<DeviceNode>();
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private SemaphoreSlim throttle = new SemaphoreSlim(8);

        public MonitorEngine(NetworkMap map)
        {
            this.map = map;
            IntervalSeconds = 60;
            TimeoutMilliseconds = 3000;
            FailureThreshold = 2;
            RecoveryThreshold = 1;
            Running = true;
        }

        public int IntervalSeconds { get; set; }
        public int TimeoutMilliseconds { get; set; }
        public int FailureThreshold { get; set; }
        public int RecoveryThreshold { get; set; }
        public bool Running { get; set; }

        public void ConfigureLimits(int maxParallel, int failureThreshold, int recoveryThreshold)
        {
            FailureThreshold = Math.Max(1, failureThreshold);
            RecoveryThreshold = Math.Max(1, recoveryThreshold);
            throttle = new SemaphoreSlim(Math.Max(1, Math.Min(64, maxParallel)));
        }

        public void CancelPending()
        {
            Running = false;
            if (!cancellation.IsCancellationRequested) cancellation.Cancel();
        }
        public event EventHandler<DeviceCheckedEventArgs> DeviceChecked;

        public async Task CheckAllAsync()
        {
            List<DeviceNode> devices = new List<DeviceNode>();
            for (int i = 0; i < map.Devices.Count; i++) devices.Add(map.Devices[i]);
            await RunChecks(devices);
        }

        public async Task CheckDueAsync()
        {
            if (!Running) return;
            DateTime now = DateTime.Now;
            List<DeviceNode> devices = new List<DeviceNode>();
            for (int i = 0; i < map.Devices.Count; i++)
            {
                DeviceNode device = map.Devices[i];
                if (!device.IsPaused && device.Method != MonitorMethod.None && device.NextCheck <= now)
                    devices.Add(device);
            }
            await RunChecks(devices);
        }

        private async Task RunChecks(List<DeviceNode> devices)
        {
            SemaphoreSlim limiter = throttle;
            CancellationToken token = cancellation.Token;
            List<Task> tasks = new List<Task>();
            for (int i = 0; i < devices.Count; i++) tasks.Add(RunThrottled(devices[i], limiter, token));
            await Task.WhenAll(tasks.ToArray());
        }

        private async Task RunThrottled(DeviceNode device, SemaphoreSlim limiter, CancellationToken token)
        {
            bool entered = false;
            try
            {
                await limiter.WaitAsync(token);
                entered = true;
                await CheckDeviceCoreAsync(device, token);
            }
            catch (OperationCanceledException) { }
            finally { if (entered) limiter.Release(); }
        }

        public Task CheckDeviceAsync(DeviceNode device)
        {
            return RunThrottled(device, throttle, cancellation.Token);
        }

        private async Task CheckDeviceCoreAsync(DeviceNode device, CancellationToken token)
        {
            lock (activeChecks)
            {
                if (activeChecks.Contains(device)) return;
                activeChecks.Add(device);
            }

            DeviceState previous = device.State;
            ProbeResult result = null;
            try
            {
                if (device.IsPaused)
                {
                    result = new ProbeResult { State = DeviceState.Paused, Message = "检测已暂停" };
                }
                else
                {
                    device.StatusText = "正在检测...";
                    int timeout = device.TimeoutMilliseconds > 0 ? device.TimeoutMilliseconds : TimeoutMilliseconds;
                    result = await ProbeDeviceAsync(device, timeout, token);
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                result = new ProbeResult { State = DeviceState.Offline, Message = ex.Message };
            }
            finally
            {
                lock (activeChecks) activeChecks.Remove(device);
            }

            if (token.IsCancellationRequested) return;
            if (device.IsPaused)
            {
                device.State = DeviceState.Paused;
            }
            else if (result.State == DeviceState.Online)
            {
                device.ConsecutiveSuccesses++;
                device.ConsecutiveFailures = 0;
                int required = device.RecoveryThreshold > 0 ? device.RecoveryThreshold : RecoveryThreshold;
                if (previous == DeviceState.Offline && device.ConsecutiveSuccesses < required)
                {
                    device.State = DeviceState.Offline;
                    result.Message = "连接已恢复，等待确认（" + device.ConsecutiveSuccesses + "/" + required + "）";
                }
                else device.State = DeviceState.Online;
            }
            else if (result.State == DeviceState.Offline)
            {
                device.ConsecutiveFailures++;
                device.ConsecutiveSuccesses = 0;
                int required = device.FailureThreshold > 0 ? device.FailureThreshold : FailureThreshold;
                if (previous != DeviceState.Offline && device.ConsecutiveFailures < required)
                {
                    device.State = previous == DeviceState.Paused ? DeviceState.Unknown : previous;
                    result.Message = "本次失败，等待确认（" + device.ConsecutiveFailures + "/" + required + "）：" + result.Message;
                }
                else device.State = DeviceState.Offline;
            }
            else device.State = result.State;

            device.StatusText = result.Message ?? "";
            device.LastRoundTripMs = result.State == DeviceState.Online ? result.RoundTripMs : -1;
            device.LastChecked = DateTime.Now;
            int interval = device.CheckIntervalSeconds > 0 ? device.CheckIntervalSeconds : IntervalSeconds;
            device.NextCheck = DateTime.Now.AddSeconds(Math.Max(2, interval));
            UpdateDerivedStates();

            EventHandler<DeviceCheckedEventArgs> handler = DeviceChecked;
            if (handler != null)
            {
                handler(this, new DeviceCheckedEventArgs
                {
                    Device = device,
                    PreviousState = previous,
                    StateChanged = previous != device.State,
                    Result = result
                });
            }
        }

        public void SetPaused(DeviceNode device, bool paused)
        {
            device.IsPaused = paused;
            device.State = paused ? DeviceState.Paused : DeviceState.Unknown;
            device.StatusText = paused ? "检测已暂停" : "等待重新检测";
            device.ConsecutiveFailures = 0;
            device.ConsecutiveSuccesses = 0;
            device.NextCheck = DateTime.MinValue;
        }

        private void UpdateDerivedStates()
        {
            for (int i = 0; i < map.Devices.Count; i++)
            {
                DeviceNode device = map.Devices[i];
                if (device.IsPaused || !string.IsNullOrWhiteSpace(device.Address) || device.BoundDevices.Count == 0) continue;
                int online = 0;
                int offline = 0;
                for (int j = 0; j < device.BoundDevices.Count; j++)
                {
                    DeviceNode bound = map.FindById(device.BoundDevices[j]);
                    if (bound == null) continue;
                    if (bound.State == DeviceState.Online) online++;
                    else if (bound.State == DeviceState.Offline) offline++;
                }
                if (online > 0)
                {
                    device.State = DeviceState.Online;
                    device.StatusText = "关联设备中有 " + online + " 台在线";
                }
                else if (offline > 0)
                {
                    device.State = DeviceState.Offline;
                    device.StatusText = "关联设备均离线";
                }
            }
        }

        public static Task<ProbeResult> ProbeDeviceAsync(DeviceNode device, int timeoutMilliseconds)
        {
            return ProbeDeviceAsync(device, timeoutMilliseconds, CancellationToken.None);
        }

        public static async Task<ProbeResult> ProbeDeviceAsync(DeviceNode device, int timeoutMilliseconds, CancellationToken token)
        {
            timeoutMilliseconds = Math.Max(100, timeoutMilliseconds);
            Stopwatch watch = Stopwatch.StartNew();
            try
            {
                string targetAddress = device.Address;
                if (device.Method == MonitorMethod.Icmp || device.Method == MonitorMethod.Tcp)
                    targetAddress = await DnsAddressCache.ResolveAsync(device.Address, token);
                switch (device.Method)
                {
                    case MonitorMethod.Icmp:
                        using (Ping ping = new Ping())
                        {
                            Task<PingReply> pingTask = ping.SendPingAsync(targetAddress, timeoutMilliseconds);
                            Task completed = await Task.WhenAny(pingTask, Task.Delay(timeoutMilliseconds, token));
                            if (completed != pingTask)
                            {
                                token.ThrowIfCancellationRequested();
                                return Offline("Ping 超时（" + timeoutMilliseconds + " ms）", watch.ElapsedMilliseconds);
                            }
                            PingReply reply = await pingTask;
                            watch.Stop();
                            if (reply.Status == IPStatus.Success)
                                return Online("Ping 正常，" + reply.RoundtripTime + " ms", reply.RoundtripTime);
                            return Offline("Ping 失败：" + reply.Status, watch.ElapsedMilliseconds);
                        }

                    case MonitorMethod.Tcp:
                        using (TcpClient client = new TcpClient())
                        {
                            Task connect = client.ConnectAsync(targetAddress, device.Port);
                            Task completed = await Task.WhenAny(connect, Task.Delay(timeoutMilliseconds, token));
                            if (completed != connect)
                            {
                                token.ThrowIfCancellationRequested();
                                return Offline("TCP 连接超时（" + timeoutMilliseconds + " ms）", watch.ElapsedMilliseconds);
                            }
                            await connect;
                            watch.Stop();
                            return Online("TCP 端口 " + device.Port + " 可连接", watch.ElapsedMilliseconds);
                        }

                    case MonitorMethod.FileExists:
                        {
                            Task<bool> check = Task.Run<bool>(delegate() { return File.Exists(device.Address); });
                            Task completed = await Task.WhenAny(check, Task.Delay(timeoutMilliseconds, token));
                            if (completed != check)
                            {
                                token.ThrowIfCancellationRequested();
                                return Offline("文件检测超时", watch.ElapsedMilliseconds);
                            }
                            bool exists = await check;
                            watch.Stop();
                            return exists ? Online("文件存在", watch.ElapsedMilliseconds) : Offline("文件不存在", watch.ElapsedMilliseconds);
                        }

                    case MonitorMethod.FolderExists:
                        {
                            Task<bool> check = Task.Run<bool>(delegate() { return Directory.Exists(device.Address); });
                            Task completed = await Task.WhenAny(check, Task.Delay(timeoutMilliseconds, token));
                            if (completed != check)
                            {
                                token.ThrowIfCancellationRequested();
                                return Offline("目录检测超时", watch.ElapsedMilliseconds);
                            }
                            bool exists = await check;
                            watch.Stop();
                            return exists ? Online("目录存在", watch.ElapsedMilliseconds) : Offline("目录不存在", watch.ElapsedMilliseconds);
                        }

                    default:
                        return new ProbeResult { State = DeviceState.Unknown, Message = "不执行主动检测" };
                }
            }
            catch (Exception ex)
            {
                watch.Stop();
                return Offline(ex.Message, watch.ElapsedMilliseconds);
            }
        }

        private static ProbeResult Online(string message, long milliseconds)
        {
            return new ProbeResult { State = DeviceState.Online, Message = message, RoundTripMs = milliseconds };
        }

        private static ProbeResult Offline(string message, long milliseconds)
        {
            return new ProbeResult { State = DeviceState.Offline, Message = message, RoundTripMs = milliseconds };
        }
    }
}

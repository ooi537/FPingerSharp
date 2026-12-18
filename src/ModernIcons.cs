using System.Collections.Generic;
using System.IO;

namespace FPingerSharp
{
    public static class ModernIcons
    {
        // 仅登记非默认图标的 Group；其余 Group 统一回退到 Server.png（见 GetPath）。
        private static readonly Dictionary<int, string> groupIcons = new Dictionary<int, string>
        {
            // 路由器
            { 8, "Router.png" }, { 16, "Router.png" }, { 17, "Router.png" }, { 18, "Router.png" },
            { 21, "Router.png" }, { 22, "Router.png" }, { 28, "Router.png" }, { 29, "Router.png" },
            { 30, "Router.png" }, { 35, "Router.png" }, { 36, "Router.png" },
            // 交换机
            { 14, "Switch.png" }, { 15, "Switch.png" }, { 31, "Switch.png" }, { 32, "Switch.png" },
            { 33, "Switch.png" },
            // 防火墙 / 核心交换机
            { 19, "Firewall.png" }, { 34, "Core-Switch.png" }
        };

        public static string GetIconFileName(int group)
        {
            string fileName;
            if (!groupIcons.TryGetValue(group, out fileName)) fileName = "Server.png";
            return fileName;
        }

        public static string GetPath(NetworkMap map, DeviceNode device)
        {
            if (device == null) return "";
            if (!string.IsNullOrEmpty(device.CustomIconPath))
            {
                string customPath = LegacyMap.ResolveResourcePath(map, device.CustomIconPath);
                if (File.Exists(customPath)) return customPath;
            }
            string relative = "Images\\Modern\\" + GetIconFileName(device.Group);
            string path = LegacyMap.ResolveResourcePath(map, relative);
            return File.Exists(path) ? path : "";
        }
    }
}

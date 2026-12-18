using System;
using System.Collections;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed class DeviceListComparer : IComparer
    {
        public int Column { get; set; }
        public bool Ascending { get; set; }

        public DeviceListComparer()
        {
            Ascending = true;
        }

        public int Compare(object x, object y)
        {
            ListViewItem first = x as ListViewItem;
            ListViewItem second = y as ListViewItem;
            DeviceNode a = first == null ? null : first.Tag as DeviceNode;
            DeviceNode b = second == null ? null : second.Tag as DeviceNode;
            if (a == null || b == null) return 0;
            int result = 0;
            switch (Column)
            {
                case 0: result = string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); break;
                case 1: result = string.Compare(a.Address, b.Address, StringComparison.OrdinalIgnoreCase); break;
                case 2: result = string.Compare(a.MethodText, b.MethodText, StringComparison.OrdinalIgnoreCase); break;
                case 3: result = StateRank(a.State).CompareTo(StateRank(b.State)); break;
                case 4: result = a.LastRoundTripMs.CompareTo(b.LastRoundTripMs); break;
                case 5: result = a.LastChecked.CompareTo(b.LastChecked); break;
                case 6: result = string.Compare(a.StatusText, b.StatusText, StringComparison.OrdinalIgnoreCase); break;
            }
            if (result == 0) result = a.Id.CompareTo(b.Id);
            return Ascending ? result : -result;
        }

        private static int StateRank(DeviceState state)
        {
            if (state == DeviceState.Offline) return 0;
            if (state == DeviceState.Online) return 1;
            if (state == DeviceState.Paused) return 2;
            return 3;
        }
    }
}

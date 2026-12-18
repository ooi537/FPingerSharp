using System;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FPingerSharp
{
    public sealed class TraceRouteForm : Form
    {
        private readonly TextBox addressText = new TextBox();
        private readonly Button startButton = new Button();
        private readonly ListView hopsList = new ListView();
        private bool running;
        private bool cancel;

        public TraceRouteForm(string address)
        {
            Text = "TraceRoute";
            Font = new Font("Microsoft YaHei UI", 9f);
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(650, 440);
            MinimumSize = new Size(520, 340);

            FlowLayoutPanel top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 7, 8, 4) };
            top.Controls.Add(new Label { Text = "目标地址", AutoSize = true, Margin = new Padding(3, 7, 3, 3) });
            addressText.Width = 330;
            addressText.Text = address ?? "";
            top.Controls.Add(addressText);
            startButton.Text = "开始";
            startButton.Width = 90;
            startButton.Click += StartClick;
            top.Controls.Add(startButton);

            hopsList.Dock = DockStyle.Fill;
            hopsList.View = View.Details;
            hopsList.FullRowSelect = true;
            hopsList.GridLines = true;
            hopsList.Columns.Add("跳数", 60);
            hopsList.Columns.Add("地址", 250);
            hopsList.Columns.Add("状态 / 延迟", 260);

            Controls.Add(hopsList);
            Controls.Add(top);
        }

        private async void StartClick(object sender, EventArgs e)
        {
            if (running)
            {
                cancel = true;
                return;
            }
            if (string.IsNullOrWhiteSpace(addressText.Text)) return;
            running = true;
            cancel = false;
            startButton.Text = "停止";
            addressText.Enabled = false;
            hopsList.Items.Clear();
            byte[] buffer = new byte[32];
            try
            {
                using (Ping ping = new Ping())
                {
                    for (int ttl = 1; ttl <= 30 && !cancel; ttl++)
                    {
                        string address = "*";
                        string status;
                        try
                        {
                            PingReply reply = await ping.SendPingAsync(addressText.Text.Trim(), 1200, buffer, new PingOptions(ttl, true));
                            if (reply.Address != null) address = reply.Address.ToString();
                            status = reply.Status.ToString();
                            if (reply.Status == IPStatus.Success) status += "，" + reply.RoundtripTime + " ms";
                            AddHop(ttl, address, status);
                            if (reply.Status == IPStatus.Success) break;
                        }
                        catch (Exception ex)
                        {
                            AddHop(ttl, address, ex.Message);
                        }
                    }
                }
            }
            finally
            {
                running = false;
                startButton.Text = "开始";
                addressText.Enabled = true;
            }
        }

        private void AddHop(int ttl, string address, string status)
        {
            ListViewItem item = new ListViewItem(ttl.ToString());
            item.SubItems.Add(address);
            item.SubItems.Add(status);
            hopsList.Items.Add(item);
            item.EnsureVisible();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            cancel = true;
            base.OnFormClosing(e);
        }
    }

    public sealed class InventoryForm : Form
    {
        private sealed class InventoryFile
        {
            public string Path { get; set; }
            public override string ToString() { return System.IO.Path.GetFileNameWithoutExtension(Path); }
        }

        private string currentDirectory;
        private readonly ListBox filesList = new ListBox();
        private readonly ListView detailsList = new ListView();
        private readonly Label pathLabel = new Label();
        private readonly Button collectButton = new Button();

        public InventoryForm(string initialDirectory)
        {
            currentDirectory = initialDirectory;
            Text = "资产清单查看器";
            Font = new Font("Microsoft YaHei UI", 9f);
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(900, 560);
            MinimumSize = new Size(700, 430);

            FlowLayoutPanel toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(8, 7, 8, 4) };
            Button folderButton = new Button { Text = "选择资产目录", Width = 120 };
            folderButton.Click += ChooseDirectory;
            Button refreshButton = new Button { Text = "刷新", Width = 75 };
            refreshButton.Click += delegate { LoadFiles(); };
            collectButton.Text = "采集本机资产";
            collectButton.Width = 120;
            collectButton.Click += CollectLocal;
            toolbar.Controls.Add(folderButton);
            toolbar.Controls.Add(refreshButton);
            toolbar.Controls.Add(collectButton);

            pathLabel.Dock = DockStyle.Top;
            pathLabel.Height = 30;
            pathLabel.Padding = new Padding(10, 6, 5, 3);
            pathLabel.ForeColor = Color.DimGray;

            SplitContainer split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 220 };
            filesList.Dock = DockStyle.Fill;
            filesList.SelectedIndexChanged += FileSelected;
            split.Panel1.Controls.Add(filesList);

            detailsList.Dock = DockStyle.Fill;
            detailsList.View = View.Details;
            detailsList.FullRowSelect = true;
            detailsList.GridLines = true;
            detailsList.Columns.Add("分组", 145);
            detailsList.Columns.Add("字段", 180);
            detailsList.Columns.Add("值", 500);
            split.Panel2.Controls.Add(detailsList);

            Controls.Add(split);
            Controls.Add(pathLabel);
            Controls.Add(toolbar);
            LoadFiles();
        }

        private void ChooseDirectory(object sender, EventArgs e)
        {
            using (FolderBrowserDialog dialog = new FolderBrowserDialog())
            {
                dialog.Description = "选择旧版 FPinger 的 Inventory 目录，或新版资产输出目录";
                if (Directory.Exists(currentDirectory)) dialog.SelectedPath = currentDirectory;
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                currentDirectory = dialog.SelectedPath;
                LoadFiles();
            }
        }

        private void LoadFiles()
        {
            filesList.Items.Clear();
            detailsList.Items.Clear();
            pathLabel.Text = "目录：" + currentDirectory;
            if (!Directory.Exists(currentDirectory))
            {
                pathLabel.Text += "（不存在，可选择旧版 Inventory 目录或采集本机资产）";
                return;
            }
            string[] files = Directory.GetFiles(currentDirectory, "*.ini", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++) filesList.Items.Add(new InventoryFile { Path = files[i] });
            if (filesList.Items.Count > 0) filesList.SelectedIndex = 0;
            else pathLabel.Text += "（没有 INI 资产文件）";
        }

        private void FileSelected(object sender, EventArgs e)
        {
            detailsList.Items.Clear();
            InventoryFile file = filesList.SelectedItem as InventoryFile;
            if (file == null) return;
            try
            {
                IniDocument document = IniDocument.Load(file.Path, Encoding.Default);
                for (int i = 0; i < document.Sections.Count; i++)
                {
                    IniSection section = document.Sections[i];
                    foreach (var pair in section.Values)
                    {
                        ListViewItem item = new ListViewItem(section.Name);
                        item.SubItems.Add(pair.Key);
                        item.SubItems.Add(pair.Value);
                        detailsList.Items.Add(item);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "资产文件读取失败：" + ex.Message, "资产清单", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async void CollectLocal(object sender, EventArgs e)
        {
            if (!Directory.Exists(currentDirectory)) Directory.CreateDirectory(currentDirectory);
            collectButton.Enabled = false;
            collectButton.Text = "正在采集...";
            try
            {
                string path = await Task.Run<string>(delegate() { return InventoryCollector.CollectLocal(currentDirectory); });
                LoadFiles();
                for (int i = 0; i < filesList.Items.Count; i++)
                    if (string.Equals(((InventoryFile)filesList.Items[i]).Path, path, StringComparison.OrdinalIgnoreCase)) filesList.SelectedIndex = i;
                MessageBox.Show(this, "本机资产已采集到：\r\n" + path, "资产清单", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "采集失败：" + ex.Message, "资产清单", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                collectButton.Enabled = true;
                collectButton.Text = "采集本机资产";
            }
        }
    }
}

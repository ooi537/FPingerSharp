using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;

namespace FPingerSharp
{
    public static class MapPrintService
    {
        private static PageSettings configuredPageSettings;

        public static PrintDocument CreateDocument(NetworkMap map, MapControl canvas, AppSettings settings)
        {
            Bitmap bitmap = canvas.RenderToBitmap();
            if (settings != null && settings.PrintSettings != null && !settings.PrintSettings.ShowBackground)
            {
                Color bg = map.BackgroundColor;
                using (Graphics g = Graphics.FromImage(bitmap))
                using (SolidBrush brush = new SolidBrush(Color.White))
                    g.FillRectangle(brush, 0, 0, bitmap.Width, bitmap.Height);
            }
            PrintDocument document = new PrintDocument();
            document.DocumentName = string.IsNullOrEmpty(map.FilePath) ? "FPingerSharp 地图" : System.IO.Path.GetFileNameWithoutExtension(map.FilePath);
            bool landscape = settings != null && settings.PrintSettings != null && settings.PrintSettings.Landscape;
            document.DefaultPageSettings.Landscape = landscape || bitmap.Width > bitmap.Height;
            if (configuredPageSettings != null) document.DefaultPageSettings = configuredPageSettings;
            document.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                Rectangle target = e.MarginBounds;
                float scale = Math.Min(target.Width / (float)bitmap.Width, target.Height / (float)bitmap.Height);
                if (settings != null && settings.PrintSettings != null && settings.PrintSettings.FitToPage)
                {
                    int width = Math.Max(1, (int)(bitmap.Width * scale));
                    int height = Math.Max(1, (int)(bitmap.Height * scale));
                    int x = target.Left + (target.Width - width) / 2;
                    int y = target.Top + (target.Height - height) / 2;
                    e.Graphics.DrawImage(bitmap, new Rectangle(x, y, width, height));
                }
                else
                {
                    e.Graphics.DrawImage(bitmap, target);
                }
                if (settings != null && settings.PrintSettings != null && settings.PrintSettings.ShowBorder)
                {
                    using (Pen borderPen = new Pen(Color.Black, 1f))
                        e.Graphics.DrawRectangle(borderPen, target);
                }
                e.HasMorePages = false;
            };
            document.Disposed += delegate { bitmap.Dispose(); };
            return document;
        }

        public static void Print(NetworkMap map, MapControl canvas, IWin32Window owner)
        {
            Print(map, canvas, owner, null);
        }

        public static void Print(NetworkMap map, MapControl canvas, IWin32Window owner, AppSettings settings)
        {
            using (PrintDocument document = CreateDocument(map, canvas, settings))
            using (PrintDialog dialog = new PrintDialog())
            {
                dialog.Document = document;
                dialog.AllowPrintToFile = true;
                dialog.UseEXDialog = true;
                if (settings != null && settings.PrintSettings != null)
                    document.PrinterSettings.Copies = (short)Math.Max(1, Math.Min(99, settings.PrintSettings.Copies));
                if (dialog.ShowDialog(owner) == DialogResult.OK) document.Print();
            }
        }

        public static void Preview(NetworkMap map, MapControl canvas, IWin32Window owner)
        {
            Preview(map, canvas, owner, null);
        }

        public static void Preview(NetworkMap map, MapControl canvas, IWin32Window owner, AppSettings settings)
        {
            using (PrintDocument document = CreateDocument(map, canvas, settings))
            using (PrintPreviewDialog dialog = new PrintPreviewDialog())
            {
                dialog.Document = document;
                dialog.Width = 1000;
                dialog.Height = 760;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.ShowDialog(owner);
            }
        }

        public static void PageSetup(NetworkMap map, MapControl canvas, IWin32Window owner)
        {
            PageSetup(map, canvas, owner, null);
        }

        public static void PageSetup(NetworkMap map, MapControl canvas, IWin32Window owner, AppSettings settings)
        {
            using (PrintDocument document = CreateDocument(map, canvas, settings))
            using (PageSetupDialog dialog = new PageSetupDialog())
            {
                dialog.Document = document;
                dialog.AllowMargins = true;
                dialog.AllowOrientation = true;
                dialog.AllowPaper = true;
                dialog.AllowPrinter = true;
                if (dialog.ShowDialog(owner) == DialogResult.OK) configuredPageSettings = dialog.PageSettings;
            }
        }
    }
}

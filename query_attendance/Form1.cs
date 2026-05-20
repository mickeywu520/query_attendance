using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace query_attendance
{
    public partial class Form1 : Form
    {
        // ---- Win32 API ----
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        private Label lblDisplay;
        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;

        public Form1()
        {
            InitializeComponent();

            // ✅ 視窗設定
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;

            // ✅ 大小
            this.Size = new Size(300, 50);

            // ✅ 透明背景
            this.BackColor = Color.Black;
            this.TransparencyKey = Color.Black;

            // ✅ 文字
            lblDisplay = new Label();
            lblDisplay.Text = "你好";
            lblDisplay.ForeColor = Color.Red;
            lblDisplay.Font = new Font("Microsoft JhengHei", 18, FontStyle.Bold);
            lblDisplay.Dock = DockStyle.Fill;
            lblDisplay.TextAlign = ContentAlignment.MiddleCenter;
            lblDisplay.BackColor = Color.Transparent;

            this.Controls.Add(lblDisplay);

            // ✅ 關鍵：整個 Form 都可拖（含空白區域）
            this.MouseDown += DragWindow;
            foreach (Control c in this.Controls)
            {
                c.MouseDown += DragWindow;
            }

            // ✅ System Tray
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("顯示視窗", null, ShowWindow);
            trayMenu.Items.Add("離開", null, ExitApp);

            trayIcon = new NotifyIcon();
            trayIcon.Text = "你好視窗";
            trayIcon.Icon = SystemIcons.Application;
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.Visible = true;

            trayIcon.DoubleClick += ShowWindow;
        }

        // ✅ 拖拉（整個視窗）
        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(this.Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            // ✅ 預設位置（螢幕右下角）
            Rectangle screen = Screen.PrimaryScreen.WorkingArea;

            int x = screen.Right - this.Width;
            int y = screen.Bottom - this.Height;

            this.Location = new Point(x, y);
        }

        // ✅ 允許完全貼齊邊界（修正你的問題2）
        //protected override void OnMove(EventArgs e)
        //{
        //    base.OnMove(e);

        //    Rectangle screen = Screen.FromControl(this).Bounds;

        //    int x = this.Left;
        //    int y = this.Top;

        //    // ✅ 修正：允許完全貼邊（+1 / -1 微調）
        //    if (x <= screen.Left)
        //        x = screen.Left;

        //    if (y <= screen.Top)
        //        y = screen.Top;

        //    if (x >= screen.Right - this.Width)
        //        x = screen.Right - this.Width;

        //    if (y >= screen.Bottom - this.Height)
        //        y = screen.Bottom - this.Height;

        //    this.Location = new Point(x, y);
        //}

        // ✅ System tray 功能
        private void ShowWindow(object sender, EventArgs e)
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
        }

        private void ExitApp(object sender, EventArgs e)
        {
            trayIcon.Visible = false;
            Application.Exit();
        }

        // ✅ 關閉時不要真的結束（改為隱藏）
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide(); // 隱藏到 tray
            }
            else
            {
                base.OnFormClosing(e);
            }
        }
    }
}
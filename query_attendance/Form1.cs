using System;
using System.Configuration;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace query_attendance
{
    public partial class Form1 : Form
    {
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        private Label lblLine1;
        private Label lblLine2;
        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;
        private Timer countdownTimer;

        private string _username;
        private string _password;
        private string _clockInTime;
        private TimeSpan _endTime;
        private bool _isQuerying;
        private AttendanceService _attendanceService;

        public Form1()
        {
            InitializeComponent();

            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.Size = new Size(300, 80);
            this.BackColor = Color.Black;
            this.TransparencyKey = Color.Black;

            lblLine1 = new Label();
            lblLine1.Text = "請設定帳密";
            lblLine1.ForeColor = Color.Red;
            lblLine1.Font = new Font("Microsoft JhengHei", 16, FontStyle.Bold);
            lblLine1.TextAlign = ContentAlignment.MiddleCenter;
            lblLine1.Dock = DockStyle.Top;
            lblLine1.Height = 40;
            lblLine1.BackColor = Color.Transparent;
            this.Controls.Add(lblLine1);

            lblLine2 = new Label();
            lblLine2.Text = "Tray 右鍵 > 帳號/密碼";
            lblLine2.ForeColor = Color.Yellow;
            lblLine2.Font = new Font("Microsoft JhengHei", 13, FontStyle.Bold);
            lblLine2.TextAlign = ContentAlignment.MiddleCenter;
            lblLine2.Dock = DockStyle.Fill;
            lblLine2.BackColor = Color.Transparent;
            this.Controls.Add(lblLine2);

            this.MouseDown += DragWindow;
            foreach (Control c in this.Controls)
                c.MouseDown += DragWindow;

            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("獲取時間", null, async (s, e) => await QueryAndUpdateAsync());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("帳號", null, SetUsername);
            trayMenu.Items.Add("密碼", null, SetPassword);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("顯示視窗", null, ShowWindow);
            trayMenu.Items.Add("離開", null, ExitApp);

            trayIcon = new NotifyIcon();
            trayIcon.Text = "打卡查詢工具";
            trayIcon.Icon = SystemIcons.Application;
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.Visible = true;
            trayIcon.DoubleClick += ShowWindow;

            countdownTimer = new Timer();
            countdownTimer.Interval = 1000;
            countdownTimer.Tick += CountdownTimer_Tick;

            var baseUrl = ConfigurationManager.AppSettings["BaseUrl"] ?? "http://192.168.0.11/ehrportal";
            var companyNo = ConfigurationManager.AppSettings["CompanyNo"] ?? "84469443";
            var companyId = ConfigurationManager.AppSettings["CompanyId"] ?? "1";
            _attendanceService = new AttendanceService(baseUrl, companyNo, companyId);
        }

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
            var screen = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point(screen.Right - this.Width, screen.Bottom - this.Height);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
            }
            else
            {
                base.OnFormClosing(e);
            }
        }

        private void ShowWindow(object sender, EventArgs e)
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
        }

        private void ExitApp(object sender, EventArgs e)
        {
            countdownTimer.Stop();
            trayIcon.Visible = false;
            _attendanceService.Dispose();
            Application.Exit();
        }

        private void SetUsername(object sender, EventArgs e)
        {
            var input = ShowInputDialog("帳號設定", "請輸入員工編號:", _username);
            if (input != null)
            {
                _username = input;
                TryAutoQuery();
            }
        }

        private void SetPassword(object sender, EventArgs e)
        {
            var input = ShowInputDialog("密碼設定", "請輸入密碼:", "", passwordMode: true);
            if (input != null)
            {
                _password = input;
                TryAutoQuery();
            }
        }

        private async void TryAutoQuery()
        {
            if (!string.IsNullOrEmpty(_username) && !string.IsNullOrEmpty(_password))
            {
                await QueryAndUpdateAsync();
            }
        }

        private async Task QueryAndUpdateAsync()
        {
            if (_isQuerying) return;
            if (string.IsNullOrEmpty(_username) || string.IsNullOrEmpty(_password))
            {
                lblLine1.Text = "請先設定帳密";
                lblLine1.ForeColor = Color.Red;
                lblLine2.Text = "Tray 右鍵 > 帳號/密碼";
                lblLine2.ForeColor = Color.Yellow;
                return;
            }

            _isQuerying = true;
            countdownTimer.Stop();

            lblLine1.Text = "查詢中...";
            lblLine1.ForeColor = Color.White;
            lblLine2.Text = "";

            try
            {
                var result = await _attendanceService.QueryTodayClockInAsync(_username, _password);

                if (result.Success && !string.IsNullOrEmpty(result.ClockInTime))
                {
                    _clockInTime = result.ClockInTime;
                    _endTime = CountdownService.CalculateEndTime(_clockInTime);

                    lblLine1.Text = $"上班: {_clockInTime}";
                    lblLine1.ForeColor = Color.Lime;

                    countdownTimer.Start();
                    CountdownTimer_Tick(null, null);
                }
                else
                {
                    lblLine1.Text = "查詢失敗";
                    lblLine1.ForeColor = Color.Red;
                    lblLine2.Text = result.ErrorMessage ?? "請稍後重試";
                    lblLine2.ForeColor = Color.Yellow;
                }
            }
            catch (Exception ex)
            {
                lblLine1.Text = "查詢失敗";
                lblLine1.ForeColor = Color.Red;
                lblLine2.Text = ex.Message;
                lblLine2.ForeColor = Color.Yellow;
            }
            finally
            {
                _isQuerying = false;
            }
        }

        private void CountdownTimer_Tick(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_clockInTime)) return;

            lblLine2.Text = CountdownService.FormatSecondLine(_endTime);
            lblLine2.ForeColor = CountdownService.IsOvertime(_endTime) ? Color.Orange : Color.White;
        }

        private string ShowInputDialog(string title, string prompt, string defaultValue = "", bool passwordMode = false)
        {
            using (var form = new Form())
            {
                form.Text = title;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.ClientSize = new Size(300, 130);
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ShowInTaskbar = false;

                var lbl = new Label();
                lbl.Text = prompt;
                lbl.Location = new Point(12, 12);
                lbl.Size = new Size(260, 20);
                form.Controls.Add(lbl);

                var txt = new TextBox();
                txt.Location = new Point(12, 38);
                txt.Size = new Size(260, 22);
                txt.Text = defaultValue;
                txt.UseSystemPasswordChar = passwordMode;
                form.Controls.Add(txt);

                var btnOk = new Button();
                btnOk.Text = "確定";
                btnOk.Location = new Point(110, 72);
                btnOk.Size = new Size(75, 25);
                btnOk.DialogResult = DialogResult.OK;
                form.Controls.Add(btnOk);

                var btnCancel = new Button();
                btnCancel.Text = "取消";
                btnCancel.Location = new Point(195, 72);
                btnCancel.Size = new Size(75, 25);
                btnCancel.DialogResult = DialogResult.Cancel;
                form.Controls.Add(btnCancel);

                form.AcceptButton = btnOk;
                form.CancelButton = btnCancel;

                txt.Focus();

                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    var result = txt.Text.Trim();
                    return string.IsNullOrEmpty(result) ? null : result;
                }
                return null;
            }
        }
    }
}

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
        private Timer autoQueryTimer;
        private DateTime? _clockInDate;

        private string _username;
        private string _password;
        private string _clockInTime;
        private TimeSpan _endTime;
        private bool _isQuerying;
        private string _countdownPrefix;
        private string _overtimeMessage;
        private Color _textColor = Color.FromArgb(30, 30, 30);
        private AttendanceService _attendanceService;

        public Form1()
        {
            InitializeComponent();

            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.Size = new Size(320, 56);
            this.BackColor = Color.Black;
            this.TransparencyKey = Color.Black;

            var table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.ColumnCount = 1;
            table.RowCount = 2;
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            table.Margin = new Padding(0);
            table.Padding = new Padding(0);
            table.BackColor = Color.Transparent;

            lblLine1 = new Label();
            lblLine1.Text = "請設定帳密";
            lblLine1.ForeColor = _textColor;
            lblLine1.Font = new Font("Microsoft JhengHei", 12, FontStyle.Bold);
            lblLine1.TextAlign = ContentAlignment.MiddleCenter;
            lblLine1.Dock = DockStyle.Fill;
            lblLine1.Margin = new Padding(0);
            lblLine1.Padding = new Padding(0);
            lblLine1.BackColor = Color.Transparent;
            table.Controls.Add(lblLine1, 0, 0);

            lblLine2 = new Label();
            lblLine2.Text = "Tray 右鍵 > 帳號/密碼";
            lblLine2.ForeColor = _textColor;
            lblLine2.Font = new Font("Microsoft JhengHei", 10, FontStyle.Bold);
            lblLine2.TextAlign = ContentAlignment.MiddleCenter;
            lblLine2.Dock = DockStyle.Fill;
            lblLine2.Margin = new Padding(0);
            lblLine2.Padding = new Padding(0);
            lblLine2.BackColor = Color.Transparent;
            table.Controls.Add(lblLine2, 0, 1);

            this.Controls.Add(table);

            this.MouseDown += DragWindow;
            table.MouseDown += DragWindow;
            lblLine1.MouseDown += DragWindow;
            lblLine2.MouseDown += DragWindow;

            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("獲取時間", null, async (s, e) => await QueryAndUpdateAsync());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("帳號密碼", null, SetCredentials);
            trayMenu.Items.Add("下班提示詞", null, SetOvertimeMessage);
            trayMenu.Items.Add("顏色", null, SetTextColor);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("恢復預設", null, ResetPosition);
            trayMenu.Items.Add("離開", null, ExitApp);

            trayIcon = new NotifyIcon();
            trayIcon.Text = "打卡查詢工具";
            trayIcon.Icon = new Icon("clock_alarm.ico");
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.Visible = true;
            trayIcon.DoubleClick += ResetPosition;

            countdownTimer = new Timer();
            countdownTimer.Interval = 1000;
            countdownTimer.Tick += CountdownTimer_Tick;

            autoQueryTimer = new Timer();
            autoQueryTimer.Interval = 600000;
            autoQueryTimer.Tick += AutoQueryTimer_Tick;
            autoQueryTimer.Start();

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

        private void ResetPosition(object sender, EventArgs e)
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            var screen = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point(screen.Right - this.Width, screen.Bottom - this.Height);
        }

        private void ExitApp(object sender, EventArgs e)
        {
            countdownTimer.Stop();
            autoQueryTimer.Stop();
            trayIcon.Visible = false;
            _attendanceService.Dispose();
            Application.Exit();
        }

        private void SetCredentials(object sender, EventArgs e)
        {
            var (username, password) = ShowCredentialsDialog();
            if (username != null && password != null)
            {
                _username = username;
                _password = password;
                _ = QueryAndUpdateAsync();
            }
        }

        private void SetOvertimeMessage(object sender, EventArgs e)
        {
            var (prefix, msg) = ShowPromptDialog();
            if (prefix != null && msg != null)
            {
                _countdownPrefix = prefix;
                _overtimeMessage = msg;
            }
        }

        private void SetTextColor(object sender, EventArgs e)
        {
            using (var dialog = new ColorDialog())
            {
                dialog.Color = _textColor;
                dialog.AnyColor = true;
                dialog.FullOpen = true;
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    _textColor = dialog.Color;
                    ApplyTextColor();
                }
            }
        }

        private void ApplyTextColor()
        {
            lblLine1.ForeColor = _textColor;
            lblLine2.ForeColor = _textColor;
            this.Refresh();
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
                lblLine1.ForeColor = _textColor;
                lblLine2.Text = "Tray 右鍵 > 帳號/密碼";
                lblLine2.ForeColor = _textColor;
                return;
            }

            _isQuerying = true;
            countdownTimer.Stop();

            lblLine1.Text = "查詢中...";
            lblLine1.ForeColor = _textColor;
            lblLine2.Text = "";

            try
            {
                var result = await _attendanceService.QueryTodayClockInAsync(_username, _password);

                if (result.Success && !string.IsNullOrEmpty(result.ClockInTime))
                {
                    _clockInTime = result.ClockInTime;

                    if (DateTime.TryParse(_clockInTime, out var parsed))
                        _clockInDate = parsed.Date;
                    else
                        _clockInDate = DateTime.Now.Date;

                    _endTime = CountdownService.CalculateEndTime(_clockInTime);

                    lblLine1.Text = $"上班: {_clockInTime}";
                    lblLine1.ForeColor = _textColor;

                    countdownTimer.Start();
                    CountdownTimer_Tick(null, null);
                }
                else
                {
                    lblLine1.Text = "查詢失敗";
                    lblLine1.ForeColor = _textColor;
                    lblLine2.Text = result.ErrorMessage ?? "請稍後重試";
                    lblLine2.ForeColor = _textColor;
                }
            }
            catch (Exception ex)
            {
                lblLine1.Text = "查詢失敗";
                lblLine1.ForeColor = _textColor;
                lblLine2.Text = ex.Message;
                lblLine2.ForeColor = _textColor;
            }
            finally
            {
                _isQuerying = false;
            }
        }

        private void CountdownTimer_Tick(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_clockInTime)) return;

            lblLine2.Text = CountdownService.FormatSecondLine(_endTime, _countdownPrefix, _overtimeMessage);
            lblLine2.ForeColor = _textColor;
        }

        private async void AutoQueryTimer_Tick(object sender, EventArgs e)
        {
            var now = DateTime.Now;

            if (now.Hour < 8 || (now.Hour == 8 && now.Minute < 30))
                return;

            if (_clockInDate.HasValue && _clockInDate.Value.Date == now.Date)
                return;

            await QueryAndUpdateAsync();
        }

        private (string username, string password) ShowCredentialsDialog()
        {
            using (var form = new Form())
            {
                form.Text = "帳號密碼設定";
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.ClientSize = new Size(300, 150);
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ShowInTaskbar = false;

                var lblUser = new Label();
                lblUser.Text = "員工編號:";
                lblUser.Location = new Point(12, 12);
                lblUser.Size = new Size(80, 20);
                form.Controls.Add(lblUser);

                var txtUser = new TextBox();
                txtUser.Location = new Point(100, 10);
                txtUser.Size = new Size(180, 22);
                txtUser.Text = _username ?? "";
                form.Controls.Add(txtUser);

                var lblPass = new Label();
                lblPass.Text = "密碼:";
                lblPass.Location = new Point(12, 42);
                lblPass.Size = new Size(80, 20);
                form.Controls.Add(lblPass);

                var txtPass = new TextBox();
                txtPass.Location = new Point(100, 40);
                txtPass.Size = new Size(180, 22);
                txtPass.UseSystemPasswordChar = true;
                form.Controls.Add(txtPass);

                var btnOk = new Button();
                btnOk.Text = "確定";
                btnOk.Location = new Point(110, 82);
                btnOk.Size = new Size(75, 25);
                btnOk.DialogResult = DialogResult.OK;
                form.Controls.Add(btnOk);

                var btnCancel = new Button();
                btnCancel.Text = "取消";
                btnCancel.Location = new Point(195, 82);
                btnCancel.Size = new Size(75, 25);
                btnCancel.DialogResult = DialogResult.Cancel;
                form.Controls.Add(btnCancel);

                form.AcceptButton = btnOk;
                form.CancelButton = btnCancel;

                txtUser.Focus();

                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    var user = txtUser.Text.Trim();
                    var pass = txtPass.Text.Trim();
                    if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass))
                        return (null, null);
                    return (user, pass);
                }
                return (null, null);
            }
        }

        private (string prefix, string message) ShowPromptDialog()
        {
            using (var form = new Form())
            {
                form.Text = "提示詞設定";
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.StartPosition = FormStartPosition.CenterParent;
                form.ClientSize = new Size(320, 170);
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.ShowInTaskbar = false;

                var lbl1 = new Label();
                lbl1.Text = "下班前顯示（預設: 距離下班）:";
                lbl1.Location = new Point(12, 12);
                lbl1.Size = new Size(290, 20);
                form.Controls.Add(lbl1);

                var txt1 = new TextBox();
                txt1.Location = new Point(12, 34);
                txt1.Size = new Size(290, 22);
                txt1.Text = _countdownPrefix ?? "";
                form.Controls.Add(txt1);

                var lbl2 = new Label();
                lbl2.Text = "下班後提示（預設: 該下班啦!）:";
                lbl2.Location = new Point(12, 66);
                lbl2.Size = new Size(290, 20);
                form.Controls.Add(lbl2);

                var txt2 = new TextBox();
                txt2.Location = new Point(12, 88);
                txt2.Size = new Size(290, 22);
                txt2.Text = _overtimeMessage ?? "";
                form.Controls.Add(txt2);

                var btnOk = new Button();
                btnOk.Text = "確定";
                btnOk.Location = new Point(140, 125);
                btnOk.Size = new Size(75, 25);
                btnOk.DialogResult = DialogResult.OK;
                form.Controls.Add(btnOk);

                var btnCancel = new Button();
                btnCancel.Text = "取消";
                btnCancel.Location = new Point(225, 125);
                btnCancel.Size = new Size(75, 25);
                btnCancel.DialogResult = DialogResult.Cancel;
                form.Controls.Add(btnCancel);

                form.AcceptButton = btnOk;
                form.CancelButton = btnCancel;

                txt1.Focus();

                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    var p = txt1.Text.Trim();
                    var m = txt2.Text.Trim();
                    return (p, m);
                }
                return (null, null);
            }
        }
    }
}

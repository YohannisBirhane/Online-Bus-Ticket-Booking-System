using System;
using System.Drawing;
using System.Net.Http;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Data;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt
{
    public partial class Form1 : Form
    {
        private readonly ApiClient _apiClient = new ApiClient();

        public Form1()
        {
            InitializeComponent();
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            InitializeCustomUI();
            SetupEvents();
        }

        private void InitializeCustomUI()
        {
            // Configure email & password custom inputs
            txtEmail.PlaceholderText = "Enter your email address";
            txtEmail.IconType = InputIconType.User;

            txtPassword.PlaceholderText = "Enter password";
            txtPassword.IconType = InputIconType.Lock;
            txtPassword.IsPassword = true;
            flowRegister.Visible = false;
            lblForgotPassword.Text = "Password help";

            // Configure Login button
            btnLogin.NormalColor = Color.FromArgb(13, 94, 234);
            btnLogin.HoverColor = Color.FromArgb(11, 79, 196);
            btnLogin.PressedColor = Color.FromArgb(9, 66, 166);
            btnLogin.ButtonIcon = ButtonIconType.Login;

            // Draw vector bus icon on Title Bar
            lblBusIcon.Paint += (s, e) =>
            {
                IconRenderer.DrawBusIcon(e.Graphics, 2, 8, 20, Color.FromArgb(30, 58, 138));
            };

            // Window close button hover transitions
            btnClose.MouseEnter += (s, e) => { btnClose.BackColor = Color.FromArgb(239, 68, 68); btnClose.ForeColor = Color.White; };
            btnClose.MouseLeave += (s, e) => { btnClose.BackColor = Color.White; btnClose.ForeColor = Color.FromArgb(71, 85, 105); };

            btnMinimize.MouseEnter += (s, e) => { btnMinimize.BackColor = Color.FromArgb(241, 245, 249); };
            btnMinimize.MouseLeave += (s, e) => { btnMinimize.BackColor = Color.White; };
        }

        private void SetupEvents()
        {
            // Allow dragging the window from Title Bar or Background
            panelTitleBar.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    WindowHelper.DragForm(this.Handle);
                }
            };

            lblAppTitle.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    WindowHelper.DragForm(this.Handle);
                }
            };

            panelMain.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    WindowHelper.DragForm(this.Handle);
                }
            };

            // Window control actions
            btnClose.Click += (s, e) => Application.Exit();
            btnMinimize.Click += (s, e) => this.WindowState = FormWindowState.Minimized;

            // Single unified Login button action
            btnLogin.Click += (s, e) => PerformLogin();

            // Support Enter key press inside text inputs
            txtPassword.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    PerformLogin();
                }
            };
            txtEmail.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    PerformLogin();
                }
            };

            // Password recovery is managed by the administrator.
            lblForgotPassword.Click += (s, e) =>
            {
                MessageBox.Show(
                    "Contact your system administrator to reset your password.",
                    "Password Help",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            };
        }

        private async void PerformLogin()
        {
            string email = txtEmail.InputText.Trim();
            string pass = txtPassword.InputText;

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(pass))
            {
                MessageBox.Show("Enter your email address and password.", "Authentication Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }

            btnLogin.Enabled = false;
            try
            {
                var auth = await _apiClient.LoginAsync(new ApiLoginDto
                {
                    Email = email,
                    Password = pass
                });
                if (auth is not { Success: true, User: not null })
                {
                    _apiClient.SetBearerToken(null);
                    MessageBox.Show(
                        auth?.Message ?? "The API returned an invalid login response.",
                        "Authentication Error",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                    txtPassword.Focus();
                    return;
                }

                ApiStoreRuntime.Configure(_apiClient);

                switch (auth.User.Role)
                {
                    case "Administrator":
                        this.Hide();
                        using (var adminDashboard = new Bus_Ticket_mgmt.Forms.AdminDashboardForm(_apiClient, auth.User.FullName))
                        {
                            adminDashboard.ShowDialog(this);
                        }
                        this.Show();
                        txtPassword.InputText = "";
                        _apiClient.SetBearerToken(null);
                        break;

                    case "Ticket Officer":
                        this.Hide();
                        using (var officerDashboard = new Bus_Ticket_mgmt.Forms.TicketOfficerDashboardForm(_apiClient, auth.User.FullName))
                        {
                            officerDashboard.ShowDialog(this);
                        }
                        this.Show();
                        txtPassword.InputText = "";
                        _apiClient.SetBearerToken(null);
                        break;

                    default:
                        _apiClient.SetBearerToken(null);
                        MessageBox.Show(
                            "This account does not have permission to use the desktop application.",
                            "Access Denied",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Error);
                        break;
                }
            }
            catch (HttpRequestException ex)
            {
                _apiClient.SetBearerToken(null);
                MessageBox.Show(
                    $"Could not connect to the authentication API: {ex.Message}",
                    "Connection Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch (TaskCanceledException)
            {
                _apiClient.SetBearerToken(null);
                MessageBox.Show(
                    "The authentication request timed out. Check that the API is running and try again.",
                    "Connection Timeout",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                btnLogin.Enabled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            // Draw crisp 1px border around the entire frameless window
            using (Pen borderPen = new Pen(Color.FromArgb(203, 213, 225), 1))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, this.Width - 1, this.Height - 1);
            }
        }
    }
}

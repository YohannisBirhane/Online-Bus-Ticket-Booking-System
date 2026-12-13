using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Mail;
using System.Threading.Tasks;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Forms
{
    public partial class AdminDashboardForm
    {
        private Panel panelSettingsManagement = null!;
        private ProgressBar progressSettings = null!;
        private TabControl tabSettings = null!;
        private Button btnRefreshSettings = null!;
        private Button btnSaveSettings = null!;
        private Button btnResetSettings = null!;
        private Label lblSettingsLastUpdated = null!;

        // 1. System Information
        private TextBox txtSetCompanyName = null!;
        private TextBox txtSetContactEmail = null!;
        private TextBox txtSetContactPhone = null!;
        private TextBox txtSetContactAddress = null!;
        private TextBox txtSetLogoPath = null!;
        private PictureBox picSystemLogoPreview = null!;

        // 2. User Roles & Permissions
        private ListView lvSettingsRoles = null!;
        private Label lblSelectedRoleTitle = null!;
        private TextBox txtRoleDescription = null!;
        private CheckedListBox clbRolePermissions = null!;
        private Button btnSaveRolePermissions = null!;
        private List<ApiRolePermissionDto> _settingsRoles = new();
        private List<string> _availablePermissions = new();

        // 3. Ticket & Booking Settings
        private CheckBox chkAllowCancellation = null!;
        private NumericUpDown numCancelHours = null!;
        private NumericUpDown numRefundDeduction = null!;
        private NumericUpDown numHoldMinutes = null!;
        private NumericUpDown numMaxSeatsPerBooking = null!;

        // 4. Payment Settings
        private CheckBox chkPayCash = null!;
        private CheckBox chkPayTelebirr = null!;
        private CheckBox chkPayCbeBirr = null!;
        private CheckBox chkPayChapa = null!;
        private CheckBox chkPayCard = null!;
        private ComboBox cmbSetCurrency = null!;
        private NumericUpDown numPaymentTimeout = null!;
        private CheckBox chkAllowRefunds = null!;

        // 5. Notification Settings
        private CheckBox chkNotifyBooking = null!;
        private CheckBox chkNotifyPayment = null!;
        private CheckBox chkNotifyDelay = null!;
        private CheckBox chkNotifyDriver = null!;

        // 6. General Preferences
        private NumericUpDown numDefaultPageSize = null!;
        private ComboBox cmbDateFormat = null!;
        private CheckBox chkAutoArchive = null!;
        private CheckBox chkMaintenanceMode = null!;

        private int _settingsLoadVersion;

        private void InitializeSettingsManagement()
        {
            panelSettingsManagement = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(248, 250, 252),
                Visible = false
            };

            var header = BuildSettingsHeader();
            progressSettings = new ProgressBar
            {
                Dock = DockStyle.Top,
                Height = 4,
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 25,
                Visible = false
            };

            var contentHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 14, 24, 12),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            tabSettings = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Padding = new Point(14, 8)
            };

            tabSettings.TabPages.Add(BuildSystemInfoTab());
            tabSettings.TabPages.Add(BuildRolesPermissionsTab());
            tabSettings.TabPages.Add(BuildTicketBookingTab());
            tabSettings.TabPages.Add(BuildPaymentSettingsTab());
            tabSettings.TabPages.Add(BuildNotificationSettingsTab());
            tabSettings.TabPages.Add(BuildGeneralPreferencesTab());
            tabSettings.SelectedIndexChanged += (_, _) => UpdateSettingsActionBarVisibility();

            contentHost.Controls.Add(tabSettings);
            var actionBar = BuildSettingsActionBar();

            // WinForms Dock order: Fill first, Bottom second, Tops in bottom-to-top reverse order.
            panelSettingsManagement.Controls.Add(contentHost);
            panelSettingsManagement.Controls.Add(actionBar);
            panelSettingsManagement.Controls.Add(progressSettings);
            panelSettingsManagement.Controls.Add(header);

            this.panelMain.Controls.Add(panelSettingsManagement);
        }

        private Panel BuildSettingsHeader()
        {
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BackColor = Color.White,
                Padding = new Padding(24, 10, 24, 10)
            };
            header.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1);
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            var titleStack = new Panel { Dock = DockStyle.Left, Width = 540, BackColor = Color.White };
            var title = new Label
            {
                Text = "System Settings & Administration",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(0, 0),
                AutoSize = true
            };
            var subtitle = new Label
            {
                Text = "Configure branding, role permissions, booking/refund rules, payments, notifications, and preferences.",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(0, 27),
                AutoSize = true
            };
            titleStack.Controls.Add(title);
            titleStack.Controls.Add(subtitle);

            btnRefreshSettings = new Button
            {
                Text = "Refresh",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                BackColor = Color.FromArgb(241, 245, 249),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(110, 36),
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand
            };
            btnRefreshSettings.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnRefreshSettings.Click += async (s, e) => await LoadSettingsAsync();

            header.Controls.Add(titleStack);
            header.Controls.Add(btnRefreshSettings);
            return header;
        }

        private TabPage BuildSystemInfoTab()
        {
            var page = CreateSettingsTabPage("System Information");
            var card = CreateSectionContainer(page, "System Identity, Logo & Contact Information");

            AddFieldRow(card, "System Name *:", txtSetCompanyName = new TextBox { Width = 380, MaxLength = 150 }, 50);
            AddFieldRow(card, "Support / Contact Email *:", txtSetContactEmail = new TextBox { Width = 380, MaxLength = 254 }, 112);
            AddFieldRow(card, "Support Phone Number *:", txtSetContactPhone = new TextBox { Width = 240, MaxLength = 30 }, 174);
            AddFieldRow(card, "Head Office / Terminal Address *:", txtSetContactAddress = new TextBox { Width = 380, MaxLength = 250 }, 236);

            var lblLogo = new Label
            {
                Text = "System Logo (Image Path):",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(24, 298),
                AutoSize = true
            };
            txtSetLogoPath = new TextBox
            {
                Location = new Point(24, 320),
                Width = 380,
                Font = new Font("Segoe UI", 9.5f),
                MaxLength = 500
            };
            txtSetLogoPath.TextChanged += (_, _) => RefreshLogoPreview();

            var btnBrowseLogo = new Button
            {
                Text = "Browse...",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(92, 28),
                Location = new Point(414, 319),
                Cursor = Cursors.Hand
            };
            btnBrowseLogo.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnBrowseLogo.Click += (_, _) => BrowseSystemLogo();

            var btnClearLogo = new Button
            {
                Text = "Clear",
                Font = new Font("Segoe UI", 9f),
                BackColor = Color.White,
                ForeColor = Color.FromArgb(100, 116, 139),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(70, 28),
                Location = new Point(512, 319),
                Cursor = Cursors.Hand
            };
            btnClearLogo.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnClearLogo.Click += (_, _) => { txtSetLogoPath.Text = string.Empty; };

            var lblPreviewTitle = new Label
            {
                Text = "Logo Preview",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(460, 50),
                AutoSize = true
            };

            picSystemLogoPreview = new PictureBox
            {
                Location = new Point(460, 74),
                Size = new Size(160, 160),
                SizeMode = PictureBoxSizeMode.Zoom,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = Color.FromArgb(248, 250, 252)
            };

            card.Controls.Add(lblLogo);
            card.Controls.Add(txtSetLogoPath);
            card.Controls.Add(btnBrowseLogo);
            card.Controls.Add(btnClearLogo);
            card.Controls.Add(lblPreviewTitle);
            card.Controls.Add(picSystemLogoPreview);
            return page;
        }

        private TabPage BuildRolesPermissionsTab()
        {
            var page = CreateSettingsTabPage("Roles & Permissions");
            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Padding = new Padding(12)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var leftPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(4, 4, 12, 4) };
            var lblRoles = new Label
            {
                Text = "Available System Roles",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Top,
                Height = 28
            };
            lvSettingsRoles = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,
                MultiSelect = false,
                Font = new Font("Segoe UI", 9.5f)
            };
            lvSettingsRoles.Columns.Add("Role Name", 150);
            lvSettingsRoles.Columns.Add("Users", 60);
            lvSettingsRoles.Columns.Add("Permissions", 95);
            lvSettingsRoles.SelectedIndexChanged += (_, _) => PopulateSelectedRoleEditor();

            leftPanel.Controls.Add(lvSettingsRoles);
            leftPanel.Controls.Add(lblRoles);

            var rightPanel = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14, 4, 4, 4),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            lblSelectedRoleTitle = new Label
            {
                Text = "Select a role to configure permissions",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(12, 8),
                AutoSize = true
            };

            var lblRoleDesc = new Label
            {
                Text = "Role Description:",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(12, 40),
                AutoSize = true
            };
            txtRoleDescription = new TextBox
            {
                Location = new Point(12, 62),
                Width = 380,
                Font = new Font("Segoe UI", 9.5f),
                MaxLength = 250
            };

            var lblPerms = new Label
            {
                Text = "Assigned Access Permissions:",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(12, 98),
                AutoSize = true
            };

            clbRolePermissions = new CheckedListBox
            {
                Location = new Point(12, 120),
                Size = new Size(380, 210),
                CheckOnClick = true,
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.FixedSingle
            };

            btnSaveRolePermissions = new Button
            {
                Text = "Save Role Permissions",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(13, 94, 234),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(190, 36),
                Location = new Point(12, 344),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            btnSaveRolePermissions.FlatAppearance.BorderSize = 0;
            btnSaveRolePermissions.Click += async (_, _) => await SaveSelectedRolePermissionsAsync();

            rightPanel.Controls.Add(lblSelectedRoleTitle);
            rightPanel.Controls.Add(lblRoleDesc);
            rightPanel.Controls.Add(txtRoleDescription);
            rightPanel.Controls.Add(lblPerms);
            rightPanel.Controls.Add(clbRolePermissions);
            rightPanel.Controls.Add(btnSaveRolePermissions);

            split.Controls.Add(leftPanel, 0, 0);
            split.Controls.Add(rightPanel, 1, 0);
            page.Controls.Add(split);
            return page;
        }

        private TabPage BuildTicketBookingTab()
        {
            var page = CreateSettingsTabPage("Ticket & Booking Rules");
            var card = CreateSectionContainer(page, "Ticket Cancellation, Refund Policies & Booking Rules");

            chkAllowCancellation = new CheckBox
            {
                Text = "Allow passengers and officers to cancel issued tickets",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(24, 52),
                AutoSize = true
            };
            chkAllowCancellation.CheckedChanged += (_, _) =>
            {
                numCancelHours.Enabled = chkAllowCancellation.Checked;
            };
            card.Controls.Add(chkAllowCancellation);

            AddNumericRow(
                card,
                "Minimum Cancellation Notice Before Departure (Hours, 0–72):",
                numCancelHours = new NumericUpDown { Minimum = 0, Maximum = 72, Value = 2, Width = 140 },
                92);

            AddNumericRow(
                card,
                "Cancellation Refund Fee Deduction (%, 0–50):",
                numRefundDeduction = new NumericUpDown { Minimum = 0, Maximum = 50, DecimalPlaces = 2, Value = 10, Width = 140 },
                156);

            AddNumericRow(
                card,
                "Unpaid Seat Hold Window (Minutes, 5–60):",
                numHoldMinutes = new NumericUpDown { Minimum = 5, Maximum = 60, Value = 15, Width = 140 },
                220);

            AddNumericRow(
                card,
                "Maximum Seats Allowed Per Booking (1–10):",
                numMaxSeatsPerBooking = new NumericUpDown { Minimum = 1, Maximum = 10, Value = 5, Width = 140 },
                284);

            return page;
        }

        private TabPage BuildPaymentSettingsTab()
        {
            var page = CreateSettingsTabPage("Payment Settings");
            var card = CreateSectionContainer(page, "Supported Payment Methods & Financial Preferences");

            var lblMethods = new Label
            {
                Text = "Enabled Payment Methods (select at least one):",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(24, 52),
                AutoSize = true
            };
            card.Controls.Add(lblMethods);

            chkPayCash = new CheckBox { Text = "Cash (Ticket Office Counter)", Location = new Point(24, 82), AutoSize = true, Font = new Font("Segoe UI", 9.5f) };
            chkPayTelebirr = new CheckBox { Text = "Telebirr (Mobile Money)", Location = new Point(24, 112), AutoSize = true, Font = new Font("Segoe UI", 9.5f) };
            chkPayCbeBirr = new CheckBox { Text = "CBE Birr (Digital Wallet)", Location = new Point(24, 142), AutoSize = true, Font = new Font("Segoe UI", 9.5f) };
            chkPayChapa = new CheckBox { Text = "Chapa (Online Gateway)", Location = new Point(280, 82), AutoSize = true, Font = new Font("Segoe UI", 9.5f) };
            chkPayCard = new CheckBox { Text = "Debit / Credit Card", Location = new Point(280, 112), AutoSize = true, Font = new Font("Segoe UI", 9.5f) };

            card.Controls.AddRange(new Control[] { chkPayCash, chkPayTelebirr, chkPayCbeBirr, chkPayChapa, chkPayCard });

            var lblCurrency = new Label
            {
                Text = "Default System Currency:",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(24, 190),
                AutoSize = true
            };
            cmbSetCurrency = new ComboBox
            {
                Location = new Point(24, 212),
                Width = 180,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f)
            };
            cmbSetCurrency.Items.AddRange(new object[] { "ETB", "USD" });

            AddNumericRow(
                card,
                "Pending Payment Timeout (Minutes, 5–60):",
                numPaymentTimeout = new NumericUpDown { Minimum = 5, Maximum = 60, Value = 15, Width = 140 },
                260);

            chkAllowRefunds = new CheckBox
            {
                Text = "Allow refund processing on paid transactions",
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(24, 330),
                AutoSize = true
            };

            card.Controls.Add(lblCurrency);
            card.Controls.Add(cmbSetCurrency);
            card.Controls.Add(chkAllowRefunds);
            return page;
        }

        private TabPage BuildNotificationSettingsTab()
        {
            var page = CreateSettingsTabPage("Notification Settings");
            var card = CreateSectionContainer(page, "System Notifications & Alert Preferences");

            chkNotifyBooking = new CheckBox
            {
                Text = "Send booking confirmation notifications to passengers",
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(24, 58),
                AutoSize = true
            };
            chkNotifyPayment = new CheckBox
            {
                Text = "Send payment receipt and refund status notifications",
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(24, 100),
                AutoSize = true
            };
            chkNotifyDelay = new CheckBox
            {
                Text = "Broadcast trip delay and schedule change alerts",
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(24, 142),
                AutoSize = true
            };
            chkNotifyDriver = new CheckBox
            {
                Text = "Notify drivers on new trip assignments and updates",
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(24, 184),
                AutoSize = true
            };

            card.Controls.AddRange(new Control[]
            {
                chkNotifyBooking,
                chkNotifyPayment,
                chkNotifyDelay,
                chkNotifyDriver
            });
            return page;
        }

        private TabPage BuildGeneralPreferencesTab()
        {
            var page = CreateSettingsTabPage("General Preferences");
            var card = CreateSectionContainer(page, "Application Defaults & Operational Preferences");

            AddNumericRow(
                card,
                "Default Table Page Size (10–100 rows):",
                numDefaultPageSize = new NumericUpDown { Minimum = 10, Maximum = 100, Value = 25, Width = 140 },
                54);

            var lblDateFormat = new Label
            {
                Text = "Preferred Date Display Format:",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(24, 120),
                AutoSize = true
            };
            cmbDateFormat = new ComboBox
            {
                Location = new Point(24, 142),
                Width = 200,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f)
            };
            cmbDateFormat.Items.AddRange(new object[] { "yyyy-MM-dd", "dd/MM/yyyy", "MM/dd/yyyy" });

            chkAutoArchive = new CheckBox
            {
                Text = "Automatically archive departed and completed trips after 24 hours",
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(24, 198),
                AutoSize = true
            };

            chkMaintenanceMode = new CheckBox
            {
                Text = "Enable system maintenance mode (restricts new bookings while active)",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(185, 28, 28),
                Location = new Point(24, 240),
                AutoSize = true
            };

            card.Controls.Add(lblDateFormat);
            card.Controls.Add(cmbDateFormat);
            card.Controls.Add(chkAutoArchive);
            card.Controls.Add(chkMaintenanceMode);
            return page;
        }

        private Panel BuildSettingsActionBar()
        {
            var actionBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                BackColor = Color.White,
                Padding = new Padding(24, 10, 24, 10)
            };
            actionBar.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1);
                e.Graphics.DrawLine(pen, 0, 0, actionBar.Width, 0);
            };

            btnSaveSettings = new Button
            {
                Text = "Save System Configuration",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(15, 23, 42),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(210, 38),
                Location = new Point(24, 11),
                Cursor = Cursors.Hand
            };
            btnSaveSettings.FlatAppearance.BorderSize = 0;
            btnSaveSettings.Click += async (_, _) => await SaveSystemSettingsAsync();

            btnResetSettings = new Button
            {
                Text = "Reset to Defaults",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                BackColor = Color.FromArgb(241, 245, 249),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(150, 38),
                Location = new Point(246, 11),
                Cursor = Cursors.Hand
            };
            btnResetSettings.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnResetSettings.Click += async (_, _) => await ResetSystemSettingsAsync();

            lblSettingsLastUpdated = new Label
            {
                Text = string.Empty,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                AutoSize = true,
                Location = new Point(416, 21)
            };

            actionBar.Controls.Add(btnSaveSettings);
            actionBar.Controls.Add(btnResetSettings);
            actionBar.Controls.Add(lblSettingsLastUpdated);
            return actionBar;
        }

        public async void ShowSettingsManagementView()
        {
            HideAllPanels();
            panelSettingsManagement.Visible = true;
            panelSettingsManagement.BringToFront();
            SetActiveSidebarButton(btnNavSettings);
            lblPageHeading.Text = "System Settings & Configuration";
            if (lblPageSubHeading != null)
            {
                lblPageSubHeading.Text = "Authorized Administrator configuration stored in the database.";
            }
            await LoadSettingsAsync();
        }

        private async Task LoadSettingsAsync()
        {
            int requestVersion = ++_settingsLoadVersion;
            SetSettingsLoading(true);
            try
            {
                var bundle = await _apiClient.GetSystemSettingsAsync();
                if (requestVersion != _settingsLoadVersion || IsDisposed || bundle is null) return;

                ApplySettingsBundle(bundle);
            }
            catch (Exception ex)
            {
                if (requestVersion != _settingsLoadVersion || IsDisposed) return;
                MessageBox.Show(
                    $"Failed to load system settings from the database API: {ex.Message}",
                    "Settings Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                if (requestVersion == _settingsLoadVersion && !IsDisposed)
                {
                    SetSettingsLoading(false);
                }
            }
        }

        private void ApplySettingsBundle(ApiSystemSettingsBundleDto bundle)
        {
            var s = bundle.Settings;
            txtSetCompanyName.Text = s.SystemName;
            txtSetContactEmail.Text = s.ContactEmail;
            txtSetContactPhone.Text = s.ContactPhone;
            txtSetContactAddress.Text = s.ContactAddress;
            txtSetLogoPath.Text = s.SystemLogoPath ?? string.Empty;
            RefreshLogoPreview();

            chkAllowCancellation.Checked = s.AllowTicketCancellation;
            numCancelHours.Value = ClampNumeric(numCancelHours, s.CancellationNoticeHours);
            numCancelHours.Enabled = s.AllowTicketCancellation;
            numRefundDeduction.Value = ClampNumeric(numRefundDeduction, s.RefundFeePercent);
            numHoldMinutes.Value = ClampNumeric(numHoldMinutes, s.SeatHoldMinutes);
            numMaxSeatsPerBooking.Value = ClampNumeric(numMaxSeatsPerBooking, s.MaxSeatsPerBooking);

            chkPayCash.Checked = s.EnableCashPayments;
            chkPayTelebirr.Checked = s.EnableTelebirr;
            chkPayCbeBirr.Checked = s.EnableCbeBirr;
            chkPayChapa.Checked = s.EnableChapa;
            chkPayCard.Checked = s.EnableCardPayments;
            cmbSetCurrency.SelectedItem = cmbSetCurrency.Items.Contains(s.Currency) ? s.Currency : "ETB";
            numPaymentTimeout.Value = ClampNumeric(numPaymentTimeout, s.PaymentTimeoutMinutes);
            chkAllowRefunds.Checked = s.AllowRefunds;

            chkNotifyBooking.Checked = s.EnableBookingNotifications;
            chkNotifyPayment.Checked = s.EnablePaymentNotifications;
            chkNotifyDelay.Checked = s.EnableTripDelayAlerts;
            chkNotifyDriver.Checked = s.EnableDriverAssignmentAlerts;

            numDefaultPageSize.Value = ClampNumeric(numDefaultPageSize, s.DefaultPageSize);
            cmbDateFormat.SelectedItem = cmbDateFormat.Items.Contains(s.DateFormat) ? s.DateFormat : "yyyy-MM-dd";
            chkAutoArchive.Checked = s.AutoArchiveCompletedTrips;
            chkMaintenanceMode.Checked = s.MaintenanceMode;

            var localUpdated = s.UpdatedAt.Kind == DateTimeKind.Utc
                ? s.UpdatedAt.ToLocalTime()
                : s.UpdatedAt;
            lblSettingsLastUpdated.Text = $"Last saved: {localUpdated:yyyy-MM-dd HH:mm}";

            _availablePermissions = bundle.AvailablePermissions ?? new List<string>();
            _settingsRoles = bundle.Roles ?? new List<ApiRolePermissionDto>();
            PopulateRolesList();
        }

        private void PopulateRolesList()
        {
            string? previousSelectedRole = lvSettingsRoles.SelectedItems.Count > 0
                ? lvSettingsRoles.SelectedItems[0].Text
                : null;

            lvSettingsRoles.Items.Clear();
            foreach (var role in _settingsRoles)
            {
                var item = new ListViewItem(role.RoleName) { Tag = role };
                item.SubItems.Add(role.UserCount.ToString());
                item.SubItems.Add(role.Permissions.Count.ToString());
                lvSettingsRoles.Items.Add(item);

                if (previousSelectedRole != null &&
                    role.RoleName.Equals(previousSelectedRole, StringComparison.OrdinalIgnoreCase))
                {
                    item.Selected = true;
                }
            }

            if (lvSettingsRoles.SelectedItems.Count == 0 && lvSettingsRoles.Items.Count > 0)
            {
                lvSettingsRoles.Items[0].Selected = true;
            }
            PopulateSelectedRoleEditor();
        }

        private void PopulateSelectedRoleEditor()
        {
            if (lvSettingsRoles.SelectedItems.Count == 0 ||
                lvSettingsRoles.SelectedItems[0].Tag is not ApiRolePermissionDto role)
            {
                lblSelectedRoleTitle.Text = "Select a role to configure permissions";
                txtRoleDescription.Text = string.Empty;
                clbRolePermissions.Items.Clear();
                btnSaveRolePermissions.Enabled = false;
                return;
            }

            lblSelectedRoleTitle.Text = $"Permissions for: {role.RoleName}";
            txtRoleDescription.Text = role.Description;
            clbRolePermissions.Items.Clear();

            foreach (var permission in _availablePermissions)
            {
                bool granted = role.Permissions.Any(p => p.Equals(permission, StringComparison.OrdinalIgnoreCase));
                clbRolePermissions.Items.Add(permission, granted);
            }

            btnSaveRolePermissions.Enabled = true;
        }

        private async Task SaveSelectedRolePermissionsAsync()
        {
            if (lvSettingsRoles.SelectedItems.Count == 0 ||
                lvSettingsRoles.SelectedItems[0].Tag is not ApiRolePermissionDto role)
            {
                return;
            }

            var selectedPermissions = clbRolePermissions.CheckedItems
                .Cast<object>()
                .Select(item => item.ToString() ?? string.Empty)
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .ToList();

            if (role.RoleName.Equals("Administrator", StringComparison.OrdinalIgnoreCase) &&
                (!selectedPermissions.Contains("ManageSettings") || !selectedPermissions.Contains("ManageUsers")))
            {
                MessageBox.Show(
                    "The Administrator role must retain ManageUsers and ManageSettings permissions.",
                    "Validation Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            SetSettingsLoading(true);
            try
            {
                var updated = await _apiClient.UpdateRolePermissionsAsync(role.RoleId, new ApiUpdateRolePermissionDto
                {
                    Description = txtRoleDescription.Text.Trim(),
                    Permissions = selectedPermissions
                });

                if (updated != null)
                {
                    int index = _settingsRoles.FindIndex(item => item.RoleId == updated.RoleId);
                    if (index >= 0) _settingsRoles[index] = updated;
                    PopulateRolesList();

                    MessageBox.Show(
                        $"Role '{updated.RoleName}' permissions ({updated.Permissions.Count} enabled) were saved to the database.",
                        "Role Permissions Updated",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not update role permissions: {ex.Message}",
                    "Update Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                SetSettingsLoading(false);
            }
        }

        private async Task SaveSystemSettingsAsync()
        {
            if (!TryValidateSettingsInputs(out string validationError))
            {
                MessageBox.Show(validationError, "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var payload = new ApiSystemSettingsDto
            {
                SystemName = txtSetCompanyName.Text.Trim(),
                SystemLogoPath = string.IsNullOrWhiteSpace(txtSetLogoPath.Text) ? null : txtSetLogoPath.Text.Trim(),
                ContactEmail = txtSetContactEmail.Text.Trim(),
                ContactPhone = txtSetContactPhone.Text.Trim(),
                ContactAddress = txtSetContactAddress.Text.Trim(),

                AllowTicketCancellation = chkAllowCancellation.Checked,
                CancellationNoticeHours = (int)numCancelHours.Value,
                RefundFeePercent = numRefundDeduction.Value,
                SeatHoldMinutes = (int)numHoldMinutes.Value,
                MaxSeatsPerBooking = (int)numMaxSeatsPerBooking.Value,

                EnableCashPayments = chkPayCash.Checked,
                EnableTelebirr = chkPayTelebirr.Checked,
                EnableCbeBirr = chkPayCbeBirr.Checked,
                EnableChapa = chkPayChapa.Checked,
                EnableCardPayments = chkPayCard.Checked,
                Currency = cmbSetCurrency.SelectedItem?.ToString() ?? "ETB",
                PaymentTimeoutMinutes = (int)numPaymentTimeout.Value,
                AllowRefunds = chkAllowRefunds.Checked,

                EnableBookingNotifications = chkNotifyBooking.Checked,
                EnablePaymentNotifications = chkNotifyPayment.Checked,
                EnableTripDelayAlerts = chkNotifyDelay.Checked,
                EnableDriverAssignmentAlerts = chkNotifyDriver.Checked,

                DefaultPageSize = (int)numDefaultPageSize.Value,
                DateFormat = cmbDateFormat.SelectedItem?.ToString() ?? "yyyy-MM-dd",
                AutoArchiveCompletedTrips = chkAutoArchive.Checked,
                MaintenanceMode = chkMaintenanceMode.Checked
            };

            SetSettingsLoading(true);
            try
            {
                var saved = await _apiClient.UpdateSystemSettingsAsync(payload);
                if (saved != null)
                {
                    var localUpdated = saved.UpdatedAt.Kind == DateTimeKind.Utc
                        ? saved.UpdatedAt.ToLocalTime()
                        : saved.UpdatedAt;
                    lblSettingsLastUpdated.Text = $"Last saved: {localUpdated:yyyy-MM-dd HH:mm}";

                    MessageBox.Show(
                        "System settings have been validated and saved to the database.\n\n" +
                        $"• System Name: {saved.SystemName}\n" +
                        $"• Contact Email: {saved.ContactEmail}\n" +
                        $"• Seat Hold Window: {saved.SeatHoldMinutes} minutes\n" +
                        $"• Refund Deduction: {saved.RefundFeePercent:N2}%\n" +
                        $"• Currency: {saved.Currency}",
                        "Settings Updated",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not save system settings: {ex.Message}",
                    "Save Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                SetSettingsLoading(false);
            }
        }

        private async Task ResetSystemSettingsAsync()
        {
            var confirm = MessageBox.Show(
                "Reset System Information, Ticket/Booking, Payment, Notification, and General settings to system defaults?\n(User role permissions will remain unchanged.)",
                "Confirm Reset",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            SetSettingsLoading(true);
            try
            {
                var bundle = await _apiClient.ResetSystemSettingsAsync();
                if (bundle != null)
                {
                    ApplySettingsBundle(bundle);
                    MessageBox.Show(
                        "System settings were restored to defaults and saved to the database.",
                        "Defaults Restored",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Could not reset settings: {ex.Message}",
                    "Reset Failed",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                SetSettingsLoading(false);
            }
        }

        private bool TryValidateSettingsInputs(out string error)
        {
            if (string.IsNullOrWhiteSpace(txtSetCompanyName.Text) || txtSetCompanyName.Text.Trim().Length < 2)
            {
                error = "System Name is required (at least 2 characters).";
                tabSettings.SelectedIndex = 0;
                txtSetCompanyName.Focus();
                return false;
            }

            string email = txtSetContactEmail.Text.Trim();
            if (string.IsNullOrWhiteSpace(email) || !MailAddress.TryCreate(email, out _))
            {
                error = "Please enter a valid Contact Email address.";
                tabSettings.SelectedIndex = 0;
                txtSetContactEmail.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtSetContactPhone.Text) || txtSetContactPhone.Text.Trim().Length < 5)
            {
                error = "Please enter a valid Contact Phone number (at least 5 characters).";
                tabSettings.SelectedIndex = 0;
                txtSetContactPhone.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtSetContactAddress.Text) || txtSetContactAddress.Text.Trim().Length < 3)
            {
                error = "Contact Address is required.";
                tabSettings.SelectedIndex = 0;
                txtSetContactAddress.Focus();
                return false;
            }

            string logoPath = txtSetLogoPath.Text.Trim();
            if (!string.IsNullOrEmpty(logoPath) && !File.Exists(logoPath))
            {
                error = $"The selected logo file does not exist:\n{logoPath}";
                tabSettings.SelectedIndex = 0;
                txtSetLogoPath.Focus();
                return false;
            }

            if (!chkPayCash.Checked && !chkPayTelebirr.Checked && !chkPayCbeBirr.Checked && !chkPayChapa.Checked && !chkPayCard.Checked)
            {
                error = "At least one supported payment method must be enabled.";
                tabSettings.SelectedIndex = 3;
                return false;
            }

            error = string.Empty;
            return true;
        }

        private void BrowseSystemLogo()
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Select System Logo Image",
                Filter = "Image Files (*.png;*.jpg;*.jpeg;*.bmp;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.ico"
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                txtSetLogoPath.Text = dialog.FileName;
            }
        }

        private void RefreshLogoPreview()
        {
            var previous = picSystemLogoPreview.Image;
            picSystemLogoPreview.Image = null;
            previous?.Dispose();

            string path = txtSetLogoPath.Text.Trim();
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;

            try
            {
                using var stream = File.OpenRead(path);
                using var temp = Image.FromStream(stream);
                picSystemLogoPreview.Image = new Bitmap(temp);
            }
            catch
            {
                // Ignore unsupported or corrupted image preview cleanly.
            }
        }

        private void UpdateSettingsActionBarVisibility()
        {
            bool onRolesTab = tabSettings.SelectedIndex == 1;
            btnSaveSettings.Enabled = !onRolesTab;
            btnResetSettings.Enabled = !onRolesTab;
        }

        private void SetSettingsLoading(bool isLoading)
        {
            if (progressSettings != null) progressSettings.Visible = isLoading;
            if (btnRefreshSettings != null) btnRefreshSettings.Enabled = !isLoading;
            if (!isLoading)
            {
                UpdateSettingsActionBarVisibility();
            }
            else
            {
                if (btnSaveSettings != null) btnSaveSettings.Enabled = false;
                if (btnResetSettings != null) btnResetSettings.Enabled = false;
            }
        }

        private static TabPage CreateSettingsTabPage(string title) => new(title)
        {
            BackColor = Color.FromArgb(248, 250, 252),
            Padding = new Padding(8)
        };

        private static Panel CreateSectionContainer(TabPage page, string heading)
        {
            var panel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(20),
                AutoScroll = true
            };
            panel.Controls.Add(new Label
            {
                Text = heading,
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(24, 16),
                AutoSize = true
            });
            page.Controls.Add(panel);
            return panel;
        }

        private static void AddFieldRow(Panel parent, string labelText, TextBox input, int top)
        {
            parent.Controls.Add(new Label
            {
                Text = labelText,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(24, top),
                AutoSize = true
            });
            input.Location = new Point(24, top + 22);
            input.Font = new Font("Segoe UI", 9.5f);
            parent.Controls.Add(input);
        }

        private static void AddNumericRow(Panel parent, string labelText, NumericUpDown input, int top)
        {
            parent.Controls.Add(new Label
            {
                Text = labelText,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(24, top),
                AutoSize = true
            });
            input.Location = new Point(24, top + 22);
            input.Font = new Font("Segoe UI", 9.5f);
            parent.Controls.Add(input);
        }

        private static decimal ClampNumeric(NumericUpDown control, decimal value)
        {
            if (value < control.Minimum) return control.Minimum;
            if (value > control.Maximum) return control.Maximum;
            return value;
        }
    }
}

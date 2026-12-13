using System.Drawing;
using System.Net.Http;
using System.Text.Json;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Forms;

public partial class AdminDashboardForm
{
    private Button btnNavDrivers = null!;
    private Panel panelDriverManagement = null!;
    private TextBox txtSearchDrivers = null!;
    private ComboBox cmbDriverStatusFilter = null!;
    private ListView lvDrivers = null!;
    private Label lblDriverCount = null!;
    private ProgressBar progressDrivers = null!;
    private Button btnViewDriver = null!;
    private Button btnEditDriver = null!;
    private Button btnToggleDriverStatus = null!;
    private Button btnResetDriverPassword = null!;
    private int _driverLoadVersion;

    private void InitializeDriverManagement()
    {
        btnNavDrivers = new Button
        {
            Name = "btnNavDrivers",
            Text = "🧑‍✈️   Driver Management",
            BackColor = Color.White,
            ForeColor = Color.FromArgb(30, 41, 59),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            Padding = new Padding(20, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            UseVisualStyleBackColor = false
        };
        panelSidebar.Controls.Add(btnNavDrivers);

        panelDriverManagement = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(248, 250, 252),
            Visible = false
        };

        lvDrivers = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            HideSelection = false,
            MultiSelect = false,
            Font = new Font("Segoe UI", 9f),
            BackColor = Color.White
        };
        lvDrivers.Columns.Add("Driver ID", 120);
        lvDrivers.Columns.Add("Full Name", 140);
        lvDrivers.Columns.Add("Phone", 110);
        lvDrivers.Columns.Add("Email", 180);
        lvDrivers.Columns.Add("License Number", 125);
        lvDrivers.Columns.Add("Category", 85);
        lvDrivers.Columns.Add("Username", 110);
        lvDrivers.Columns.Add("Status", 80);
        lvDrivers.Columns.Add("Registered", 135);
        panelDriverManagement.Controls.Add(lvDrivers);

        progressDrivers = new ProgressBar
        {
            Dock = DockStyle.Top,
            Height = 4,
            Style = ProgressBarStyle.Marquee,
            MarqueeAnimationSpeed = 25,
            Visible = false
        };
        panelDriverManagement.Controls.Add(progressDrivers);

        var filterPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 56,
            Padding = new Padding(24, 10, 24, 8),
            WrapContents = false,
            BackColor = Color.White
        };
        txtSearchDrivers = new TextBox
        {
            Width = 340,
            Height = 30,
            Font = new Font("Segoe UI", 9.5f),
            PlaceholderText = "Search name, phone, license, username"
        };
        cmbDriverStatusFilter = new ComboBox
        {
            Width = 150,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = new Font("Segoe UI", 9.5f)
        };
        cmbDriverStatusFilter.Items.AddRange(new object[] { "All Statuses", "Active", "Inactive" });
        cmbDriverStatusFilter.SelectedIndex = 0;
        var refreshButton = CreateActionButton("Refresh");
        refreshButton.Click += (sender, args) => PopulateDriversList();
        filterPanel.Controls.Add(txtSearchDrivers);
        filterPanel.Controls.Add(cmbDriverStatusFilter);
        filterPanel.Controls.Add(refreshButton);
        panelDriverManagement.Controls.Add(filterPanel);

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 112,
            BackColor = Color.White,
            Padding = new Padding(24, 10, 24, 8)
        };
        var title = new Label
        {
            Text = "Driver Management",
            AutoSize = true,
            Location = new Point(24, 12),
            Font = new Font("Segoe UI", 16f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        };
        var subtitle = new Label
        {
            Text = "Register drivers, maintain license details, and manage account access.",
            AutoSize = true,
            Location = new Point(24, 44),
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(100, 116, 139)
        };

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 42,
            WrapContents = false,
            BackColor = Color.White
        };
        var addButton = CreateActionButton("Register Driver");
        btnViewDriver = CreateActionButton("View Details");
        btnEditDriver = CreateActionButton("Edit Driver");
        btnToggleDriverStatus = CreateActionButton("Activate / Deactivate");
        btnResetDriverPassword = CreateActionButton("Reset Password");
        btnViewDriver.Enabled = false;
        btnEditDriver.Enabled = false;
        btnToggleDriverStatus.Enabled = false;
        btnResetDriverPassword.Enabled = false;
        addButton.Click += (sender, args) => OpenDriverDialog();
        btnViewDriver.Click += (sender, args) => ViewSelectedDriver();
        btnEditDriver.Click += (sender, args) => OpenDriverDialog(GetSelectedDriver());
        btnToggleDriverStatus.Click += async (sender, args) => await ToggleSelectedDriverStatusAsync();
        btnResetDriverPassword.Click += async (sender, args) => await ResetSelectedDriverPasswordAsync();
        actions.Controls.Add(addButton);
        actions.Controls.Add(btnViewDriver);
        actions.Controls.Add(btnEditDriver);
        actions.Controls.Add(btnToggleDriverStatus);
        actions.Controls.Add(btnResetDriverPassword);
        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        header.Controls.Add(actions);
        panelDriverManagement.Controls.Add(header);

        var footer = new Panel { Dock = DockStyle.Bottom, Height = 30, BackColor = Color.White };
        lblDriverCount = new Label
        {
            AutoSize = true,
            Location = new Point(24, 6),
            Font = new Font("Segoe UI", 9f),
            ForeColor = Color.FromArgb(71, 85, 105),
            Text = "No drivers loaded"
        };
        footer.Controls.Add(lblDriverCount);
        panelDriverManagement.Controls.Add(footer);

        panelMain.Controls.Add(panelDriverManagement);
    }

    private void SetupDriverManagementEvents()
    {
        txtSearchDrivers.TextChanged += (sender, args) => PopulateDriversList();
        cmbDriverStatusFilter.SelectedIndexChanged += (sender, args) => PopulateDriversList();
        lvDrivers.SelectedIndexChanged += (sender, args) => UpdateDriverActionButtons();
        lvDrivers.DoubleClick += (sender, args) => OpenDriverDialog(GetSelectedDriver());
    }

    public void ShowDriverManagementView()
    {
        HideAllPanels();
        panelDriverManagement.Visible = true;
        panelDriverManagement.BringToFront();
        SetActiveSidebarButton(btnNavDrivers);
        lblPageHeading.Text = "Driver Management";
        if (lblPageSubHeading != null)
        {
            lblPageSubHeading.Text = "Register, search, update, and manage Driver accounts.";
        }
        PopulateDriversList();
    }

    public async void PopulateDriversList()
    {
        var requestVersion = ++_driverLoadVersion;
        var selectedStatus = cmbDriverStatusFilter.SelectedItem?.ToString();
        var status = selectedStatus == "All Statuses" ? null : selectedStatus;
        progressDrivers.Visible = true;
        lblDriverCount.Text = "Loading drivers...";

        try
        {
            var drivers = await _apiClient.GetDriversAsync(status, txtSearchDrivers.Text.Trim());
            if (requestVersion != _driverLoadVersion)
            {
                return;
            }
            lvDrivers.BeginUpdate();
            try
            {
                lvDrivers.Items.Clear();
                foreach (var driver in drivers)
                {
                    var item = new ListViewItem(driver.DriverId.ToString("D"));
                    item.SubItems.Add(driver.FullName);
                    item.SubItems.Add(driver.PhoneNumber);
                    item.SubItems.Add(driver.Email);
                    item.SubItems.Add(driver.LicenseNumber ?? "N/A");
                    item.SubItems.Add(driver.LicenseCategory ?? "N/A");
                    item.SubItems.Add(driver.Username);
                    item.SubItems.Add(driver.AccountStatus);
                    item.SubItems.Add(driver.RegisteredAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
                    item.Tag = driver;
                    if (driver.AccountStatus.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
                    {
                        item.ForeColor = Color.FromArgb(148, 163, 184);
                    }
                    lvDrivers.Items.Add(item);
                }
            }
            finally
            {
                lvDrivers.EndUpdate();
            }

            lblDriverCount.Text = $"Showing {drivers.Count} drivers";
            UpdateDriverActionButtons();
        }
        catch (HttpRequestException exception)
        {
            if (requestVersion == _driverLoadVersion)
            {
                lvDrivers.Items.Clear();
                lblDriverCount.Text = "Could not load drivers";
                MessageBox.Show(
                    $"Unable to load drivers from the API: {exception.Message}",
                    "Driver List Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
        catch (JsonException exception)
        {
            if (requestVersion == _driverLoadVersion)
            {
                lvDrivers.Items.Clear();
                lblDriverCount.Text = "Invalid driver data";
                MessageBox.Show(
                    $"The API returned invalid driver data: {exception.Message}",
                    "Driver List Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }
        catch (InvalidDataException exception)
        {
            if (requestVersion == _driverLoadVersion)
            {
                lvDrivers.Items.Clear();
                lblDriverCount.Text = "Invalid driver data";
                MessageBox.Show(exception.Message, "Driver List Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            if (requestVersion == _driverLoadVersion && !IsDisposed)
            {
                progressDrivers.Visible = false;
            }
        }
    }

    private void OpenDriverDialog(ApiDriverDto? driver = null)
    {
        using var dialog = new DriverDialogForm(_apiClient, driver);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            PopulateDriversList();
        }
    }

    private ApiDriverDto? GetSelectedDriver() =>
        lvDrivers.SelectedItems.Count > 0
            ? lvDrivers.SelectedItems[0].Tag as ApiDriverDto
            : null;

    private void UpdateDriverActionButtons()
    {
        var driver = GetSelectedDriver();
        var hasSelection = driver is not null;
        btnViewDriver.Enabled = hasSelection;
        btnEditDriver.Enabled = hasSelection;
        btnToggleDriverStatus.Enabled = hasSelection;
        btnResetDriverPassword.Enabled = hasSelection;
        btnToggleDriverStatus.Text = driver?.AccountStatus.Equals("Active", StringComparison.OrdinalIgnoreCase) == true
            ? "Deactivate Driver"
            : "Activate Driver";
    }

    private void ViewSelectedDriver()
    {
        var driver = GetSelectedDriver();
        if (driver is null)
        {
            return;
        }

        var details =
            $"Driver ID:       {driver.DriverId:D}\n" +
            $"User ID:         {driver.UserId:D}\n" +
            $"Full Name:       {driver.FullName}\n" +
            $"Phone Number:    {driver.PhoneNumber}\n" +
            $"Email:           {driver.Email}\n" +
            $"License Number:  {driver.LicenseNumber ?? "N/A"}\n" +
            $"License Category:{driver.LicenseCategory ?? "N/A"}\n" +
            $"Username:        {driver.Username}\n" +
            $"Account Status:  {driver.AccountStatus}\n" +
            $"Registered:      {driver.RegisteredAt.ToLocalTime():yyyy-MM-dd HH:mm}";
        MessageBox.Show(details, $"Driver Details - {driver.FullName}", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task ToggleSelectedDriverStatusAsync()
    {
        var driver = GetSelectedDriver();
        if (driver is null)
        {
            return;
        }

        var newStatus = driver.AccountStatus.Equals("Active", StringComparison.OrdinalIgnoreCase)
            ? "Inactive"
            : "Active";
        var prompt = newStatus == "Inactive"
            ? $"Deactivate '{driver.FullName}'? The Driver will no longer be able to log in. Their records will be retained."
            : $"Activate '{driver.FullName}' so they can log in again?";
        if (MessageBox.Show(prompt, "Confirm Status Change", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            return;
        }

        btnToggleDriverStatus.Enabled = false;
        try
        {
            await _apiClient.UpdateDriverStatusAsync(driver.DriverId, newStatus);
            PopulateDriversList();
            MessageBox.Show(
                $"Driver account is now {newStatus}.",
                "Status Updated",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (HttpRequestException exception)
        {
            MessageBox.Show(
                $"Unable to update the Driver account status: {exception.Message}",
                "Status Update Failed",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            UpdateDriverActionButtons();
        }
    }

    private async Task ResetSelectedDriverPasswordAsync()
    {
        var driver = GetSelectedDriver();
        if (driver is null)
        {
            return;
        }

        using var dialog = new Form
        {
            Text = "Reset Driver Password",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false,
            MinimizeBox = false,
            ClientSize = new Size(390, 230),
            BackColor = Color.FromArgb(248, 250, 252),
            Font = new Font("Segoe UI", 9.5f)
        };
        var password = new TextBox { Location = new Point(24, 48), Width = 340, UseSystemPasswordChar = true };
        var confirmPassword = new TextBox { Location = new Point(24, 112), Width = 340, UseSystemPasswordChar = true };
        var error = new Label { Location = new Point(24, 172), Width = 340, Height = 24, ForeColor = Color.FromArgb(185, 28, 28) };
        var label1 = new Label { Text = "New password", Location = new Point(24, 24), AutoSize = true };
        var label2 = new Label { Text = "Confirm new password", Location = new Point(24, 88), AutoSize = true };
        var submit = new Button
        {
            Text = "Reset Password",
            Location = new Point(238, 195),
            Width = 126,
            DialogResult = DialogResult.None
        };
        submit.Click += (sender, args) =>
        {
            if (!DriverDialogForm.IsStrongPassword(password.Text))
            {
                error.Text = "Use 8+ characters with upper/lowercase, number and symbol.";
                return;
            }
            if (password.Text != confirmPassword.Text)
            {
                error.Text = "Passwords do not match.";
                return;
            }
            dialog.DialogResult = DialogResult.OK;
            dialog.Close();
        };
        var cancel = new Button { Text = "Cancel", Location = new Point(128, 195), Width = 96, DialogResult = DialogResult.Cancel };
        dialog.Controls.AddRange(new Control[] { label1, password, label2, confirmPassword, error, submit, cancel });
        dialog.AcceptButton = submit;
        dialog.CancelButton = cancel;

        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            await _apiClient.ResetDriverPasswordAsync(driver.DriverId, password.Text);
            MessageBox.Show(
                $"Password for '{driver.FullName}' was reset successfully.",
                "Password Reset",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (HttpRequestException exception)
        {
            MessageBox.Show(
                $"Unable to reset the Driver password: {exception.Message}",
                "Password Reset Failed",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static Button CreateActionButton(string text) => new()
    {
        Text = text,
        Width = 122,
        Height = 32,
        Margin = new Padding(0, 0, 8, 0),
        FlatStyle = FlatStyle.Flat,
        BackColor = Color.FromArgb(241, 245, 249),
        ForeColor = Color.FromArgb(30, 41, 59),
        Font = new Font("Segoe UI", 9f, FontStyle.Bold),
        Cursor = Cursors.Hand
    };
}

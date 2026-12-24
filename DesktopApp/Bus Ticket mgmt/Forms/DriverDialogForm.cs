using System.Drawing;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Forms;

internal sealed class DriverDialogForm : Form
{
    private readonly ApiClient _apiClient;
    private readonly ApiDriverDto? _driver;
    private readonly TextBox _fullName = new();
    private readonly TextBox _phoneNumber = new();
    private readonly TextBox _email = new();
    private readonly TextBox _licenseNumber = new();
    private readonly TextBox _licenseCategory = new();
    private readonly TextBox _username = new();
    private readonly TextBox _password = new();
    private readonly TextBox _confirmPassword = new();
    private readonly ComboBox _accountStatus = new();
    private readonly Label _validationMessage = new();
    private readonly Button _saveButton = new();

    public DriverDialogForm(ApiClient apiClient, ApiDriverDto? driver = null)
    {
        _apiClient = apiClient;
        _driver = driver;

        Text = driver is null ? "Register Driver" : "Edit Driver";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(760, driver is null ? 590 : 430);
        BackColor = Color.FromArgb(248, 250, 252);
        Font = new Font("Segoe UI", 9.5f);

        BuildControls();
        LoadDriver();
    }

    private void BuildControls()
    {
        var root = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(20),
            BackColor = BackColor
        };
        Controls.Add(root);

        var fieldsPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(0, 8, 0, 8)
        };
        root.Controls.Add(fieldsPanel);

        var buttonPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        var cancelButton = new Button
        {
            Text = "Cancel",
            Width = 100,
            Height = 32,
            DialogResult = DialogResult.Cancel,
            FlatStyle = FlatStyle.Flat
        };
        _saveButton.Text = _driver is null ? "Register Driver" : "Save Changes";
        _saveButton.Width = 140;
        _saveButton.Height = 32;
        _saveButton.BackColor = Color.FromArgb(15, 23, 42);
        _saveButton.ForeColor = Color.White;
        _saveButton.FlatStyle = FlatStyle.Flat;
        _saveButton.Click += async (sender, args) => await SaveAsync();
        buttonPanel.Controls.Add(cancelButton);
        buttonPanel.Controls.Add(_saveButton);
        root.Controls.Add(buttonPanel);

        _validationMessage.Dock = DockStyle.Bottom;
        _validationMessage.Height = 34;
        _validationMessage.ForeColor = Color.FromArgb(185, 28, 28);
        root.Controls.Add(_validationMessage);

        var title = new Label
        {
            Dock = DockStyle.Top,
            Height = 56,
            Text = _driver is null ? "Register a Driver" : $"Edit Driver: {_driver.FullName}",
            Font = new Font("Segoe UI", 15f, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42),
            TextAlign = ContentAlignment.MiddleLeft
        };
        root.Controls.Add(title);

        var fields = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 4,
            Padding = new Padding(0, 0, 8, 0)
        };
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
        fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
        fieldsPanel.Controls.Add(fields);

        ConfigureTextBox(_fullName);
        ConfigureTextBox(_phoneNumber);
        ConfigureTextBox(_email);
        ConfigureTextBox(_licenseNumber);
        ConfigureTextBox(_licenseCategory);
        ConfigureTextBox(_username);
        ConfigureTextBox(_password);
        ConfigureTextBox(_confirmPassword);
        _password.UseSystemPasswordChar = true;
        _confirmPassword.UseSystemPasswordChar = true;

        _accountStatus.DropDownStyle = ComboBoxStyle.DropDownList;
        _accountStatus.Items.AddRange(new object[] { "Active", "Inactive" });
        _accountStatus.SelectedIndex = 0;
        _accountStatus.Font = Font;
        _accountStatus.Dock = DockStyle.Fill;

        AddFieldRow(fields, "Full Name *", _fullName, "Phone Number *", _phoneNumber);
        AddFieldRow(fields, "Email *", _email, "License Number *", _licenseNumber);
        AddFieldRow(fields, "License Category *", _licenseCategory, "Username *", _username);

        if (_driver is null)
        {
            AddFieldRow(fields, "Password *", _password, "Confirm Password *", _confirmPassword);
            AddFieldRow(fields, "Account Status", _accountStatus, null, null);
        }
    }

    private void LoadDriver()
    {
        if (_driver is null)
        {
            return;
        }

        _fullName.Text = _driver.FullName;
        _phoneNumber.Text = _driver.PhoneNumber;
        _email.Text = _driver.Email;
        _licenseNumber.Text = _driver.LicenseNumber ?? string.Empty;
        _licenseCategory.Text = _driver.LicenseCategory ?? string.Empty;
        _username.Text = _driver.Username;
        _username.ReadOnly = true;
    }

    private async Task SaveAsync()
    {
        _validationMessage.Text = string.Empty;
        var fullName = _fullName.Text.Trim();
        var phoneNumber = _phoneNumber.Text.Trim();
        var email = _email.Text.Trim();
        var licenseNumber = _licenseNumber.Text.Trim();
        var licenseCategory = _licenseCategory.Text.Trim();
        var username = _username.Text.Trim();
        var password = _password.Text;

        if (fullName.Length < 2)
        {
            ShowValidationError("Enter the driver's full name.");
            _fullName.Focus();
            return;
        }
        if (!Regex.IsMatch(phoneNumber, @"^\+?[0-9][0-9\s().-]{5,19}$"))
        {
            ShowValidationError("Enter a valid phone number.");
            _phoneNumber.Focus();
            return;
        }
        if (!Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
        {
            ShowValidationError("Enter a valid email address.");
            _email.Focus();
            return;
        }
        if (licenseNumber.Length < 2 || licenseNumber.Length > 50)
        {
            ShowValidationError("Enter a driving license number between 2 and 50 characters.");
            _licenseNumber.Focus();
            return;
        }
        if (licenseCategory.Length is < 1 or > 30)
        {
            ShowValidationError("Enter a license category between 1 and 30 characters.");
            _licenseCategory.Focus();
            return;
        }
        if (_driver is null && !Regex.IsMatch(username, @"^[A-Za-z0-9._-]{3,50}$"))
        {
            ShowValidationError("Username must be 3–50 characters using letters, numbers, '.', '_' or '-'.");
            _username.Focus();
            return;
        }
        if (_driver is null && !IsStrongPassword(password))
        {
            ShowValidationError("Password must be at least 8 characters and include uppercase and lowercase letters, a number, and a symbol.");
            _password.Focus();
            return;
        }
        if (_driver is null && password != _confirmPassword.Text)
        {
            ShowValidationError("Passwords do not match.");
            _confirmPassword.Focus();
            return;
        }

        _saveButton.Enabled = false;
        _saveButton.Text = "Saving...";
        try
        {
            if (_driver is null)
            {
                var created = await _apiClient.CreateDriverAsync(new ApiCreateDriverDto
                {
                    FullName = fullName,
                    PhoneNumber = phoneNumber,
                    Email = email,
                    LicenseNumber = licenseNumber,
                    LicenseCategory = licenseCategory,
                    Username = username,
                    Password = password,
                    AccountStatus = _accountStatus.SelectedItem?.ToString() ?? "Active"
                });
                if (created is null)
                {
                    throw new InvalidDataException("The API returned no driver record after registration.");
                }

                MessageBox.Show("Driver registered successfully.", "Driver Registered", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                var updated = await _apiClient.UpdateDriverAsync(_driver.DriverId, new ApiUpdateDriverDto
                {
                    FullName = fullName,
                    PhoneNumber = phoneNumber,
                    Email = email,
                    LicenseNumber = licenseNumber,
                    LicenseCategory = licenseCategory
                });
                if (updated is null)
                {
                    throw new InvalidDataException("The API returned no driver record after updating.");
                }

                MessageBox.Show("Driver information updated successfully.", "Driver Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            DialogResult = DialogResult.OK;
            Close();
        }
        catch (HttpRequestException exception)
        {
            ShowValidationError($"Could not save the driver: {exception.Message}");
        }
        catch (JsonException exception)
        {
            ShowValidationError($"The API returned an invalid response: {exception.Message}");
        }
        catch (InvalidDataException exception)
        {
            ShowValidationError(exception.Message);
        }
        finally
        {
            if (!IsDisposed)
            {
                _saveButton.Enabled = true;
                _saveButton.Text = _driver is null ? "Register Driver" : "Save Changes";
            }
        }
    }

    private static void ConfigureTextBox(TextBox textBox)
    {
        textBox.Dock = DockStyle.Fill;
        textBox.Font = new Font("Segoe UI", 10f);
        textBox.Margin = new Padding(4, 4, 14, 8);
    }

    private static void AddFieldRow(
        TableLayoutPanel layout,
        string leftLabel,
        Control leftInput,
        string? rightLabel,
        Control? rightInput)
    {
        var row = layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.Controls.Add(CreateFieldLabel(leftLabel), 0, row);
        layout.Controls.Add(leftInput, 1, row);
        if (rightLabel is not null && rightInput is not null)
        {
            layout.Controls.Add(CreateFieldLabel(rightLabel), 2, row);
            layout.Controls.Add(rightInput, 3, row);
        }
    }

    private static Label CreateFieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = false,
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleLeft,
        Font = new Font("Segoe UI", 9f, FontStyle.Bold),
        ForeColor = Color.FromArgb(51, 65, 85)
    };

    private void ShowValidationError(string message) => _validationMessage.Text = message;

    internal static bool IsStrongPassword(string password) =>
        password.Length >= 8 &&
        password.Any(char.IsUpper) &&
        password.Any(char.IsLower) &&
        password.Any(char.IsDigit) &&
        password.Any(character => !char.IsLetterOrDigit(character) && !char.IsWhiteSpace(character));
}

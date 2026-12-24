using System.Drawing;
using System.Net.Mail;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Models;

namespace Bus_Ticket_mgmt.Forms;

internal sealed class PassengerDialogForm : Form
{
    private readonly User? _editingPassenger;
    private readonly TextBox _fullName = new();
    private readonly TextBox _email = new();
    private readonly TextBox _phone = new();
    private readonly TextBox _password = new();
    private readonly TextBox _confirmPassword = new();

    public PassengerDialogForm(User? passenger = null)
    {
        _editingPassenger = passenger;
        Text = passenger == null ? "Register Passenger" : "Update Passenger";
        ClientSize = new Size(460, passenger == null ? 470 : 330);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Color.White;
        Font = new Font("Segoe UI", 9F);

        AddField("Full name", _fullName, 24, passenger?.FullName);
        AddField("Email address", _email, 96, passenger?.Email);
        AddField("Phone number", _phone, 168, passenger?.Phone);

        if (passenger == null)
        {
            AddField("Initial password (at least 6 characters)", _password, 240, password: true);
            AddField("Confirm password", _confirmPassword, 312, password: true);
        }

        var save = new Button
        {
            Text = passenger == null ? "Register" : "Save Changes",
            DialogResult = DialogResult.None,
            Location = new Point(250, ClientSize.Height - 54),
            Size = new Size(112, 34),
            BackColor = Color.FromArgb(13, 94, 234),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat
        };
        save.FlatAppearance.BorderSize = 0;
        save.Click += (_, _) => Save();

        var cancel = new Button
        {
            Text = "Cancel",
            DialogResult = DialogResult.Cancel,
            Location = new Point(370, ClientSize.Height - 54),
            Size = new Size(70, 34)
        };

        Controls.Add(save);
        Controls.Add(cancel);
        AcceptButton = save;
        CancelButton = cancel;
    }

    public User Passenger => new(
        _editingPassenger?.UserId ?? string.Empty,
        _fullName.Text.Trim(),
        _editingPassenger?.Username ?? _email.Text.Trim(),
        _email.Text.Trim(),
        _phone.Text.Trim(),
        _editingPassenger?.Address ?? string.Empty,
        _password.Text,
        "Passenger",
        _editingPassenger?.Status ?? "Active",
        _editingPassenger?.CreatedDate ?? DateTime.Now);

    private void AddField(string label, TextBox input, int y, string? value = null, bool password = false)
    {
        Controls.Add(new Label
        {
            Text = label,
            Location = new Point(20, y),
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold)
        });
        input.Location = new Point(20, y + 22);
        input.Size = new Size(420, 26);
        input.MaxLength = label.StartsWith("Email", StringComparison.Ordinal)
            ? 254
            : label.StartsWith("Phone", StringComparison.Ordinal) ? 20 : 100;
        input.Text = value ?? string.Empty;
        input.UseSystemPasswordChar = password;
        Controls.Add(input);
    }

    private void Save()
    {
        if (string.IsNullOrWhiteSpace(_fullName.Text))
        {
            ShowValidation("Enter the passenger's full name.", _fullName);
            return;
        }

        try
        {
            _ = new MailAddress(_email.Text.Trim());
        }
        catch (FormatException)
        {
            ShowValidation("Enter a valid email address.", _email);
            return;
        }

        if (_phone.Text.Trim().Length < 7)
        {
            ShowValidation("Enter a valid phone number.", _phone);
            return;
        }

        if (_editingPassenger == null)
        {
            if (_password.Text.Length < 6)
            {
                ShowValidation("The password must contain at least 6 characters.", _password);
                return;
            }
            if (_password.Text != _confirmPassword.Text)
            {
                ShowValidation("The passwords do not match.", _confirmPassword);
                return;
            }
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private void ShowValidation(string message, Control control)
    {
        MessageBox.Show(message, "Check Passenger Information", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        control.Focus();
    }
}

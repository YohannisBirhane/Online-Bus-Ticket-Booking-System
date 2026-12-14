using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Forms
{
    public partial class TicketOfficerDashboardForm
    {
        private Button btnNavOfficerProfile = null!;
        private Panel panelOfficerProfileView = null!;
        private ProgressBar progressOfficerProfile = null!;

        private TextBox txtProfileFullName = null!;
        private TextBox txtProfilePhone = null!;
        private TextBox txtProfileUsername = null!;
        private TextBox txtProfileEmail = null!;
        private TextBox txtProfileRole = null!;
        private TextBox txtProfileStatus = null!;
        private TextBox txtProfileCreated = null!;
        private Button btnSaveOfficerProfile = null!;

        private TextBox txtCurrentPassword = null!;
        private TextBox txtNewPassword = null!;
        private TextBox txtConfirmNewPassword = null!;
        private Button btnChangeOfficerPassword = null!;
        private int _profileLoadVersion;

        private void InitializeOfficerProfileView()
        {
            btnNavOfficerProfile = CreateOfficerSidebarButton("btnNavOfficerProfile", "👤   My Profile");

            panelOfficerProfileView = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(248, 250, 252),
                Visible = false
            };

            var header = BuildOfficerViewHeader(
                "My Profile & Account Security",
                "View account details, update permitted personal information, and change your password.",
                ("Refresh", async (_, _) => await LoadOfficerProfileAsync()));

            progressOfficerProfile = new ProgressBar
            {
                Dock = DockStyle.Top,
                Height = 4,
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 25,
                Visible = false
            };

            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(24, 16, 24, 24),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Left card: Account & Personal Info
            var infoCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(0, 0, 10, 0),
                Padding = new Padding(24, 18, 24, 18),
                AutoScroll = true
            };
            var infoStack = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = Color.White
            };
            infoStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            infoStack.Controls.Add(new Label
            {
                Text = "Account & Personal Information",
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Top,
                Height = 32
            });

            AddProfileField(infoStack, "Full Name * (Editable):", txtProfileFullName = new TextBox { MaxLength = 100 });
            AddProfileField(infoStack, "Phone Number * (Editable):", txtProfilePhone = new TextBox { MaxLength = 20 });
            AddProfileField(infoStack, "Username (Managed by Admin):", txtProfileUsername = new TextBox { ReadOnly = true, BackColor = Color.FromArgb(241, 245, 249) });
            AddProfileField(infoStack, "Email Address (Managed by Admin):", txtProfileEmail = new TextBox { ReadOnly = true, BackColor = Color.FromArgb(241, 245, 249) });

            var roleStatusRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                Margin = new Padding(0, 0, 0, 8),
                BackColor = Color.White
            };
            roleStatusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            roleStatusRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            var roleCol = new Panel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(0, 0, 8, 0), BackColor = Color.White };
            var statusCol = new Panel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 0, 0, 0), BackColor = Color.White };
            AddCompactProfileField(roleCol, "Assigned Role:", txtProfileRole = new TextBox { ReadOnly = true, BackColor = Color.FromArgb(241, 245, 249) });
            AddCompactProfileField(statusCol, "Account Status:", txtProfileStatus = new TextBox { ReadOnly = true, BackColor = Color.FromArgb(241, 245, 249) });
            roleStatusRow.Controls.Add(roleCol, 0, 0);
            roleStatusRow.Controls.Add(statusCol, 1, 0);
            infoStack.Controls.Add(roleStatusRow);

            AddProfileField(infoStack, "Account Created:", txtProfileCreated = new TextBox { ReadOnly = true, BackColor = Color.FromArgb(241, 245, 249) });

            btnSaveOfficerProfile = new Button
            {
                Text = "Save Personal Info",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(13, 94, 234),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(195, 40),
                Margin = new Padding(0, 12, 0, 0),
                Cursor = Cursors.Hand
            };
            btnSaveOfficerProfile.FlatAppearance.BorderSize = 0;
            btnSaveOfficerProfile.Click += async (_, _) => await SaveOfficerProfileAsync();
            infoStack.Controls.Add(btnSaveOfficerProfile);
            infoCard.Controls.Add(infoStack);

            // Right card: Change Password
            var passwordCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(10, 0, 0, 0),
                Padding = new Padding(24, 18, 24, 18),
                AutoScroll = true
            };
            var passwordStack = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                BackColor = Color.White
            };
            passwordStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            passwordStack.Controls.Add(new Label
            {
                Text = "Change Password",
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Top,
                Height = 32
            });

            AddProfileField(passwordStack, "Current Password *:", txtCurrentPassword = new TextBox { UseSystemPasswordChar = true });
            AddProfileField(passwordStack, "New Password * (min 6 chars):", txtNewPassword = new TextBox { UseSystemPasswordChar = true });
            AddProfileField(passwordStack, "Confirm New Password *:", txtConfirmNewPassword = new TextBox { UseSystemPasswordChar = true });

            btnChangeOfficerPassword = new Button
            {
                Text = "Update Password",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(15, 23, 42),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(195, 40),
                Margin = new Padding(0, 12, 0, 0),
                Cursor = Cursors.Hand
            };
            btnChangeOfficerPassword.FlatAppearance.BorderSize = 0;
            btnChangeOfficerPassword.Click += async (_, _) => await ChangeOfficerPasswordAsync();
            passwordStack.Controls.Add(btnChangeOfficerPassword);
            passwordCard.Controls.Add(passwordStack);

            split.Controls.Add(infoCard, 0, 0);
            split.Controls.Add(passwordCard, 1, 0);

            panelOfficerProfileView.Controls.Add(split);
            panelOfficerProfileView.Controls.Add(progressOfficerProfile);
            panelOfficerProfileView.Controls.Add(header);

            panelMain.Controls.Add(panelOfficerProfileView);
        }

        private async void ShowOfficerProfileView()
        {
            HideAllViews();
            panelOfficerProfileView.Visible = true;
            panelOfficerProfileView.BringToFront();
            SetActiveNavButton(btnNavOfficerProfile);
            lblPageHeading.Text = "My Profile";
            await LoadOfficerProfileAsync();
        }

        private async Task LoadOfficerProfileAsync()
        {
            int version = ++_profileLoadVersion;
            progressOfficerProfile.Visible = true;
            try
            {
                var profile = await _apiClient.GetMyProfileDetailsAsync();
                if (version != _profileLoadVersion || IsDisposed || profile == null) return;

                txtProfileFullName.Text = profile.FullName;
                txtProfilePhone.Text = profile.Phone;
                txtProfileUsername.Text = profile.Username;
                txtProfileEmail.Text = profile.Email;
                txtProfileRole.Text = profile.Role;
                txtProfileStatus.Text = profile.Status;
                var localCreated = profile.CreatedAt.Kind == DateTimeKind.Utc
                    ? profile.CreatedAt.ToLocalTime()
                    : profile.CreatedAt;
                txtProfileCreated.Text = localCreated.ToString("yyyy-MM-dd HH:mm");
            }
            catch (Exception ex)
            {
                if (version != _profileLoadVersion || IsDisposed) return;
                MessageBox.Show($"Could not load profile details: {ex.Message}", "Profile Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (version == _profileLoadVersion && !IsDisposed)
                {
                    progressOfficerProfile.Visible = false;
                }
            }
        }

        private async Task SaveOfficerProfileAsync()
        {
            string fullName = txtProfileFullName.Text.Trim();
            string phone = txtProfilePhone.Text.Trim();
            if (fullName.Length < 2)
            {
                MessageBox.Show("Full name must be at least 2 characters.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtProfileFullName.Focus();
                return;
            }
            if (phone.Length < 7)
            {
                MessageBox.Show("Enter a valid phone number (at least 7 characters).", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtProfilePhone.Focus();
                return;
            }

            btnSaveOfficerProfile.Enabled = false;
            try
            {
                var updated = await _apiClient.UpdateMyProfileAsync(new ApiUpdateProfileDto
                {
                    FullName = fullName,
                    Phone = phone
                });

                if (updated != null)
                {
                    _officerName = updated.FullName;
                    lblOfficerName.Text = updated.FullName;
                    MessageBox.Show("Personal profile information updated successfully.", "Profile Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not update profile: {ex.Message}", "Update Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnSaveOfficerProfile.Enabled = true;
            }
        }

        private async Task ChangeOfficerPasswordAsync()
        {
            string current = txtCurrentPassword.Text;
            string next = txtNewPassword.Text;
            string confirm = txtConfirmNewPassword.Text;

            if (string.IsNullOrEmpty(current))
            {
                MessageBox.Show("Enter your current password.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtCurrentPassword.Focus();
                return;
            }
            if (next.Length < 6)
            {
                MessageBox.Show("New password must be at least 6 characters.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtNewPassword.Focus();
                return;
            }
            if (next != confirm)
            {
                MessageBox.Show("New password and confirmation do not match.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtConfirmNewPassword.Focus();
                return;
            }

            btnChangeOfficerPassword.Enabled = false;
            try
            {
                await _apiClient.ChangeMyPasswordAsync(new ApiChangePasswordDto
                {
                    CurrentPassword = current,
                    NewPassword = next,
                    ConfirmNewPassword = confirm
                });
                txtCurrentPassword.Clear();
                txtNewPassword.Clear();
                txtConfirmNewPassword.Clear();
                MessageBox.Show("Password changed successfully.", "Password Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not change password: {ex.Message}", "Password Change Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnChangeOfficerPassword.Enabled = true;
            }
        }

        private static void AddProfileField(TableLayoutPanel stack, string labelText, TextBox input)
        {
            var container = new Panel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 6),
                BackColor = Color.White
            };
            AddCompactProfileField(container, labelText, input);
            stack.Controls.Add(container);
        }

        private static void AddCompactProfileField(Panel parent, string labelText, TextBox input)
        {
            var lbl = new Label
            {
                Text = labelText,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                Dock = DockStyle.Top,
                Height = 22
            };
            input.Dock = DockStyle.Top;
            input.Font = new Font("Segoe UI", 9.5f);
            parent.Controls.Add(input);
            parent.Controls.Add(lbl);
        }
    }
}

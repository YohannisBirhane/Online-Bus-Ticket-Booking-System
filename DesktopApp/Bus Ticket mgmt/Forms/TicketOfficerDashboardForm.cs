using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Windows.Forms;
using Bus_Ticket_mgmt;
using Bus_Ticket_mgmt.Data;
using Bus_Ticket_mgmt.Models;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Forms
{
    public partial class TicketOfficerDashboardForm : Form
    {
        private bool isMaximized = false;
        private Point normalLocation;
        private Size normalSize;

        private readonly ApiClient _apiClient;
        private string _officerName;
        private Panel panelSidebarNav = null!;
        private Panel panelSidebarBottom = null!;

        internal TicketOfficerDashboardForm(ApiClient apiClient, string officerName)
        {
            _apiClient = apiClient;
            ApiStoreRuntime.Configure(apiClient);
            _officerName = officerName;
            InitializeComponent();
            lblOfficerName.Text = _officerName;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            InitializeCustomUI();
            InitializeOfficerDashboardView();
            InitializeOfficerFleetRoutesView();
            InitializeOfficerSalesHistoryView();
            InitializeOfficerProfileView();
            SetupNavigation();

            // Setup Event Handlers for Core Modules
            SetupPassengerEvents();
            SetupBookingManagementEvents();
            SetupTicketManagementEvents();
            SetupPaymentEvents();
            SetupBookingHistoryEvents();
            ApplyTicketOfficerResponsiveLayout();

            // Populate Initial Data
            PopulatePassengersList();
            PopulateBookingsList();
            PopulateTicketsList();
            PopulatePaymentsList();
            PopulateBookingHistoryList();

            // Default start view: Ticket Officer Dashboard
            ShowOfficerDashboardView();
        }

        #region Custom UI & Window Management

        private void InitializeCustomUI()
        {
            // Vector Bus icon on title bar
            lblAppIcon.Paint += (s, e) =>
            {
                IconRenderer.DrawBusIcon(e.Graphics, 2, 8, 22, Color.White);
            };

            // Window control hover transitions
            btnClose.MouseEnter += (s, e) => { btnClose.BackColor = Color.FromArgb(239, 68, 68); btnClose.ForeColor = Color.White; };
            btnClose.MouseLeave += (s, e) => { btnClose.BackColor = Color.FromArgb(15, 23, 42); btnClose.ForeColor = Color.FromArgb(148, 163, 184); };

            btnMaximize.MouseEnter += (s, e) => { btnMaximize.BackColor = Color.FromArgb(30, 41, 59); };
            btnMaximize.MouseLeave += (s, e) => { btnMaximize.BackColor = Color.FromArgb(15, 23, 42); };

            btnMinimize.MouseEnter += (s, e) => { btnMinimize.BackColor = Color.FromArgb(30, 41, 59); };
            btnMinimize.MouseLeave += (s, e) => { btnMinimize.BackColor = Color.FromArgb(15, 23, 42); };

            // Title bar dragging
            panelTopBar.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    WindowHelper.DragForm(this.Handle);
                }
            };
            lblPortalTitle.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    WindowHelper.DragForm(this.Handle);
                }
            };

            // Window buttons actions
            btnClose.Click += (s, e) => this.Close();
            btnMinimize.Click += (s, e) => this.WindowState = FormWindowState.Minimized;
            btnMaximize.Click += (s, e) => ToggleMaximize();

            // Pinned Sign Out Button wiring
            btnNavLogout.Click += (s, e) =>
            {
                var result = MessageBox.Show(
                    "Are you sure you want to log out of the Ticket Officer terminal?",
                    "Confirm Sign Out",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (result == DialogResult.Yes)
                {
                    this.Close();
                }
            };
        }

        private void ToggleMaximize()
        {
            if (!isMaximized)
            {
                normalLocation = this.Location;
                normalSize = this.Size;
                this.MaximizedBounds = Screen.FromHandle(this.Handle).WorkingArea;
                this.WindowState = FormWindowState.Maximized;
                isMaximized = true;
                btnMaximize.Text = "🗗";
            }
            else
            {
                this.WindowState = FormWindowState.Normal;
                this.Location = normalLocation;
                this.Size = normalSize;
                isMaximized = false;
                btnMaximize.Text = "🗖";
            }
        }

        #endregion

        #region Navigation & Sidebar Layout

        private void SetupNavigation()
        {
            // Setup two-tier sidebar: Scrollable nav area on top, Pinned Sign Out bar at the bottom
            panelSidebar.AutoScroll = false;

            panelSidebarBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 104,
                BackColor = Color.FromArgb(245, 247, 250)
            };
            panelSidebarBottom.Paint += (s, e) =>
            {
                using (Pen borderPen = new Pen(Color.FromArgb(226, 232, 240), 1))
                {
                    e.Graphics.DrawLine(borderPen, 14, 0, panelSidebarBottom.Width - 14, 0);
                    e.Graphics.DrawLine(borderPen, panelSidebarBottom.Width - 1, 0, panelSidebarBottom.Width - 1, panelSidebarBottom.Height);
                }
            };

            panelSidebarNav = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(245, 247, 250),
                AutoScroll = true,
                AutoScrollMargin = new Size(0, 16)
            };
            panelSidebarNav.Paint += (s, e) =>
            {
                using (Pen borderPen = new Pen(Color.FromArgb(226, 232, 240), 1))
                {
                    e.Graphics.DrawLine(borderPen, panelSidebarNav.Width - 1, 0, panelSidebarNav.Width - 1, panelSidebarNav.Height);
                }
            };

            // Move navigation controls into panelSidebarNav
            panelSidebar.Controls.Remove(lblNavHeader);
            panelSidebarNav.Controls.Add(lblNavHeader);

            Button[] navButtonsList = new[]
            {
                btnNavOfficerDashboard,
                btnNavPassengers,
                btnNavOfficerFleet,
                btnNavBookings,
                btnNavTickets,
                btnNavPayments,
                btnNavOfficerSales,
                btnNavHistory,
                btnNavOfficerProfile
            };

            foreach (var btn in navButtonsList)
            {
                if (btn == null) continue;
                panelSidebar.Controls.Remove(btn);
                panelSidebarNav.Controls.Add(btn);
            }

            // Move logout button into panelSidebarBottom
            panelSidebar.Controls.Remove(btnNavLogout);
            panelSidebarBottom.Controls.Add(btnNavLogout);

            // Add containers to panelSidebar (Fill first, Bottom second)
            panelSidebar.Controls.Add(panelSidebarNav);
            panelSidebar.Controls.Add(panelSidebarBottom);

            LayoutSidebarButtons();
            panelSidebar.SizeChanged += (s, e) => LayoutSidebarButtons();

            btnNavOfficerDashboard.Text = "🏠   Dashboard";
            btnNavPassengers.Text = "👥   Passengers";
            btnNavOfficerFleet.Text = "🚌   Buses & Routes";
            btnNavBookings.Text = "📋   Bookings";
            btnNavTickets.Text = "🎫   Tickets";
            btnNavPayments.Text = "💳   Payments";
            btnNavOfficerSales.Text = "📊   My Sales";
            btnNavHistory.Text = "📜   Booking History";
            btnNavOfficerProfile.Text = "👤   My Profile";
            btnNavLogout.Text = "🚪   Sign Out";

            SetupSidebarButton(btnNavOfficerDashboard);
            SetupSidebarButton(btnNavPassengers);
            SetupSidebarButton(btnNavOfficerFleet);
            SetupSidebarButton(btnNavBookings);
            SetupSidebarButton(btnNavTickets);
            SetupSidebarButton(btnNavPayments);
            SetupSidebarButton(btnNavOfficerSales);
            SetupSidebarButton(btnNavHistory);
            SetupSidebarButton(btnNavOfficerProfile);

            // Sign out button hover transition
            btnNavLogout.BackColor = Color.White;
            btnNavLogout.ForeColor = Color.FromArgb(71, 85, 105);
            btnNavLogout.FlatAppearance.BorderSize = 2;
            btnNavLogout.FlatAppearance.BorderColor = Color.FromArgb(148, 163, 184);
            btnNavLogout.MouseEnter += (s, e) =>
            {
                btnNavLogout.BackColor = Color.FromArgb(241, 245, 249);
                btnNavLogout.ForeColor = Color.FromArgb(15, 23, 42);
                btnNavLogout.FlatAppearance.BorderColor = Color.FromArgb(30, 41, 59);
            };
            btnNavLogout.MouseLeave += (s, e) =>
            {
                btnNavLogout.BackColor = Color.White;
                btnNavLogout.ForeColor = Color.FromArgb(71, 85, 105);
                btnNavLogout.FlatAppearance.BorderColor = Color.FromArgb(148, 163, 184);
            };

            // Module Switch Handlers
            btnNavOfficerDashboard.Click += (s, e) => ShowOfficerDashboardView();
            btnNavPassengers.Click += (s, e) => ShowPassengersView();
            btnNavOfficerFleet.Click += (s, e) => ShowOfficerFleetRoutesView();
            btnNavBookings.Click += (s, e) => ShowBookingsView();
            btnNavTickets.Click += (s, e) => ShowTicketsView();
            btnNavPayments.Click += (s, e) => ShowPaymentsView();
            btnNavOfficerSales.Click += (s, e) => ShowOfficerSalesHistoryView();
            btnNavHistory.Click += (s, e) => ShowBookingHistoryView();
            btnNavOfficerProfile.Click += (s, e) => ShowOfficerProfileView();
        }

        private void LayoutSidebarButtons()
        {
            if (panelSidebarNav == null || panelSidebarBottom == null) return;

            Button[] navButtons = new[]
            {
                btnNavOfficerDashboard,
                btnNavPassengers,
                btnNavOfficerFleet,
                btnNavBookings,
                btnNavTickets,
                btnNavPayments,
                btnNavOfficerSales,
                btnNavHistory,
                btnNavOfficerProfile
            };

            int sideWidth = panelSidebarNav.ClientSize.Width;
            if (sideWidth < 180) sideWidth = panelSidebar.Width;
            if (sideWidth < 180) sideWidth = 268;

            lblNavHeader.Location = new Point(16, 14);

            int marginX = 14;
            int btnWidth = Math.Max(190, sideWidth - (marginX * 2));
            int startY = 44;
            int btnHeight = 42;
            int constantSpacing = 12;

            for (int i = 0; i < navButtons.Length; i++)
            {
                var btn = navButtons[i];
                if (btn == null) continue;

                btn.Location = new Point(marginX, startY + i * (btnHeight + constantSpacing));
                btn.Size = new Size(btnWidth, btnHeight);
                btn.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                btn.FlatStyle = FlatStyle.Flat;
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
                btn.Padding = new Padding(14, 0, 0, 0);
                btn.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
                btn.TextAlign = ContentAlignment.MiddleLeft;
                btn.Cursor = Cursors.Hand;
            }

            int bottomWidth = panelSidebarBottom.ClientSize.Width;
            if (bottomWidth < 180) bottomWidth = panelSidebar.Width;
            int logoutWidth = Math.Max(190, bottomWidth - (marginX * 2));

            btnNavLogout.Location = new Point(marginX, 20);
            btnNavLogout.Size = new Size(logoutWidth, 44);
            btnNavLogout.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            btnNavLogout.FlatStyle = FlatStyle.Flat;
            btnNavLogout.FlatAppearance.BorderSize = 1;
            btnNavLogout.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnNavLogout.Padding = new Padding(14, 0, 0, 0);
            btnNavLogout.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            btnNavLogout.TextAlign = ContentAlignment.MiddleLeft;
            btnNavLogout.Cursor = Cursors.Hand;
        }

        private void SetupSidebarButton(Button btn)
        {
            btn.MouseEnter += (s, e) =>
            {
                if (btn.BackColor != Color.FromArgb(226, 232, 240))
                {
                    btn.BackColor = Color.FromArgb(241, 245, 249);
                    btn.ForeColor = Color.FromArgb(15, 23, 42);
                    btn.FlatAppearance.BorderColor = Color.FromArgb(30, 41, 59);
                }
            };
            btn.MouseLeave += (s, e) =>
            {
                if (btn.BackColor != Color.FromArgb(226, 232, 240))
                {
                    btn.BackColor = Color.White;
                    btn.ForeColor = Color.FromArgb(30, 41, 59);
                    btn.FlatAppearance.BorderColor = Color.FromArgb(148, 163, 184);
                }
            };
        }

        private void SetActiveNavButton(Button activeButton)
        {
            Button[] allNavButtons = new[]
            {
                btnNavOfficerDashboard,
                btnNavPassengers,
                btnNavOfficerFleet,
                btnNavBookings,
                btnNavTickets,
                btnNavPayments,
                btnNavOfficerSales,
                btnNavHistory,
                btnNavOfficerProfile
            };

            foreach (var btn in allNavButtons)
            {
                if (btn == null) continue;
                if (btn == activeButton)
                {
                    btn.BackColor = Color.FromArgb(226, 232, 240);
                    btn.ForeColor = Color.FromArgb(15, 23, 42);
                    btn.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
                    btn.FlatAppearance.BorderSize = 2;
                    btn.FlatAppearance.BorderColor = Color.FromArgb(15, 23, 42);
                }
                else
                {
                    btn.BackColor = Color.White;
                    btn.ForeColor = Color.FromArgb(30, 41, 59);
                    btn.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
                    btn.FlatAppearance.BorderSize = 1;
                    btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
                }
            }
        }

        private void HideAllViews()
        {
            if (panelOfficerDashboard != null) panelOfficerDashboard.Visible = false;
            panelPassengers.Visible = false;
            if (panelOfficerFleetRoutes != null) panelOfficerFleetRoutes.Visible = false;
            panelBookingManagement.Visible = false;
            panelTicketManagement.Visible = false;
            panelPayments.Visible = false;
            if (panelOfficerSales != null) panelOfficerSales.Visible = false;
            panelBookingHistory.Visible = false;
            if (panelOfficerProfileView != null) panelOfficerProfileView.Visible = false;
        }

        private void ShowPassengersView()
        {
            HideAllViews();
            panelPassengers.Visible = true;
            panelPassengers.BringToFront();
            SetActiveNavButton(btnNavPassengers);
            lblPageHeading.Text = "Passenger Management";
            PopulatePassengersList();
        }

        private void ShowBookingsView()
        {
            HideAllViews();
            panelBookingManagement.Visible = true;
            panelBookingManagement.BringToFront();
            SetActiveNavButton(btnNavBookings);
            lblPageHeading.Text = "Booking & Reservation Management";
            PopulateBookingsList();
        }

        private void ShowTicketsView()
        {
            HideAllViews();
            panelTicketManagement.Visible = true;
            panelTicketManagement.BringToFront();
            SetActiveNavButton(btnNavTickets);
            lblPageHeading.Text = "Ticket & Boarding Management";
            PopulateTicketsList();
        }

        private void ShowPaymentsView()
        {
            HideAllViews();
            panelPayments.Visible = true;
            panelPayments.BringToFront();
            SetActiveNavButton(btnNavPayments);
            lblPageHeading.Text = "Payment & Transaction Management";
            PopulatePaymentsList();
        }

        private void ShowBookingHistoryView()
        {
            HideAllViews();
            panelBookingHistory.Visible = true;
            panelBookingHistory.BringToFront();
            SetActiveNavButton(btnNavHistory);
            lblPageHeading.Text = "Booking History & Records";
            PopulateBookingHistoryList();
        }

        #endregion

        #region 1. Passenger Management

        private void SetupPassengerEvents()
        {
            btnAddPassenger.Visible = true;
            btnEditPassenger.Visible = true;
            btnEditPassenger.Enabled = false;
            cmbPassengerStatusFilter.Items.Clear();
            cmbPassengerStatusFilter.Items.AddRange(new object[] { "All Statuses", "Active", "Inactive" });
            cmbPassengerStatusFilter.SelectedIndex = 0;

            txtSearchPassenger.TextChanged += (s, e) => PopulatePassengersList();
            cmbPassengerStatusFilter.SelectedIndexChanged += (s, e) => PopulatePassengersList();

            btnRefreshPassengers.Click += (s, e) =>
            {
                txtSearchPassenger.Clear();
                cmbPassengerStatusFilter.SelectedIndex = 0;
                PopulatePassengersList();
            };

            btnViewPassenger.Click += (s, e) => ViewSelectedPassenger();
            lvPassengers.DoubleClick += (s, e) => ViewSelectedPassenger();
            btnAddPassenger.Click += (s, e) => RegisterPassenger();
            btnEditPassenger.Click += (s, e) => EditSelectedPassenger();
            lvPassengers.SelectedIndexChanged += (s, e) =>
                btnEditPassenger.Enabled = lvPassengers.SelectedItems.Count > 0;
        }

        private void RegisterPassenger()
        {
            using var dialog = new PassengerDialogForm();
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                UserStore.Add(dialog.Passenger);
                PopulatePassengersList();
                MessageBox.Show("Passenger account registered successfully.", "Passenger Registered",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (HttpRequestException ex)
            {
                MessageBox.Show(ex.Message, "Passenger Registration Failed",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void EditSelectedPassenger()
        {
            if (lvPassengers.SelectedItems.Count == 0)
            {
                MessageBox.Show("Select a passenger to update.", "Selection Required",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var passenger = UserStore.GetById(lvPassengers.SelectedItems[0].Text);
            if (passenger == null) return;
            using var dialog = new PassengerDialogForm(passenger);
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            var updated = dialog.Passenger;
            passenger.FullName = updated.FullName;
            passenger.Email = updated.Email;
            passenger.Phone = updated.Phone;
            try
            {
                UserStore.Update(passenger);
                PopulatePassengersList();
                MessageBox.Show("Passenger information updated.", "Passenger Updated",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (HttpRequestException ex)
            {
                MessageBox.Show(ex.Message, "Passenger Update Failed",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ViewSelectedPassenger()
        {
            if (lvPassengers.SelectedItems.Count == 0)
            {
                MessageBox.Show("Please select a passenger from the list to view.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string passengerId = lvPassengers.SelectedItems[0].Text;
            var passenger = UserStore.GetById(passengerId);
            if (passenger == null) return;

            string details = $"Passenger ID: {passenger.UserId}\n" +
                             $"Full Name: {passenger.FullName}\n" +
                             $"Username: {passenger.Username}\n" +
                             $"Email: {passenger.Email}\n" +
                             $"Phone Number: {passenger.Phone}\n" +
                             $"Physical Address: {passenger.Address}\n" +
                             $"Account Status: {passenger.Status}\n" +
                             $"Registered Date: {passenger.CreatedDate:yyyy-MM-dd HH:mm}";

            MessageBox.Show(details, $"Passenger Dossier - {passenger.FullName}", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void PopulatePassengersList()
        {
            lvPassengers.Items.Clear();

            var allPassengers = UserStore.GetAll()
                .Where(u => u.Role.Equals("Passenger", StringComparison.OrdinalIgnoreCase))
                .ToList();

            int totalCount = allPassengers.Count;
            int activeCount = allPassengers.Count(u => u.Status.Equals("Active", StringComparison.OrdinalIgnoreCase));
            int newTodayCount = allPassengers.Count(u => u.CreatedDate.Date == DateTime.Today);

            lblMetricTotalPassengersVal.Text = totalCount.ToString();
            lblMetricActivePassengersVal.Text = activeCount.ToString();
            lblMetricNewPassengersTodayVal.Text = newTodayCount.ToString();

            string search = txtSearchPassenger.Text.Trim().ToLower();
            string statusFilter = cmbPassengerStatusFilter.SelectedItem?.ToString() ?? "All Statuses";

            var filtered = allPassengers.Where(u =>
            {
                bool matchesSearch = string.IsNullOrEmpty(search) ||
                                     u.UserId.ToLower().Contains(search) ||
                                     u.FullName.ToLower().Contains(search) ||
                                     u.Username.ToLower().Contains(search) ||
                                     u.Email.ToLower().Contains(search) ||
                                     u.Phone.ToLower().Contains(search) ||
                                     u.Address.ToLower().Contains(search);

                bool matchesStatus = statusFilter switch
                {
                    "Active" => u.Status.Equals("Active", StringComparison.OrdinalIgnoreCase),
                    "Inactive" => !u.Status.Equals("Active", StringComparison.OrdinalIgnoreCase),
                    _ => true
                };

                return matchesSearch && matchesStatus;
            }).OrderByDescending(u => u.CreatedDate).ToList();

            foreach (var p in filtered)
            {
                var item = new ListViewItem(p.UserId);
                item.SubItems.Add(p.FullName);
                item.SubItems.Add(p.Username);
                item.SubItems.Add(p.Email);
                item.SubItems.Add(p.Phone);
                item.SubItems.Add(p.Address);
                item.SubItems.Add(p.Status);
                item.SubItems.Add(p.CreatedDate.ToString("yyyy-MM-dd HH:mm"));

                if (!p.Status.Equals("Active", StringComparison.OrdinalIgnoreCase))
                {
                    item.ForeColor = Color.FromArgb(148, 163, 184);
                }

                lvPassengers.Items.Add(item);
            }

            lblPassengerCount.Text = $"Showing {filtered.Count} of {totalCount} registered passengers";
        }

        #endregion

        #region 2. Booking & Ticket Management

        private void SetupBookingManagementEvents()
        {
            cmbBookingStatusFilter.Items.Clear();
            cmbBookingStatusFilter.Items.AddRange(new object[] { "All Statuses", "Confirmed", "Pending", "Cancelled" });
            cmbBookingStatusFilter.SelectedIndex = 0;

            cmbBookingRouteFilter.Items.Clear();
            cmbBookingRouteFilter.Items.Add("All Routes");
            foreach (var route in RouteStore.GetAll())
            {
                cmbBookingRouteFilter.Items.Add(route.RouteName);
            }
            cmbBookingRouteFilter.SelectedIndex = 0;

            txtSearchBooking.TextChanged += (s, e) => PopulateBookingsList();
            cmbBookingStatusFilter.SelectedIndexChanged += (s, e) => PopulateBookingsList();
            cmbBookingRouteFilter.SelectedIndexChanged += (s, e) => PopulateBookingsList();

            btnResetBookingFilters.Click += (s, e) =>
            {
                txtSearchBooking.Clear();
                cmbBookingStatusFilter.SelectedIndex = 0;
                cmbBookingRouteFilter.SelectedIndex = 0;
                PopulateBookingsList();
            };

            // Search Available Trips, Select Seats & Book Tickets
            btnNewBooking.Click += (s, e) =>
            {
                using (var dialog = new BookingDialogForm())
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        PopulateBookingsList();
                        PopulateTicketsList();
                        PopulatePaymentsList();
                        PopulateBookingHistoryList();
                        MessageBox.Show("Booking reservation confirmed successfully!", "Booking Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            };

            // View & Update Bookings
            btnModifyBooking.Click += (s, e) => ModifySelectedBooking();
            lvBookings.DoubleClick += (s, e) => ModifySelectedBooking();

            btnViewBookingDetails.Click += (s, e) =>
            {
                if (lvBookings.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a booking to view details.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string bookingId = lvBookings.SelectedItems[0].Text;
                var b = BookingStore.GetById(bookingId);
                if (b == null) return;

                string summary = $"Booking Reference: {b.BookingId}\n" +
                                 $"Passenger Name: {b.PassengerName}\n" +
                                 $"Contact Phone: {b.PassengerPhone}\n" +
                                 $"Route: {b.RouteName}\n" +
                                 $"Travel Date: {b.TravelDate:yyyy-MM-dd}\n" +
                                 $"Departure Time: {b.DepartureTime}\n" +
                                 $"Assigned Seats: {b.SeatNumbersDisplay}\n" +
                                 $"Total Price: {b.TotalAmount:N2} ETB\n" +
                                 $"Reservation Status: {b.BookingStatus}\n" +
                                 $"Payment Status: {b.PaymentStatus}\n" +
                                 $"Booked Timestamp: {b.BookingDate:yyyy-MM-dd HH:mm}";

                MessageBox.Show(summary, $"Booking Dossier - {b.BookingId}", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            btnCancelBookingAction.Click += (s, e) =>
            {
                if (lvBookings.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a booking to cancel.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string bookingId = lvBookings.SelectedItems[0].Text;
                var b = BookingStore.GetById(bookingId);
                if (b == null) return;

                if (b.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("This booking is already cancelled.", "Notice", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                var confirm = MessageBox.Show(
                    $"Are you sure you want to cancel booking {bookingId} for {b.PassengerName}?\nThis will release reserved seat(s): {b.SeatNumbersDisplay}.",
                    "Confirm Cancellation",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (confirm == DialogResult.Yes)
                {
                    try
                    {
                        if (!BookingStore.CancelBooking(bookingId))
                        {
                            MessageBox.Show("The API did not confirm the booking cancellation.", "Cancellation Failed",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }

                        var tList = TicketStore.GetByBookingId(bookingId);
                        foreach (var t in tList)
                        {
                            TicketStore.CancelTicket(t.TicketId, out _);
                        }

                        PopulateBookingsList();
                        PopulateTicketsList();
                        PopulatePaymentsList();
                        PopulateBookingHistoryList();
                        MessageBox.Show("Booking cancelled successfully.", "Status Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (HttpRequestException ex)
                    {
                        MessageBox.Show(ex.Message, "Cancellation Failed",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            };

            btnPrintTicket.Click += (s, e) =>
            {
                if (lvBookings.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a booking to print its boarding pass.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string bookingId = lvBookings.SelectedItems[0].Text;
                var b = BookingStore.GetById(bookingId);
                if (b == null) return;

                PrintBoardingPassPreview(b.BookingId, b.PassengerName, b.RouteName, b.TravelDate.ToString("yyyy-MM-dd"), b.DepartureTime, b.SeatNumbersDisplay, b.TotalAmount);
            };

            btnConfirmBookingPay = new Button
            {
                BackColor = Color.FromArgb(13, 94, 234),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(772, 13),
                Size = new Size(190, 53),
                Text = "💳  Confirm & Pay",
                Cursor = Cursors.Hand
            };
            btnConfirmBookingPay.FlatAppearance.BorderSize = 0;
            btnConfirmBookingPay.Click += (s, e) => ConfirmSelectedBookingWithPayment();
            panelBookingActions.Controls.Add(btnConfirmBookingPay);
        }

        private void ConfirmSelectedBookingWithPayment()
        {
            if (lvBookings.SelectedItems.Count == 0)
            {
                MessageBox.Show("Please select a pending booking to confirm via payment.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string bookingId = lvBookings.SelectedItems[0].Text;
            var booking = BookingStore.GetById(bookingId);
            if (booking == null) return;

            if (booking.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("A cancelled booking cannot be confirmed.", "Invalid Booking", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (booking.Balance <= 0)
            {
                MessageBox.Show($"Booking {bookingId} is already paid and confirmed.", "Already Confirmed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            OpenRecordPaymentDialog(booking);
        }

        private void ModifySelectedBooking()
        {
            if (lvBookings.SelectedItems.Count == 0)
            {
                MessageBox.Show("Please select a booking to modify.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string bookingId = lvBookings.SelectedItems[0].Text;
            var booking = BookingStore.GetById(bookingId);
            if (booking == null) return;

            using (var dialog = new BookingDialogForm(booking))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    PopulateBookingsList();
                    PopulateTicketsList();
                    PopulateBookingHistoryList();
                    MessageBox.Show("Booking details updated successfully!", "Update Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void PopulateBookingsList()
        {
            lvBookings.Items.Clear();

            var allBookings = BookingStore.GetAll();

            lblMetricTotalBookingsVal.Text = BookingStore.GetTotalCount().ToString();
            lblMetricConfirmedBookingsVal.Text = BookingStore.GetConfirmedCount().ToString();
            lblMetricPendingBookingsVal.Text = BookingStore.GetPendingCount().ToString();
            lblMetricCancelledBookingsVal.Text = BookingStore.GetCancelledCount().ToString();
            lblMetricTodayBookingsVal.Text = BookingStore.GetTodayCount().ToString();

            string search = txtSearchBooking.Text.Trim().ToLower();
            string statusFilter = cmbBookingStatusFilter.SelectedItem?.ToString() ?? "All Statuses";
            string routeFilter = cmbBookingRouteFilter.SelectedItem?.ToString() ?? "All Routes";

            var filtered = allBookings.Where(b =>
            {
                bool matchesSearch = string.IsNullOrEmpty(search) ||
                                     b.BookingId.ToLower().Contains(search) ||
                                     b.PassengerName.ToLower().Contains(search) ||
                                     b.PassengerPhone.ToLower().Contains(search) ||
                                     b.RouteName.ToLower().Contains(search) ||
                                     b.SeatNumbersDisplay.ToLower().Contains(search);

                bool matchesStatus = statusFilter == "All Statuses" || b.BookingStatus.Equals(statusFilter, StringComparison.OrdinalIgnoreCase);
                bool matchesRoute = routeFilter == "All Routes" || b.RouteName.Equals(routeFilter, StringComparison.OrdinalIgnoreCase);

                return matchesSearch && matchesStatus && matchesRoute;
            }).OrderByDescending(b => b.BookingDate).ToList();

            foreach (var b in filtered)
            {
                var item = new ListViewItem(b.BookingId);
                item.SubItems.Add(b.PassengerName);
                item.SubItems.Add(b.PassengerPhone);
                item.SubItems.Add(b.RouteName);
                item.SubItems.Add(b.TravelDate.ToString("yyyy-MM-dd"));
                item.SubItems.Add(b.DepartureTime);
                item.SubItems.Add(b.SeatNumbersDisplay);
                item.SubItems.Add($"{b.TotalAmount:N2} ETB");
                item.SubItems.Add(b.BookingStatus);
                item.SubItems.Add(b.PaymentStatus);

                if (b.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    item.ForeColor = Color.FromArgb(148, 163, 184);
                }

                lvBookings.Items.Add(item);
            }

            lblBookingCount.Text = $"Showing {filtered.Count} of {allBookings.Count} bookings";
        }

        private void SetupTicketManagementEvents()
        {
            cmbTicketStatusFilter.Items.Clear();
            cmbTicketStatusFilter.Items.AddRange(new object[] { "All Statuses", "Valid", "Boarded", "Cancelled" });
            cmbTicketStatusFilter.SelectedIndex = 0;

            cmbTicketRouteFilter.Items.Clear();
            cmbTicketRouteFilter.Items.Add("All Routes");
            foreach (var route in RouteStore.GetAll())
            {
                cmbTicketRouteFilter.Items.Add(route.RouteName);
            }
            cmbTicketRouteFilter.SelectedIndex = 0;

            txtSearchTicketFilter.TextChanged += (s, e) => PopulateTicketsList();
            cmbTicketStatusFilter.SelectedIndexChanged += (s, e) => PopulateTicketsList();
            cmbTicketRouteFilter.SelectedIndexChanged += (s, e) => PopulateTicketsList();

            btnResetTicketFilters.Click += (s, e) =>
            {
                txtSearchTicketFilter.Clear();
                cmbTicketStatusFilter.SelectedIndex = 0;
                cmbTicketRouteFilter.SelectedIndex = 0;
                PopulateTicketsList();
            };

            // Issue New Ticket
            btnNewTicket.Click += (s, e) =>
            {
                using (var dialog = new TicketDialogForm())
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                    {
                        PopulateTicketsList();
                        PopulateBookingsList();
                        PopulatePaymentsList();
                        PopulateBookingHistoryList();
                        MessageBox.Show("New ticket issued successfully!", "Ticket Generated", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            };

            // Verify Ticket (Barcode/QR Scan Modal)
            btnVerifyBoardModal.Click += (s, e) =>
            {
                using (var dialog = new TicketVerifyDialogForm())
                {
                    dialog.ShowDialog(this);
                    PopulateTicketsList();
                }
            };

            // Verify & Board Selected Ticket
            btnVerifyAndBoard.Click += (s, e) =>
            {
                if (lvTickets.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a ticket from the list to verify and board.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string ticketId = lvTickets.SelectedItems[0].Text;
                if (TicketStore.VerifyAndBoard(ticketId, _officerName, out string message, out Ticket? verifiedTicket))
                {
                    PopulateTicketsList();
                    MessageBox.Show(message, "Boarding Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else
                {
                    MessageBox.Show(message, "Verification Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };

            // Print Boarding Pass
            btnPrintTicketPass.Click += (s, e) =>
            {
                if (lvTickets.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a ticket to print.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string ticketId = lvTickets.SelectedItems[0].Text;
                var t = TicketStore.GetById(ticketId);
                if (t == null) return;

                PrintBoardingPassPreview(t.BookingId, t.PassengerName, t.RouteName, t.TravelDate.ToString("yyyy-MM-dd"), t.DepartureTime, t.SeatDisplay, t.FareAmount);
            };

            // View Ticket Details
            btnViewTicketDetails.Click += (s, e) =>
            {
                if (lvTickets.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a ticket to view.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string ticketId = lvTickets.SelectedItems[0].Text;
                var t = TicketStore.GetById(ticketId);
                if (t == null) return;

                string busDisplay = string.IsNullOrWhiteSpace(t.BusModel)
                    ? t.AssignedBusPlate
                    : $"{t.AssignedBusPlate} ({t.BusModel})";
                string routeDisplay = !string.IsNullOrWhiteSpace(t.Source) && !string.IsNullOrWhiteSpace(t.Destination)
                    ? $"{t.RouteName} ({t.Source} ➔ {t.Destination})"
                    : t.RouteName;
                string officerDisplay = string.IsNullOrWhiteSpace(t.IssuedByOfficer)
                    ? _officerName
                    : t.IssuedByOfficer;
                string paymentDisplay = string.IsNullOrWhiteSpace(t.PaymentStatus)
                    ? "Paid"
                    : t.PaymentStatus;

                string text = $"Ticket Number:           {t.TicketId}\n" +
                              $"Booking Ref:             {t.BookingId}\n" +
                              $"Passenger Name:          {t.PassengerName}\n" +
                              $"Phone Number:            {t.PassengerPhone}\n" +
                              $"Route & Destination:     {routeDisplay}\n" +
                              $"Departure Date & Time:   {t.TravelDate:yyyy-MM-dd} at {t.DepartureTime}\n" +
                              $"Bus Information:         {busDisplay}\n" +
                              $"Seat Number:             {t.SeatDisplay}\n" +
                              $"Ticket Fare:             {t.FareAmount:N2} ETB\n" +
                              $"Payment Status:          {paymentDisplay}\n" +
                              $"Ticket Status:           {t.Status}\n" +
                              $"Issuing Ticket Officer:  {officerDisplay}\n" +
                              $"Boarding Time:           {(t.BoardedTime.HasValue ? t.BoardedTime.Value.ToString("yyyy-MM-dd HH:mm") : "Not Boarded")}";

                MessageBox.Show(text, $"Ticket Dossier - {t.TicketId}", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            // Cancel Ticket
            btnCancelTicketAction.Click += (s, e) =>
            {
                if (lvTickets.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a ticket to cancel.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string ticketId = lvTickets.SelectedItems[0].Text;
                var t = TicketStore.GetById(ticketId);
                if (t == null) return;

                var confirm = MessageBox.Show(
                    $"Are you sure you want to cancel ticket {ticketId} for {t.PassengerName}?",
                    "Confirm Cancellation",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (confirm == DialogResult.Yes)
                {
                    if (TicketStore.CancelTicket(ticketId, out string msg))
                    {
                        PopulateTicketsList();
                        PopulateBookingsList();
                        PopulateBookingHistoryList();
                        MessageBox.Show(msg, "Status Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    else
                    {
                        MessageBox.Show(msg, "Cancellation Failed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
            };

            lvTickets.DoubleClick += (s, e) => btnViewTicketDetails.PerformClick();
        }

        private void PopulateTicketsList()
        {
            lvTickets.Items.Clear();

            var allTickets = TicketStore.GetAll();

            lblMetricTotalTicketsVal.Text = TicketStore.GetTotalCount().ToString();
            lblMetricValidTicketsVal.Text = TicketStore.GetValidCount().ToString();
            lblMetricBoardedTicketsVal.Text = TicketStore.GetBoardedCount().ToString();
            lblMetricCancelledTicketsVal.Text = TicketStore.GetCancelledCount().ToString();
            lblMetricTodayTicketsVal.Text = TicketStore.GetTodayIssuedCount().ToString();

            string search = txtSearchTicketFilter.Text.Trim().ToLower();
            string statusFilter = cmbTicketStatusFilter.SelectedItem?.ToString() ?? "All Statuses";
            string routeFilter = cmbTicketRouteFilter.SelectedItem?.ToString() ?? "All Routes";

            var filtered = allTickets.Where(t =>
            {
                bool matchesSearch = string.IsNullOrEmpty(search) ||
                                     t.TicketId.ToLower().Contains(search) ||
                                     t.BookingId.ToLower().Contains(search) ||
                                     t.PassengerName.ToLower().Contains(search) ||
                                     t.PassengerPhone.ToLower().Contains(search) ||
                                     t.RouteName.ToLower().Contains(search) ||
                                     t.SeatDisplay.ToLower().Contains(search);

                bool matchesStatus = statusFilter == "All Statuses" || t.Status.Equals(statusFilter, StringComparison.OrdinalIgnoreCase);
                bool matchesRoute = routeFilter == "All Routes" || t.RouteName.Equals(routeFilter, StringComparison.OrdinalIgnoreCase);

                return matchesSearch && matchesStatus && matchesRoute;
            }).OrderByDescending(t => t.IssuedDate).ToList();

            foreach (var t in filtered)
            {
                var item = new ListViewItem(t.TicketId);
                item.SubItems.Add(t.BookingId);
                item.SubItems.Add(t.PassengerName);
                item.SubItems.Add(t.PassengerPhone);
                item.SubItems.Add(t.RouteName);
                item.SubItems.Add(t.TravelDate.ToString("yyyy-MM-dd"));
                item.SubItems.Add(t.DepartureTime);
                item.SubItems.Add(t.SeatDisplay);
                item.SubItems.Add(t.GateNumber);
                item.SubItems.Add(t.AssignedBusPlate);
                item.SubItems.Add(t.Status);

                if (t.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    item.ForeColor = Color.FromArgb(148, 163, 184);
                }

                lvTickets.Items.Add(item);
            }

            lblTicketCount.Text = $"Showing {filtered.Count} of {allTickets.Count} tickets";
        }

        #endregion

        #region 3. Payment Management

        private void SetupPaymentEvents()
        {
            cmbPaymentStatusFilter.Items.Clear();
            cmbPaymentStatusFilter.Items.AddRange(new object[] { "All Statuses", "Paid", "Pending", "Refunded" });
            cmbPaymentStatusFilter.SelectedIndex = 0;

            cmbPaymentMethodFilter.Items.Clear();
            cmbPaymentMethodFilter.Items.AddRange(new object[] { "All Methods", "Cash", "Telebirr", "CBE Birr", "Chapa", "Card" });
            cmbPaymentMethodFilter.SelectedIndex = 0;

            txtSearchPayments.TextChanged += (s, e) => PopulatePaymentsList();
            cmbPaymentStatusFilter.SelectedIndexChanged += (s, e) => PopulatePaymentsList();
            cmbPaymentMethodFilter.SelectedIndexChanged += (s, e) => PopulatePaymentsList();

            btnRefreshPayments.Click += (s, e) =>
            {
                txtSearchPayments.Clear();
                cmbPaymentStatusFilter.SelectedIndex = 0;
                cmbPaymentMethodFilter.SelectedIndex = 0;
                PopulatePaymentsList();
            };

            // Record Passenger Payment
            btnRecordPayment.Click += (s, e) => OpenRecordPaymentDialog();

            // Process Refund
            btnProcessRefund.Click += (s, e) =>
            {
                if (lvPayments.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a payment transaction to process refund.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string receiptNo = lvPayments.SelectedItems[0].Text;
                var record = PaymentStore.GetAll().FirstOrDefault(p => p.ReceiptNumber == receiptNo);
                if (record == null) return;

                if (record.PaymentStatus.Equals("Refunded", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("This transaction has already been refunded.", "Already Refunded", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (!record.PaymentStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase))
                {
                    MessageBox.Show("Only a successful payment can be refunded.", "Refund Not Available",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                var confirm = MessageBox.Show(
                    $"Confirm processing refund of {record.Amount:N2} ETB for receipt {receiptNo}?\nPassenger: {record.PassengerName}",
                    "Confirm Disbursal Refund",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (confirm == DialogResult.Yes)
                {
                    try
                    {
                        var refunded = PaymentStore.Refund(
                            record.ReceiptNumber,
                            record.Notes + " [Refunded at Desk on " + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "]");
                        if (refunded == null)
                        {
                            MessageBox.Show("The API did not confirm the refund. No success was reported.", "Refund Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                            return;
                        }

                        PopulatePaymentsList();
                        MessageBox.Show("Refund recorded successfully.", "Refund Disbursed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (HttpRequestException ex)
                    {
                        MessageBox.Show(ex.Message, "Refund Failed",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            };

            // Generate Payment Receipt
            btnPrintReceipt.Click += (s, e) =>
            {
                if (lvPayments.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a transaction to generate a receipt.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string receiptNo = lvPayments.SelectedItems[0].Text;
                var p = PaymentStore.GetAll().FirstOrDefault(x => x.ReceiptNumber == receiptNo);
                if (p == null) return;

                string receiptText = "========================================\n" +
                                     "    DEBRE BERHAN BUS LINES PORTAL       \n" +
                                     "        OFFICIAL PAYMENT RECEIPT        \n" +
                                     "========================================\n" +
                                     $"Receipt Number:   {p.ReceiptNumber}\n" +
                                     $"Transaction Date: {p.TransactionDate:yyyy-MM-dd HH:mm:ss}\n" +
                                     $"Cashier/Desk:     {p.CashierName}\n" +
                                     $"Passenger:        {p.PassengerName}\n" +
                                     $"Route:            {p.RouteName}\n" +
                                     $"Booking Ref:      {p.BookingId}\n" +
                                     $"Ticket Number:    {p.TicketId}\n" +
                                     $"Payment Method:   {p.PaymentMethod}\n" +
                                     $"Payment Status:   {p.PaymentStatus}\n" +
                                     "----------------------------------------\n" +
                                     $"AMOUNT PAID:      {p.Amount:N2} ETB\n" +
                                     "----------------------------------------\n" +
                                     "Notes: " + (string.IsNullOrEmpty(p.Notes) ? "None" : p.Notes) + "\n" +
                                     "Thank you for traveling with us!\n" +
                                     "========================================";

                MessageBox.Show(receiptText, $"Payment Receipt - {p.ReceiptNumber}", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            lvPayments.DoubleClick += (s, e) => btnPrintReceipt.PerformClick();
        }

        private void OpenRecordPaymentDialog(Booking? preselectedBooking = null)
        {
            var eligibleBookings = BookingStore.GetAll()
                .Where(booking =>
                    !booking.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) &&
                    booking.Balance > 0)
                .OrderByDescending(booking => booking.BookingDate)
                .ToList();
            if (eligibleBookings.Count == 0)
            {
                MessageBox.Show("There are no active bookings with an outstanding balance.",
                    "No Payment Due", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ApiOperationalPoliciesDto policies;
            try
            {
                policies = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetOperationalPoliciesAsync()) ?? new ApiOperationalPoliciesDto();
            }
            catch
            {
                policies = new ApiOperationalPoliciesDto();
            }

            var enabledMethods = new List<string>();
            if (policies.EnableCashPayments) enabledMethods.Add("Cash");
            if (policies.EnableTelebirr) enabledMethods.Add("Telebirr");
            if (policies.EnableCbeBirr) enabledMethods.Add("CBE Birr");
            if (policies.EnableChapa) enabledMethods.Add("Chapa");
            if (policies.EnableCardPayments) enabledMethods.Add("Card");
            if (enabledMethods.Count == 0) enabledMethods.Add("Cash");

            using (var form = new Form())
            {
                form.Text = "Record Passenger Payment";
                form.Size = new Size(500, 430);
                form.StartPosition = FormStartPosition.CenterParent;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.BackColor = Color.White;

                Label lblBooking = new Label { Text = "Booking:", Location = new Point(24, 20), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
                ComboBox cmbBooking = new ComboBox
                {
                    Location = new Point(24, 42),
                    Width = 435,
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    FormattingEnabled = true
                };
                cmbBooking.Items.AddRange(eligibleBookings.Cast<object>().ToArray());
                cmbBooking.Format += (_, e) =>
                {
                    if (e.ListItem is Booking booking)
                        e.Value = $"{booking.BookingId} - {booking.PassengerName} | {booking.RouteName}";
                };

                Label lblBalance = new Label
                {
                    Text = string.Empty,
                    Location = new Point(24, 82),
                    AutoSize = true,
                    ForeColor = Color.FromArgb(51, 65, 85)
                };
                Label lblA = new Label { Text = $"Amount ({policies.Currency}):", Location = new Point(24, 120), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
                NumericUpDown numAmount = new NumericUpDown
                {
                    Location = new Point(24, 142),
                    Width = 190,
                    DecimalPlaces = 2,
                    Minimum = 0.01m,
                    Maximum = 99999999m,
                    Increment = 1m
                };

                Label lblM = new Label { Text = "Payment Method:", Location = new Point(244, 120), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
                ComboBox cmbM = new ComboBox { Location = new Point(244, 142), Width = 215, DropDownStyle = ComboBoxStyle.DropDownList };
                cmbM.Items.AddRange(enabledMethods.Cast<object>().ToArray());
                cmbM.SelectedIndex = 0;

                Label lblN = new Label { Text = "Transaction Notes / Reference:", Location = new Point(24, 190), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
                TextBox txtN = new TextBox { Location = new Point(24, 212), Width = 435 };

                Button btnSave = new Button
                {
                    Text = "Save Transaction",
                    Location = new Point(245, 290),
                    Size = new Size(130, 40),
                    BackColor = Color.FromArgb(15, 23, 42),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    DialogResult = DialogResult.OK
                };
                btnSave.FlatAppearance.BorderSize = 0;

                Button btnCancel = new Button
                {
                    Text = "Cancel",
                    Location = new Point(383, 290),
                    Size = new Size(76, 40),
                    BackColor = Color.FromArgb(241, 245, 249),
                    ForeColor = Color.FromArgb(71, 85, 105),
                    FlatStyle = FlatStyle.Flat,
                    DialogResult = DialogResult.Cancel
                };
                btnCancel.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);

                void UpdateBalance()
                {
                    if (cmbBooking.SelectedItem is not Booking selected) return;
                    lblBalance.Text = $"Passenger: {selected.PassengerName}    Balance due: {selected.Balance:N2} {policies.Currency}";
                    numAmount.Maximum = Math.Max(numAmount.Minimum, selected.Balance);
                    numAmount.Value = numAmount.Maximum;
                }

                cmbBooking.SelectedIndexChanged += (_, _) => UpdateBalance();
                form.Controls.AddRange(new Control[] { lblBooking, cmbBooking, lblBalance, lblA, numAmount, lblM, cmbM, lblN, txtN, btnSave, btnCancel });
                form.AcceptButton = btnSave;
                form.CancelButton = btnCancel;
                int preselectIdx = preselectedBooking != null
                    ? eligibleBookings.FindIndex(b => b.BookingId.Equals(preselectedBooking.BookingId, StringComparison.OrdinalIgnoreCase))
                    : -1;
                cmbBooking.SelectedIndex = preselectIdx >= 0 ? preselectIdx : 0;

                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    var booking = (Booking)cmbBooking.SelectedItem!;

                    var newRecord = new PaymentRecord
                    {
                        BookingId = booking.BookingId,
                        TicketId = string.Empty,
                        PassengerName = booking.PassengerName,
                        RouteName = booking.RouteName,
                        Amount = numAmount.Value,
                        PaymentMethod = cmbM.SelectedItem?.ToString() ?? "Cash",
                        PaymentStatus = "Paid",
                        TransactionDate = DateTime.Now,
                        CashierName = _officerName,
                        Notes = txtN.Text.Trim()
                    };

                    try
                    {
                        PaymentStore.Add(newRecord);
                        PopulatePaymentsList();
                        PopulateBookingsList();
                        MessageBox.Show($"Payment receipt {newRecord.ReceiptNumber} created successfully!",
                            "Payment Recorded", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    catch (HttpRequestException ex)
                    {
                        MessageBox.Show(ex.Message, "Payment Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        private void PopulatePaymentsList()
        {
            lvPayments.Items.Clear();

            var allPayments = PaymentStore.GetAll();

            lblPayTotalVal.Text = $"{PaymentStore.GetTotalCollectionsToday():N2} ETB";
            lblPayCashVal.Text = $"{PaymentStore.GetCashTotalToday():N2} ETB";
            lblPayDigitalVal.Text = $"{PaymentStore.GetDigitalTotalToday():N2} ETB";
            lblPayRefundsVal.Text = $"{PaymentStore.GetRefundsTotalToday():N2} ETB";

            string search = txtSearchPayments.Text.Trim().ToLower();
            string statusFilter = cmbPaymentStatusFilter.SelectedItem?.ToString() ?? "All Statuses";
            string methodFilter = cmbPaymentMethodFilter.SelectedItem?.ToString() ?? "All Methods";

            var filtered = allPayments.Where(p =>
            {
                bool matchesSearch = string.IsNullOrEmpty(search) ||
                                     p.ReceiptNumber.ToLower().Contains(search) ||
                                     p.BookingId.ToLower().Contains(search) ||
                                     p.TicketId.ToLower().Contains(search) ||
                                     p.PassengerName.ToLower().Contains(search) ||
                                     p.RouteName.ToLower().Contains(search);

                bool matchesStatus = statusFilter == "All Statuses" || p.PaymentStatus.Equals(statusFilter, StringComparison.OrdinalIgnoreCase);
                bool matchesMethod = methodFilter == "All Methods" || p.PaymentMethod.Equals(methodFilter, StringComparison.OrdinalIgnoreCase);

                return matchesSearch && matchesStatus && matchesMethod;
            }).OrderByDescending(p => p.TransactionDate).ToList();

            foreach (var p in filtered)
            {
                var item = new ListViewItem(p.ReceiptNumber);
                item.SubItems.Add(p.BookingId);
                item.SubItems.Add(p.TicketId);
                item.SubItems.Add(p.PassengerName);
                item.SubItems.Add(p.RouteName);
                item.SubItems.Add($"{p.Amount:N2} ETB");
                item.SubItems.Add(p.PaymentMethod);
                item.SubItems.Add(p.PaymentStatus);
                item.SubItems.Add(p.TransactionDate.ToString("yyyy-MM-dd HH:mm"));
                item.SubItems.Add(p.CashierName);

                if (p.PaymentStatus.Equals("Refunded", StringComparison.OrdinalIgnoreCase))
                {
                    item.ForeColor = Color.FromArgb(148, 163, 184);
                }

                lvPayments.Items.Add(item);
            }

            lblPaymentCount.Text = $"Showing {filtered.Count} of {allPayments.Count} transactions";
        }

        #endregion

        #region 4. Booking History

        private void SetupBookingHistoryEvents()
        {
            cmbHistoryStatusFilter.Items.Clear();
            cmbHistoryStatusFilter.Items.AddRange(new object[] { "All Records", "Completed", "Cancelled", "Confirmed", "Pending" });
            cmbHistoryStatusFilter.SelectedIndex = 0;

            txtSearchHistory.TextChanged += (s, e) => PopulateBookingHistoryList();
            cmbHistoryStatusFilter.SelectedIndexChanged += (s, e) => PopulateBookingHistoryList();

            btnRefreshHistory.Click += (s, e) =>
            {
                txtSearchHistory.Clear();
                cmbHistoryStatusFilter.SelectedIndex = 0;
                PopulateBookingHistoryList();
            };

            btnViewHistoryDetails.Click += (s, e) => ViewSelectedHistoryDetails();
            lvBookingHistory.DoubleClick += (s, e) => ViewSelectedHistoryDetails();

            btnPrintHistoryPass.Click += (s, e) =>
            {
                if (lvBookingHistory.SelectedItems.Count == 0)
                {
                    MessageBox.Show("Please select a booking record from the history table to reprint pass.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string bookingId = lvBookingHistory.SelectedItems[0].Text;
                var b = BookingStore.GetById(bookingId);
                if (b == null) return;

                PrintBoardingPassPreview(b.BookingId, b.PassengerName, b.RouteName, b.TravelDate.ToString("yyyy-MM-dd"), b.DepartureTime, b.SeatNumbersDisplay, b.TotalAmount);
            };
        }

        private void ViewSelectedHistoryDetails()
        {
            if (lvBookingHistory.SelectedItems.Count == 0)
            {
                MessageBox.Show("Please select a booking record from history to view audit details.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string bookingId = lvBookingHistory.SelectedItems[0].Text;
            var b = BookingStore.GetById(bookingId);
            if (b == null) return;

            string details = $"=== BOOKING HISTORICAL ARCHIVE ===\n" +
                             $"Booking Reference: {b.BookingId}\n" +
                             $"Passenger: {b.PassengerName}\n" +
                             $"Phone Number: {b.PassengerPhone}\n" +
                             $"Route: {b.RouteName}\n" +
                             $"Travel Date: {b.TravelDate:yyyy-MM-dd}\n" +
                             $"Scheduled Departure: {b.DepartureTime}\n" +
                             $"Booked Seats: {b.SeatNumbersDisplay}\n" +
                             $"Total Amount: {b.TotalAmount:N2} ETB\n" +
                             $"Current Status: {b.BookingStatus}\n" +
                             $"Payment Status: {b.PaymentStatus}\n" +
                             $"Created At: {b.BookingDate:yyyy-MM-dd HH:mm:ss}\n" +
                             $"Archive State: {(b.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase) ? "Cancelled Record" : "Completed / Active Trip")}";

            MessageBox.Show(details, $"Historical Record - {b.BookingId}", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void PopulateBookingHistoryList()
        {
            lvBookingHistory.Items.Clear();

            var allBookings = BookingStore.GetAll();

            int total = allBookings.Count;
            int completed = allBookings.Count(b => b.BookingStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) || b.TravelDate < DateTime.Today);
            int cancelled = allBookings.Count(b => b.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase));

            lblMetricHistoryTotalVal.Text = total.ToString();
            lblMetricHistoryCompletedVal.Text = completed.ToString();
            lblMetricHistoryCancelledVal.Text = cancelled.ToString();

            string search = txtSearchHistory.Text.Trim().ToLower();
            string statusFilter = cmbHistoryStatusFilter.SelectedItem?.ToString() ?? "All Records";

            var filtered = allBookings.Where(b =>
            {
                bool matchesSearch = string.IsNullOrEmpty(search) ||
                                     b.BookingId.ToLower().Contains(search) ||
                                     b.PassengerName.ToLower().Contains(search) ||
                                     b.PassengerPhone.ToLower().Contains(search) ||
                                     b.RouteName.ToLower().Contains(search) ||
                                     b.SeatNumbersDisplay.ToLower().Contains(search);

                bool matchesStatus = statusFilter switch
                {
                    "Completed" => b.BookingStatus.Equals("Completed", StringComparison.OrdinalIgnoreCase) || b.TravelDate < DateTime.Today,
                    "Cancelled" => b.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase),
                    "Confirmed" => b.BookingStatus.Equals("Confirmed", StringComparison.OrdinalIgnoreCase),
                    "Pending" => b.BookingStatus.Equals("Pending", StringComparison.OrdinalIgnoreCase),
                    _ => true
                };

                return matchesSearch && matchesStatus;
            }).OrderByDescending(b => b.BookingDate).ToList();

            foreach (var b in filtered)
            {
                var item = new ListViewItem(b.BookingId);
                item.SubItems.Add(b.PassengerName);
                item.SubItems.Add(b.PassengerPhone);
                item.SubItems.Add(b.RouteName);
                item.SubItems.Add(b.TravelDate.ToString("yyyy-MM-dd"));
                item.SubItems.Add(b.DepartureTime);
                item.SubItems.Add(b.SeatNumbersDisplay);
                item.SubItems.Add($"{b.TotalAmount:N2} ETB");
                item.SubItems.Add(b.BookingStatus);
                item.SubItems.Add(b.PaymentStatus);

                if (b.BookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    item.ForeColor = Color.FromArgb(148, 163, 184);
                }

                lvBookingHistory.Items.Add(item);
            }

            lblHistoryCount.Text = $"Showing {filtered.Count} of {total} booking history records";
        }

        #endregion

        #region Print Helpers

        private void PrintBoardingPassPreview(string bookingId, string passenger, string route, string date, string time, string seats, decimal amount)
        {
            string pass = "================================================\n" +
                          "          DEBRE BERHAN BUS LINES                \n" +
                          "          OFFICIAL BOARDING PASS                \n" +
                          "================================================\n" +
                          $"BOOKING REF:  {bookingId}\n" +
                          $"PASSENGER:    {passenger}\n" +
                          $"ROUTE:        {route}\n" +
                          $"TRAVEL DATE:  {date}\n" +
                          $"DEPARTURE:    {time}\n" +
                          $"ASSIGNED SEAT(S): [ {seats} ]\n" +
                          $"TOTAL FARE:   {amount:N2} ETB\n" +
                          $"ISSUED BY:    {_officerName}\n" +
                          "------------------------------------------------\n" +
                          "Please present this pass at the boarding gate 30\n" +
                          "minutes before departure.\n" +
                          "================================================";

            MessageBox.Show(pass, $"Boarding Pass Preview - {bookingId}", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        #endregion
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Data;
using Bus_Ticket_mgmt.Models;

namespace Bus_Ticket_mgmt.Forms
{
    public partial class TicketOfficerDashboardForm
    {
        private Button btnNavOfficerFleet = null!;
        private Panel panelOfficerFleetRoutes = null!;
        private TabControl tabFleetRoutes = null!;
        private ProgressBar progressFleetRoutes = null!;

        // Tab 1: Scheduled Trips & Interactive Seat Layout
        private TextBox txtSearchOfficerTrips = null!;
        private DateTimePicker dtpOfficerTripDate = null!;
        private CheckBox chkOfficerTripDate = null!;
        private ListView lvOfficerTrips = null!;
        private Panel panelSeatMapCanvas = null!;
        private Label lblSeatMapHeader = null!;
        private Label lblSeatMapSummary = null!;
        private Button btnBookSelectedTrip = null!;

        // Tab 2: Registered Buses (Read-Only)
        private TextBox txtSearchOfficerBuses = null!;
        private ComboBox cmbOfficerBusStatus = null!;
        private ListView lvOfficerBuses = null!;

        // Tab 3: Available Routes (Read-Only)
        private TextBox txtSearchOfficerRoutes = null!;
        private ListView lvOfficerRoutes = null!;

        private List<TripSchedule> _officerTripsCache = new();
        private List<Bus> _officerBusesCache = new();
        private List<Route> _officerRoutesCache = new();
        private int _fleetLoadVersion;

        private void InitializeOfficerFleetRoutesView()
        {
            btnNavOfficerFleet = CreateOfficerSidebarButton("btnNavOfficerFleet", "🚌   Buses & Routes");

            panelOfficerFleetRoutes = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(248, 250, 252),
                Visible = false
            };

            var header = BuildOfficerViewHeader(
                "Buses, Routes & Seat Availability",
                "Read-only view of registered buses, active routes, trip schedules, and live seat maps.",
                ("Refresh", async (_, _) => await LoadOfficerFleetRoutesAsync()));

            progressFleetRoutes = new ProgressBar
            {
                Dock = DockStyle.Top,
                Height = 4,
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 25,
                Visible = false
            };

            var tabHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 12, 20, 16),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            tabFleetRoutes = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            tabFleetRoutes.TabPages.Add(BuildTripsAndSeatMapTab());
            tabFleetRoutes.TabPages.Add(BuildReadOnlyBusesTab());
            tabFleetRoutes.TabPages.Add(BuildReadOnlyRoutesTab());

            tabHost.Controls.Add(tabFleetRoutes);

            panelOfficerFleetRoutes.Controls.Add(tabHost);
            panelOfficerFleetRoutes.Controls.Add(progressFleetRoutes);
            panelOfficerFleetRoutes.Controls.Add(header);

            panelMain.Controls.Add(panelOfficerFleetRoutes);
        }

        private TabPage BuildTripsAndSeatMapTab()
        {
            var page = new TabPage("Scheduled Trips & Seat Layout") { BackColor = Color.FromArgb(248, 250, 252) };

            var split = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(8)
            };
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
            split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            split.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Left: Scheduled trips list + filter
            var leftPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(10), Margin = new Padding(0, 0, 8, 0) };
            var filterBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Padding = new Padding(0, 0, 0, 6),
                BackColor = Color.White
            };

            txtSearchOfficerTrips = new TextBox
            {
                Width = 210,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 3, 10, 3),
                PlaceholderText = "Search route, city, bus..."
            };
            txtSearchOfficerTrips.TextChanged += (_, _) => BindOfficerTrips();

            chkOfficerTripDate = new CheckBox
            {
                Text = "Date:",
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Margin = new Padding(0, 7, 4, 3)
            };
            chkOfficerTripDate.CheckedChanged += (_, _) =>
            {
                dtpOfficerTripDate.Enabled = chkOfficerTripDate.Checked;
                BindOfficerTrips();
            };

            dtpOfficerTripDate = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Width = 115,
                Margin = new Padding(0, 3, 0, 3),
                Enabled = false,
                Value = DateTime.Today
            };
            dtpOfficerTripDate.ValueChanged += (_, _) => BindOfficerTrips();

            filterBar.Controls.Add(txtSearchOfficerTrips);
            filterBar.Controls.Add(chkOfficerTripDate);
            filterBar.Controls.Add(dtpOfficerTripDate);

            lvOfficerTrips = CreateOfficerListView(
                ("Trip #", 75),
                ("Route", 180),
                ("Date", 90),
                ("Time", 75),
                ("Bus", 85),
                ("Available", 90),
                ("Fare (ETB)", 85),
                ("Status", 80));
            lvOfficerTrips.SelectedIndexChanged += async (_, _) => await RenderSelectedTripSeatLayoutAsync();

            leftPanel.Controls.Add(lvOfficerTrips);
            leftPanel.Controls.Add(filterBar);

            // Right: Visual 2x2 Bus Seat Layout Viewer (read-only availability check + quick book)
            var rightPanel = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(14), Margin = new Padding(8, 0, 0, 0) };

            lblSeatMapHeader = new Label
            {
                Text = "Bus Seat Layout",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Top,
                Height = 28
            };
            lblSeatMapSummary = new Label
            {
                Text = "Select a scheduled trip on the left to inspect available seats.",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Top,
                Height = 44
            };

            var legendBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Padding = new Padding(0, 2, 0, 6),
                BackColor = Color.White
            };
            legendBar.Controls.Add(CreateLegendBadge("Available", Color.FromArgb(236, 253, 245), Color.FromArgb(4, 120, 87)));
            legendBar.Controls.Add(CreateLegendBadge("Booked / Reserved", Color.FromArgb(226, 232, 240), Color.FromArgb(71, 85, 105)));

            panelSeatMapCanvas = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(12),
                BorderStyle = BorderStyle.FixedSingle
            };

            var bottomPanel = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = Color.White, Padding = new Padding(0, 8, 0, 0) };
            btnBookSelectedTrip = new Button
            {
                Text = "Book Seat on This Trip",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(13, 94, 234),
                FlatStyle = FlatStyle.Flat,
                Dock = DockStyle.Fill,
                Enabled = false,
                Cursor = Cursors.Hand
            };
            btnBookSelectedTrip.FlatAppearance.BorderSize = 0;
            btnBookSelectedTrip.Click += (_, _) => BookSelectedTripFromViewer();
            bottomPanel.Controls.Add(btnBookSelectedTrip);

            rightPanel.Controls.Add(panelSeatMapCanvas);
            rightPanel.Controls.Add(bottomPanel);
            rightPanel.Controls.Add(legendBar);
            rightPanel.Controls.Add(lblSeatMapSummary);
            rightPanel.Controls.Add(lblSeatMapHeader);

            split.Controls.Add(leftPanel, 0, 0);
            split.Controls.Add(rightPanel, 1, 0);
            page.Controls.Add(split);
            return page;
        }

        private TabPage BuildReadOnlyBusesTab()
        {
            var page = new TabPage("Registered Buses (Read-Only)") { BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(10) };

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 6)
            };
            txtSearchOfficerBuses = new TextBox
            {
                Width = 260,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 3, 10, 3),
                PlaceholderText = "Search plate #, manufacturer, model..."
            };
            txtSearchOfficerBuses.TextChanged += (_, _) => BindOfficerBuses();

            cmbOfficerBusStatus = new ComboBox
            {
                Width = 145,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 3, 0, 3)
            };
            cmbOfficerBusStatus.Items.AddRange(new object[] { "All Statuses", "Active", "Maintenance", "Inactive" });
            cmbOfficerBusStatus.SelectedIndex = 0;
            cmbOfficerBusStatus.SelectedIndexChanged += (_, _) => BindOfficerBuses();

            toolbar.Controls.Add(txtSearchOfficerBuses);
            toolbar.Controls.Add(cmbOfficerBusStatus);

            lvOfficerBuses = CreateOfficerListView(
                ("Bus ID", 90),
                ("Plate Number", 120),
                ("Manufacturer", 130),
                ("Model", 150),
                ("Bus Type", 110),
                ("Capacity", 80),
                ("Availability", 105),
                ("Assigned Trip", 180));

            page.Controls.Add(lvOfficerBuses);
            page.Controls.Add(toolbar);
            return page;
        }

        private TabPage BuildReadOnlyRoutesTab()
        {
            var page = new TabPage("Available Routes (Read-Only)") { BackColor = Color.FromArgb(248, 250, 252), Padding = new Padding(10) };

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 6)
            };
            txtSearchOfficerRoutes = new TextBox
            {
                Width = 300,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 3, 0, 3),
                PlaceholderText = "Search route name, origin, or destination..."
            };
            txtSearchOfficerRoutes.TextChanged += (_, _) => BindOfficerRoutes();
            toolbar.Controls.Add(txtSearchOfficerRoutes);

            lvOfficerRoutes = CreateOfficerListView(
                ("Route ID", 85),
                ("Route Name", 210),
                ("Origin", 130),
                ("Destination", 130),
                ("Distance (km)", 95),
                ("Est. Time", 105),
                ("Base Fare (ETB)", 110),
                ("Status", 85));

            page.Controls.Add(lvOfficerRoutes);
            page.Controls.Add(toolbar);
            return page;
        }

        private async void ShowOfficerFleetRoutesView()
        {
            HideAllViews();
            panelOfficerFleetRoutes.Visible = true;
            panelOfficerFleetRoutes.BringToFront();
            SetActiveNavButton(btnNavOfficerFleet);
            lblPageHeading.Text = "Buses, Routes & Seat Availability";
            await LoadOfficerFleetRoutesAsync();
        }

        private async Task LoadOfficerFleetRoutesAsync()
        {
            int version = ++_fleetLoadVersion;
            progressFleetRoutes.Visible = true;
            try
            {
                var tripsTask = Task.Run(TripScheduleStore.GetAll);
                var busesTask = Task.Run(BusStore.GetAll);
                var routesTask = Task.Run(RouteStore.GetAll);
                await Task.WhenAll(tripsTask, busesTask, routesTask);

                if (version != _fleetLoadVersion || IsDisposed) return;

                _officerTripsCache = tripsTask.Result;
                _officerBusesCache = busesTask.Result;
                _officerRoutesCache = routesTask.Result;

                BindOfficerTrips();
                BindOfficerBuses();
                BindOfficerRoutes();
            }
            catch (Exception ex)
            {
                if (version != _fleetLoadVersion || IsDisposed) return;
                MessageBox.Show($"Could not load bus and route information: {ex.Message}", "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (version == _fleetLoadVersion && !IsDisposed)
                {
                    progressFleetRoutes.Visible = false;
                }
            }
        }

        private void BindOfficerTrips()
        {
            if (lvOfficerTrips == null) return;
            string search = txtSearchOfficerTrips.Text.Trim().ToLowerInvariant();
            bool useDate = chkOfficerTripDate.Checked;
            DateTime targetDate = dtpOfficerTripDate.Value.Date;

            var routesById = _officerRoutesCache.ToDictionary(r => r.RouteId, StringComparer.OrdinalIgnoreCase);

            var filtered = _officerTripsCache
                .Where(t =>
                {
                    if (useDate && t.DepartureDate.Date != targetDate) return false;
                    if (string.IsNullOrEmpty(search)) return true;

                    routesById.TryGetValue(t.RouteId, out var route);
                    return t.RouteName.ToLowerInvariant().Contains(search) ||
                           t.BusPlate.ToLowerInvariant().Contains(search) ||
                           (route != null &&
                            (route.Source.ToLowerInvariant().Contains(search) ||
                             route.Destination.ToLowerInvariant().Contains(search)));
                })
                .OrderBy(t => t.DepartureDate)
                .ThenBy(t => t.DepartureTime)
                .ToList();

            lvOfficerTrips.BeginUpdate();
            lvOfficerTrips.Items.Clear();
            foreach (var t in filtered)
            {
                int availableSeats = Math.Max(0, t.TotalSeats - t.BookedSeats);
                var item = new ListViewItem(t.TripId) { Tag = t };
                item.SubItems.Add(t.RouteName);
                item.SubItems.Add(t.DepartureDate.ToString("yyyy-MM-dd"));
                item.SubItems.Add(t.DepartureTime);
                item.SubItems.Add(t.BusPlate);
                item.SubItems.Add($"{availableSeats} / {t.TotalSeats}");
                item.SubItems.Add($"{t.Fare:N2}");
                item.SubItems.Add(t.Status);
                lvOfficerTrips.Items.Add(item);
            }
            lvOfficerTrips.EndUpdate();

            if (lvOfficerTrips.Items.Count > 0)
            {
                lvOfficerTrips.Items[0].Selected = true;
            }
            else
            {
                panelSeatMapCanvas.Controls.Clear();
                lblSeatMapSummary.Text = "No trips matched your filter.";
                btnBookSelectedTrip.Enabled = false;
            }
        }

        private async Task RenderSelectedTripSeatLayoutAsync()
        {
            if (lvOfficerTrips.SelectedItems.Count == 0 ||
                lvOfficerTrips.SelectedItems[0].Tag is not TripSchedule trip)
            {
                btnBookSelectedTrip.Enabled = false;
                return;
            }

            btnBookSelectedTrip.Enabled = trip.Status.Equals("Scheduled", StringComparison.OrdinalIgnoreCase) &&
                                          trip.DepartureDate.Date >= DateTime.Today;
            lblSeatMapHeader.Text = $"Seat Map — Bus {trip.BusPlate}";
            lblSeatMapSummary.Text = $"{trip.RouteName} · {trip.DepartureDate:yyyy-MM-dd} {trip.DepartureTime} · Loading seats...";

            HashSet<int> bookedSeats;
            try
            {
                bookedSeats = await Task.Run(() => BookingStore.GetBookedSeats(trip.TripId));
            }
            catch
            {
                bookedSeats = new HashSet<int>();
            }

            if (IsDisposed) return;

            int available = Math.Max(0, trip.TotalSeats - bookedSeats.Count);
            lblSeatMapSummary.Text =
                $"{trip.RouteName} ({trip.DepartureDate:yyyy-MM-dd} {trip.DepartureTime})\n" +
                $"Available: {available} of {trip.TotalSeats} seats · Fare: {trip.Fare:N2} ETB";

            panelSeatMapCanvas.SuspendLayout();
            panelSeatMapCanvas.Controls.Clear();

            var driverBanner = new Label
            {
                Text = "FRONT · DRIVER",
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(30, 41, 59),
                Location = new Point(14, 10),
                Size = new Size(216, 26)
            };
            panelSeatMapCanvas.Controls.Add(driverBanner);

            // Standard 2x2 seating layout with center aisle
            const int btnSize = 44;
            const int gap = 6;
            int yStart = 46;
            for (int seat = 1; seat <= trip.TotalSeats; seat++)
            {
                int zeroIndex = seat - 1;
                int row = zeroIndex / 4;
                int col = zeroIndex % 4;
                int aisleOffset = col >= 2 ? 22 : 0;
                int x = 14 + (col * (btnSize + gap)) + aisleOffset;
                int y = yStart + (row * (btnSize + gap));

                bool isBooked = bookedSeats.Contains(seat);
                var seatTile = new Label
                {
                    Text = seat.ToString("D2"),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Location = new Point(x, y),
                    Size = new Size(btnSize, btnSize),
                    BorderStyle = BorderStyle.FixedSingle,
                    BackColor = isBooked ? Color.FromArgb(226, 232, 240) : Color.FromArgb(236, 253, 245),
                    ForeColor = isBooked ? Color.FromArgb(100, 116, 139) : Color.FromArgb(4, 120, 87)
                };
                panelSeatMapCanvas.Controls.Add(seatTile);
            }
            panelSeatMapCanvas.ResumeLayout();
        }

        private void BookSelectedTripFromViewer()
        {
            if (lvOfficerTrips.SelectedItems.Count == 0 ||
                lvOfficerTrips.SelectedItems[0].Tag is not TripSchedule trip)
            {
                return;
            }

            using var dialog = new BookingDialogForm(trip);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _ = LoadOfficerFleetRoutesAsync();
                PopulateBookingsList();
                MessageBox.Show("Booking created! Record payment from Bookings or Payments to confirm and issue tickets.", "Booking Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void BindOfficerBuses()
        {
            if (lvOfficerBuses == null) return;
            string search = txtSearchOfficerBuses.Text.Trim().ToLowerInvariant();
            string statusFilter = cmbOfficerBusStatus.SelectedItem?.ToString() ?? "All Statuses";

            var filtered = _officerBusesCache
                .Where(b =>
                    (statusFilter == "All Statuses" || b.Status.Equals(statusFilter, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrEmpty(search) ||
                     b.PlateNumber.ToLowerInvariant().Contains(search) ||
                     b.Manufacturer.ToLowerInvariant().Contains(search) ||
                     b.Model.ToLowerInvariant().Contains(search)))
                .ToList();

            lvOfficerBuses.BeginUpdate();
            lvOfficerBuses.Items.Clear();
            foreach (var b in filtered)
            {
                var item = new ListViewItem(b.BusId);
                item.SubItems.Add(b.PlateNumber);
                item.SubItems.Add(b.Manufacturer);
                item.SubItems.Add(b.Model);
                item.SubItems.Add(b.BusType);
                item.SubItems.Add(b.Capacity.ToString());
                item.SubItems.Add(b.Status);
                item.SubItems.Add(b.AssignedTrip);
                lvOfficerBuses.Items.Add(item);
            }
            lvOfficerBuses.EndUpdate();
        }

        private void BindOfficerRoutes()
        {
            if (lvOfficerRoutes == null) return;
            string search = txtSearchOfficerRoutes.Text.Trim().ToLowerInvariant();

            var filtered = _officerRoutesCache
                .Where(r =>
                    string.IsNullOrEmpty(search) ||
                    r.RouteName.ToLowerInvariant().Contains(search) ||
                    r.Source.ToLowerInvariant().Contains(search) ||
                    r.Destination.ToLowerInvariant().Contains(search))
                .ToList();

            lvOfficerRoutes.BeginUpdate();
            lvOfficerRoutes.Items.Clear();
            foreach (var r in filtered)
            {
                var item = new ListViewItem(r.RouteId);
                item.SubItems.Add(r.RouteName);
                item.SubItems.Add(r.Source);
                item.SubItems.Add(r.Destination);
                item.SubItems.Add(r.DistanceKm.ToString());
                item.SubItems.Add(r.EstimatedTime);
                item.SubItems.Add($"{r.BaseFare:N2}");
                item.SubItems.Add(r.Status);
                lvOfficerRoutes.Items.Add(item);
            }
            lvOfficerRoutes.EndUpdate();
        }

        private static Label CreateLegendBadge(string text, Color back, Color fore) => new()
        {
            Text = $"  {text}  ",
            BackColor = back,
            ForeColor = fore,
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            AutoSize = true,
            Padding = new Padding(4, 3, 4, 3),
            Margin = new Padding(0, 2, 8, 2)
        };
    }
}

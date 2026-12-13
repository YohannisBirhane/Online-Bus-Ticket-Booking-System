using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Data;
using Bus_Ticket_mgmt.Models;

namespace Bus_Ticket_mgmt.Forms
{
    public partial class BookingDialogForm : Form
    {
        private readonly bool isEditMode = false;
        private readonly Booking? editingBooking = null;
        private List<TripSchedule> availableTrips = new();
        private bool isInitializing = true;
        private int _maxSeatsPerBooking = 5;

        public BookingDialogForm()
        {
            InitializeComponent();
            isEditMode = false;
            LoadOperationalPolicies();
            SetupUI();
            PopulateDropdowns();
            GenerateNewBookingId();
            isInitializing = false;
            OnRouteChanged();
        }

        public BookingDialogForm(TripSchedule preselectedTrip) : this()
        {
            int idx = availableTrips.FindIndex(t => t.TripId.Equals(preselectedTrip.TripId, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                cmbRoute.SelectedIndex = idx;
            }
        }

        public BookingDialogForm(Booking bookingToEdit)
        {
            InitializeComponent();
            isEditMode = true;
            editingBooking = bookingToEdit;
            LoadOperationalPolicies();
            SetupUI();
            PopulateDropdowns();
            LoadBookingData(bookingToEdit);
            isInitializing = false;
            OnRouteChanged();
        }

        private void LoadOperationalPolicies()
        {
            try
            {
                var policies = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetOperationalPoliciesAsync());
                if (policies is { MaxSeatsPerBooking: > 0 })
                {
                    _maxSeatsPerBooking = policies.MaxSeatsPerBooking;
                }
            }
            catch
            {
                _maxSeatsPerBooking = 5;
            }
        }

        private void SetupUI()
        {
            // Title & border styling
            if (isEditMode)
            {
                lblDialogTitle.Text = $"Edit Booking - {editingBooking?.BookingId}";
                lblHeaderTitle.Text = $"Modify Booking ({editingBooking?.BookingId})";
                lblHeaderSubtitle.Text = "Update passenger reservation details, travel date, seat numbers, or status.";
                btnSave.Text = "💾  Update Booking";
            }
            else
            {
                lblDialogTitle.Text = "New Passenger Booking - Reservation Entry";
                lblHeaderTitle.Text = "New Passenger Booking";
                lblHeaderSubtitle.Text = "Enter passenger contact, route, scheduled travel date, and choose available seats.";
                btnSave.Text = "💾  Save Booking";
            }

            dtpTravelDate.MinDate = DateTime.Today;

            // Window drag on title bar
            panelTitleBar.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    WindowHelper.DragForm(this.Handle);
                }
            };
            lblDialogTitle.MouseDown += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    WindowHelper.DragForm(this.Handle);
                }
            };

            // Window controls
            btnClose.Click += (s, e) => this.DialogResult = DialogResult.Cancel;
            btnCancel.Click += (s, e) => this.DialogResult = DialogResult.Cancel;
            btnClear.Click += (s, e) => ClearFields();

            // Save action
            btnSave.Click += (s, e) => SaveBooking();

            // Seat selection changes trigger recalculations and prevent checking already-booked seats
            clbSeats.ItemCheck += (s, e) =>
            {
                if (e.Index >= 0 && e.Index < clbSeats.Items.Count &&
                    clbSeats.Items[e.Index]?.ToString()?.Contains("(Booked)") == true &&
                    e.NewValue == CheckState.Checked)
                {
                    e.NewValue = CheckState.Unchecked;
                    return;
                }

                this.BeginInvoke((MethodInvoker)delegate
                {
                    UpdateCalculations();
                });
            };

            if (!isEditMode)
            {
                cmbPassengerName.Width = 212;
                var btnQuickNewPassenger = new Button
                {
                    Text = "+ New",
                    Location = new Point(241, 149),
                    Size = new Size(64, 26),
                    BackColor = Color.FromArgb(13, 94, 234),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnQuickNewPassenger.FlatAppearance.BorderSize = 0;
                btnQuickNewPassenger.Click += (_, _) => RegisterPassengerInline();
                panelContent.Controls.Add(btnQuickNewPassenger);
            }

            // Route change updates fare and seat availability
            cmbRoute.SelectedIndexChanged += (s, e) =>
            {
                if (isInitializing) return;
                OnRouteChanged();
            };

            // Travel date change refreshes seat conflict checks
            dtpTravelDate.ValueChanged += (s, e) =>
            {
                if (isInitializing) return;
                RefreshSeatAvailability();
            };

            // Passenger selection auto-fills phone & email if matched from UserStore
            cmbPassengerName.SelectedIndexChanged += (s, e) =>
            {
                if (cmbPassengerName.SelectedItem is User user)
                {
                    txtPassengerPhone.Text = user.Phone;
                    txtPassengerEmail.Text = user.Email;
                }
            };
            txtPassengerPhone.ReadOnly = true;
            txtPassengerEmail.ReadOnly = true;

            // Fare change triggers total amount recalculation
            numFarePerSeat.ValueChanged += (s, e) => UpdateCalculations();

            // Status defaults
            cmbBookingStatus.SelectedItem = "Pending";
            cmbBookingStatus.Enabled = false;
            cmbPaymentStatus.SelectedItem = "Pending";
            cmbPaymentStatus.Enabled = false;
            cmbDepartureTime.SelectedIndex = 0; // 06:00 AM
        }

        private void PopulateDropdowns()
        {
            // 1. Passengers dropdown
            cmbPassengerName.Items.Clear();
            cmbPassengerName.DropDownStyle = ComboBoxStyle.DropDownList;
            var passengers = UserStore.GetAll().Where(u => u.Role == "Passenger" && u.Status == "Active").ToList();
            foreach (var p in passengers)
            {
                cmbPassengerName.Items.Add(p);
            }
            cmbPassengerName.DisplayMember = "FullName";

            // 2. Scheduled trips dropdown
            cmbRoute.Items.Clear();
            availableTrips = TripScheduleStore.GetAll()
                .Where(trip =>
                    (trip.Status == "Scheduled" && trip.DepartureDate.Date >= DateTime.Today) ||
                    (isEditMode && editingBooking != null &&
                      trip.RouteId == editingBooking.RouteId &&
                      trip.DepartureDate.Date == editingBooking.TravelDate.Date &&
                      trip.DepartureTime == editingBooking.DepartureTime &&
                      trip.BusPlate == editingBooking.AssignedBus))
                .OrderBy(trip => trip.DepartureDate)
                .ThenBy(trip => trip.DepartureTime)
                .ToList();
            foreach (var trip in availableTrips)
            {
                cmbRoute.Items.Add($"{trip.TripId}: {trip.RouteName} | {trip.DepartureDate:yyyy-MM-dd} {trip.DepartureTime} | {trip.BusPlate}");
            }

            if (cmbRoute.Items.Count > 0)
            {
                cmbRoute.SelectedIndex = 0;
            }

            // Show only buses and departure times assigned to scheduled trips.
            cmbAssignedBus.Items.Clear();
            foreach (var plate in availableTrips.Select(trip => trip.BusPlate).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                cmbAssignedBus.Items.Add(plate);
            }
            if (cmbAssignedBus.Items.Count > 0)
            {
                cmbAssignedBus.SelectedIndex = 0;
            }

            cmbDepartureTime.Items.Clear();
            foreach (var time in availableTrips.Select(trip => trip.DepartureTime).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                cmbDepartureTime.Items.Add(time);
            }
            if (cmbDepartureTime.Items.Count > 0)
            {
                cmbDepartureTime.SelectedIndex = 0;
            }

            dtpTravelDate.Enabled = false;
            cmbAssignedBus.Enabled = false;
            cmbDepartureTime.Enabled = false;
            numFarePerSeat.Enabled = false;
        }

        private void GenerateNewBookingId()
        {
            txtBookingId.Text = BookingStore.GenerateNextId();
        }

        private void OnRouteChanged()
        {
            var trip = GetSelectedTrip();
            if (trip != null)
            {
                numFarePerSeat.Value = Math.Min(numFarePerSeat.Maximum, trip.Fare);
                if (trip.DepartureDate.Date < dtpTravelDate.MinDate.Date)
                {
                    dtpTravelDate.MinDate = trip.DepartureDate.Date;
                }
                dtpTravelDate.Value = trip.DepartureDate.Date;

                int timeIndex = cmbDepartureTime.FindStringExact(trip.DepartureTime);
                if (timeIndex >= 0) cmbDepartureTime.SelectedIndex = timeIndex;
                int busIndex = cmbAssignedBus.FindStringExact(trip.BusPlate);
                if (busIndex >= 0) cmbAssignedBus.SelectedIndex = busIndex;
            }
            RefreshSeatAvailability();
        }

        private void RefreshSeatAvailability()
        {
            var selectedTrip = GetSelectedTrip();
            if (selectedTrip == null)
            {
                clbSeats.Items.Clear();
                UpdateCalculations();
                return;
            }

            var bookedSeats = BookingStore.GetBookedSeats(selectedTrip.TripId, editingBooking?.BookingId);

            // Remember user's currently selected seats
            var previouslyChecked = new HashSet<int>();
            for (int i = 0; i < clbSeats.Items.Count; i++)
            {
                if (clbSeats.GetItemChecked(i))
                {
                    if (int.TryParse(clbSeats.Items[i].ToString()?.Replace("Seat ", "").Split(' ')[0], out int seatNum))
                    {
                        previouslyChecked.Add(seatNum);
                    }
                }
            }

            clbSeats.BeginUpdate();
            clbSeats.Items.Clear();

            for (int seat = 1; seat <= selectedTrip.TotalSeats; seat++)
            {
                bool isTaken = bookedSeats.Contains(seat);
                string displayText = isTaken ? $"Seat {seat:D2} (Booked)" : $"Seat {seat:D2}";
                int idx = clbSeats.Items.Add(displayText);

                if (isTaken)
                {
                    // Taken by someone else
                    clbSeats.SetItemChecked(idx, false);
                }
                else if (previouslyChecked.Contains(seat) || (editingBooking != null && editingBooking.Seats.Contains(seat)))
                {
                    clbSeats.SetItemChecked(idx, true);
                }
            }
            clbSeats.EndUpdate();

            UpdateCalculations();
        }

        private TripSchedule? GetSelectedTrip()
        {
            int index = cmbRoute.SelectedIndex;
            return index >= 0 && index < availableTrips.Count ? availableTrips[index] : null;
        }

        private void UpdateCalculations()
        {
            var selectedSeats = GetSelectedSeatNumbers();
            int count = selectedSeats.Count;
            txtSeatCount.Text = count.ToString();

            decimal total = numFarePerSeat.Value * count;
            txtTotalAmount.Text = $"{total:N2} ETB";

            if (count > 0)
            {
                lblSelectedSeatsPreview.Text = $"Selected ({count}): " + string.Join(", ", selectedSeats.Select(s => $"Seat {s}"));
                lblSelectedSeatsPreview.ForeColor = Color.FromArgb(22, 163, 74);
            }
            else
            {
                lblSelectedSeatsPreview.Text = "Selected Seats: None chosen (please check at least 1 seat)";
                lblSelectedSeatsPreview.ForeColor = Color.FromArgb(220, 38, 38);
            }
        }

        private List<int> GetSelectedSeatNumbers()
        {
            var list = new List<int>();
            for (int i = 0; i < clbSeats.Items.Count; i++)
            {
                if (clbSeats.GetItemChecked(i))
                {
                    string text = clbSeats.Items[i].ToString() ?? "";
                    if (!text.Contains("(Booked)"))
                    {
                        string numPart = text.Replace("Seat ", "").Trim();
                        if (int.TryParse(numPart, out int num))
                        {
                            list.Add(num);
                        }
                    }
                }
            }
            return list.OrderBy(n => n).ToList();
        }

        private void LoadBookingData(Booking b)
        {
            txtBookingId.Text = b.BookingId;
            var passenger = cmbPassengerName.Items.Cast<User>()
                .FirstOrDefault(user => user.Email.Equals(b.PassengerEmail, StringComparison.OrdinalIgnoreCase));
            if (passenger != null)
            {
                cmbPassengerName.SelectedItem = passenger;
            }

            // Match the exact scheduled trip associated with the booking.
            for (int i = 0; i < availableTrips.Count; i++)
            {
                var trip = availableTrips[i];
                if (trip.RouteId == b.RouteId &&
                    trip.DepartureDate.Date == b.TravelDate.Date &&
                    trip.DepartureTime == b.DepartureTime &&
                    trip.BusPlate == b.AssignedBus)
                {
                    cmbRoute.SelectedIndex = i;
                    break;
                }
            }

            if (b.TravelDate >= dtpTravelDate.MinDate)
            {
                dtpTravelDate.Value = b.TravelDate;
            }
            else
            {
                dtpTravelDate.MinDate = b.TravelDate;
                dtpTravelDate.Value = b.TravelDate;
            }

            int timeIndex = cmbDepartureTime.FindStringExact(b.DepartureTime);
            if (timeIndex >= 0) cmbDepartureTime.SelectedIndex = timeIndex;
            int busIndex = cmbAssignedBus.FindStringExact(b.AssignedBus);
            if (busIndex >= 0) cmbAssignedBus.SelectedIndex = busIndex;
            numFarePerSeat.Value = b.FarePerSeat;
            cmbBookingStatus.SelectedItem = b.BookingStatus;
            cmbPaymentStatus.SelectedItem = b.PaymentStatus;
            txtNotes.Text = b.Notes;
        }

        private void ClearFields()
        {
            if (!isEditMode)
            {
                GenerateNewBookingId();
            }
            cmbPassengerName.SelectedIndex = -1;
            cmbPassengerName.Text = "";
            txtPassengerPhone.Text = "";
            txtPassengerEmail.Text = "";
            var selectedTrip = GetSelectedTrip();
            if (selectedTrip != null)
            {
                dtpTravelDate.Value = selectedTrip.DepartureDate.Date;
            }
            txtNotes.Text = "";

            for (int i = 0; i < clbSeats.Items.Count; i++)
            {
                clbSeats.SetItemChecked(i, false);
            }
            UpdateCalculations();
        }

        private void SaveBooking()
        {
            string bookingId = txtBookingId.Text.Trim();
            if (cmbPassengerName.SelectedItem is not User passenger)
            {
                MessageBox.Show("Select a registered passenger. Register new passengers from Passenger Management.",
                    "Passenger Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cmbPassengerName.Focus();
                return;
            }
            string passengerName = passenger.FullName;
            string phone = passenger.Phone;
            string email = passenger.Email;
            string bookingStatus = cmbBookingStatus.SelectedItem?.ToString() ?? "Confirmed";
            string paymentStatus = cmbPaymentStatus.SelectedItem?.ToString() ?? "Paid";

            if (bookingStatus.Equals("Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("Use the booking cancellation action to cancel a booking.", "Cancellation Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 1. Validation
            if (string.IsNullOrWhiteSpace(bookingId))
            {
                MessageBox.Show("Booking Reference is required.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtBookingId.Focus();
                return;
            }

            if (!BookingStore.IsBookingReferenceUnique(bookingId, isEditMode ? editingBooking?.BookingId : null))
            {
                MessageBox.Show($"Booking Reference '{bookingId}' already exists. Please generate a unique ID.", "Duplicate Reference", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtBookingId.Focus();
                return;
            }

            var selectedTrip = GetSelectedTrip();
            if (selectedTrip == null)
            {
                MessageBox.Show("Select a scheduled trip from the database.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cmbRoute.Focus();
                return;
            }

            var selectedRoute = RouteStore.GetById(selectedTrip.RouteId);
            if (selectedRoute == null || selectedRoute.Status != "Active")
            {
                MessageBox.Show("The route for the selected trip is unavailable or inactive.", "Route Inactive", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cmbRoute.Focus();
                return;
            }

            var selectedSeats = GetSelectedSeatNumbers();
            if (selectedSeats.Count == 0)
            {
                MessageBox.Show("Please select at least one available seat to reserve.", "Seat Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                clbSeats.Focus();
                return;
            }
            if (selectedSeats.Count > _maxSeatsPerBooking)
            {
                MessageBox.Show($"System booking policy allows a maximum of {_maxSeatsPerBooking} seat(s) per booking.", "Seat Limit Exceeded", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                clbSeats.Focus();
                return;
            }

            if (numFarePerSeat.Value <= 0)
            {
                MessageBox.Show("Fare per seat must be greater than zero.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                numFarePerSeat.Focus();
                return;
            }

            // Conflict Check: Double-check that none of the chosen seats have been booked in the meantime
            var currentlyBooked = BookingStore.GetBookedSeats(selectedTrip.TripId, isEditMode ? editingBooking?.BookingId : null);
            var conflictingSeats = selectedSeats.Where(s => currentlyBooked.Contains(s)).ToList();
            if (conflictingSeats.Count > 0)
            {
                string conflictStr = string.Join(", ", conflictingSeats.Select(s => $"Seat {s}"));
                MessageBox.Show($"The following seat(s) are already booked for this trip and travel date:\n\n{conflictStr}\n\nPlease select alternative seats.", "Seat Conflict Detected", MessageBoxButtons.OK, MessageBoxIcon.Error);
                RefreshSeatAvailability();
                return;
            }

            // 2. Build or update model
            if (isEditMode && editingBooking != null)
            {
                editingBooking.PassengerName = passengerName;
                editingBooking.PassengerPhone = phone;
                editingBooking.PassengerEmail = email;
                editingBooking.RouteId = selectedRoute.RouteId;
                editingBooking.RouteName = selectedRoute.RouteName;
                editingBooking.Source = selectedRoute.Source;
                editingBooking.Destination = selectedRoute.Destination;
                editingBooking.TravelDate = selectedTrip.DepartureDate.Date;
                editingBooking.DepartureTime = selectedTrip.DepartureTime;
                editingBooking.AssignedBus = selectedTrip.BusPlate;
                editingBooking.Seats = selectedSeats;
                editingBooking.FarePerSeat = numFarePerSeat.Value;
                editingBooking.TotalAmount = numFarePerSeat.Value * selectedSeats.Count;
                editingBooking.BookingStatus = bookingStatus;
                editingBooking.PaymentStatus = paymentStatus;
                editingBooking.Notes = txtNotes.Text.Trim();

                try
                {
                    if (!BookingStore.Update(editingBooking))
                    {
                        MessageBox.Show("The API did not confirm the booking update.", "Update Failed",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                }
                catch (HttpRequestException ex)
                {
                    MessageBox.Show(ex.Message, "Booking Update Failed",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                MessageBox.Show($"Booking '{editingBooking.BookingId}' for {passengerName} has been successfully updated!\n\nSeats: {editingBooking.SeatNumbersDisplay}\nTotal: {editingBooking.TotalAmount:N2} ETB", "Booking Updated", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                Booking newBooking = new Booking(
                    bookingId,
                    passengerName,
                    phone,
                    email,
                    selectedRoute.RouteId,
                    selectedRoute.RouteName,
                    selectedRoute.Source,
                    selectedRoute.Destination,
                    selectedTrip.DepartureDate.Date,
                    selectedTrip.DepartureTime,
                    selectedTrip.BusPlate,
                    selectedSeats,
                    numFarePerSeat.Value,
                    bookingStatus,
                    paymentStatus,
                    txtNotes.Text.Trim()
                );

                try
                {
                    BookingStore.Add(newBooking);
                }
                catch (HttpRequestException ex)
                {
                    MessageBox.Show(ex.Message, "Booking Creation Failed",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                MessageBox.Show($"Booking '{newBooking.BookingId}' created successfully for {passengerName}!\n\nRoute: {newBooking.FullRouteDisplay}\nSeats: {newBooking.SeatNumbersDisplay}\nTotal Fare: {newBooking.TotalAmount:N2} ETB ({paymentStatus})", "Booking Confirmed", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void RegisterPassengerInline()
        {
            using var dialog = new PassengerDialogForm();
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                var passenger = dialog.Passenger;
                UserStore.Add(passenger);

                cmbPassengerName.Items.Clear();
                var passengers = UserStore.GetAll()
                    .Where(u => u.Role == "Passenger" && u.Status == "Active")
                    .ToList();
                foreach (var p in passengers)
                {
                    cmbPassengerName.Items.Add(p);
                }
                cmbPassengerName.DisplayMember = "FullName";

                var created = passengers.FirstOrDefault(u =>
                    u.Email.Equals(passenger.Email, StringComparison.OrdinalIgnoreCase));
                if (created != null)
                {
                    cmbPassengerName.SelectedItem = created;
                    txtPassengerPhone.Text = created.Phone;
                    txtPassengerEmail.Text = created.Email;
                }
            }
            catch (HttpRequestException ex)
            {
                MessageBox.Show(ex.Message, "Passenger Registration Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen borderPen = new Pen(Color.FromArgb(15, 23, 42), 1))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, this.Width - 1, this.Height - 1);
            }
        }
    }
}

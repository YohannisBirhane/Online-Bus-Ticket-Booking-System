using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Data;

namespace Bus_Ticket_mgmt.Forms
{
    public partial class AdminDashboardForm
    {
        private Panel panelPaymentManagement = null!;
        private DataGridView dgvPayments = null!;
        private TextBox txtSearchPayments = null!;
        private ComboBox cmbPaymentMethodFilter = null!;
        private ComboBox cmbPaymentStatusFilter = null!;
        private ComboBox cmbPaymentDateFilter = null!;
        private DateTimePicker dtpPaymentDate = null!;
        private Button btnRefreshPayments = null!;
        private Button btnViewRefundedOnly = null!;
        private Button btnViewPaymentDetails = null!;
        private ProgressBar progressPayments = null!;

        private Label lblPayMetricTotalVal = null!;
        private Label lblPayMetricTotalSub = null!;
        private Label lblPayMetricCashVal = null!;
        private Label lblPayMetricCashSub = null!;
        private Label lblPayMetricDigitalVal = null!;
        private Label lblPayMetricDigitalSub = null!;
        private Label lblPayMetricRefundVal = null!;
        private Label lblPayMetricRefundSub = null!;
        private Label lblPayMetricStatusVal = null!;
        private Label lblPayMetricStatusSub = null!;
        private Label lblPaymentsCount = null!;

        private List<PaymentRecord> _cachedPayments = new();
        private bool _isResettingPaymentFilters;
        private int _paymentLoadVersion;
        private Font? _paymentStatusBoldFont;

        private void InitializePaymentManagement()
        {
            panelPaymentManagement = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(248, 250, 252),
                Visible = false
            };
            panelPaymentManagement.Disposed += (_, _) => _paymentStatusBoldFont?.Dispose();

            var header = BuildPaymentHeader();
            var metricsBar = BuildPaymentMetricsBar();
            var toolbar = BuildPaymentToolbar();

            progressPayments = new ProgressBar
            {
                Dock = DockStyle.Top,
                Height = 4,
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 25,
                Visible = false
            };

            var gridContainer = BuildPaymentGrid();
            var actionBar = BuildPaymentActionBar();

            // WinForms Dock order: Fill first, Bottom second, Tops in bottom-to-top reverse order.
            panelPaymentManagement.Controls.Add(gridContainer);
            panelPaymentManagement.Controls.Add(actionBar);
            panelPaymentManagement.Controls.Add(progressPayments);
            panelPaymentManagement.Controls.Add(toolbar);
            panelPaymentManagement.Controls.Add(metricsBar);
            panelPaymentManagement.Controls.Add(header);

            this.panelMain.Controls.Add(panelPaymentManagement);
        }

        private Panel BuildPaymentHeader()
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

            var titleStack = new Panel { Dock = DockStyle.Left, Width = 520, BackColor = Color.White };
            var title = new Label
            {
                Text = "Payment & Revenue Monitoring",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(0, 0),
                AutoSize = true
            };
            var subtitle = new Label
            {
                Text = "Audit transactions, monitor statuses, and track Cash, Digital, and Refund totals.",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(0, 27),
                AutoSize = true
            };
            titleStack.Controls.Add(title);
            titleStack.Controls.Add(subtitle);

            var headerActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                Width = 310,
                FlowDirection = FlowDirection.RightToLeft,
                WrapContents = false,
                Padding = new Padding(0, 4, 0, 0),
                BackColor = Color.White
            };

            btnRefreshPayments = new Button
            {
                Text = "Refresh",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(15, 23, 42),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(110, 36),
                Margin = new Padding(8, 0, 0, 0),
                Cursor = Cursors.Hand
            };
            btnRefreshPayments.FlatAppearance.BorderSize = 0;
            btnRefreshPayments.Click += async (s, e) => await LoadPaymentsFromDatabaseAsync();

            btnViewRefundedOnly = new Button
            {
                Text = "View Refunded",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(185, 28, 28),
                BackColor = Color.FromArgb(254, 242, 242),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(145, 36),
                Margin = new Padding(0),
                Cursor = Cursors.Hand
            };
            btnViewRefundedOnly.FlatAppearance.BorderColor = Color.FromArgb(252, 165, 165);
            btnViewRefundedOnly.Click += (s, e) => ToggleRefundedOnlyFilter();

            headerActions.Controls.Add(btnRefreshPayments);
            headerActions.Controls.Add(btnViewRefundedOnly);

            header.Controls.Add(titleStack);
            header.Controls.Add(headerActions);
            return header;
        }

        private TableLayoutPanel BuildPaymentMetricsBar()
        {
            var metricsBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 104,
                ColumnCount = 5,
                RowCount = 1,
                Padding = new Padding(20, 10, 20, 6),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            for (int i = 0; i < 5; i++)
            {
                metricsBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            }
            metricsBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var (cTotal, vTotal, sTotal) = CreatePaymentMetricCard(
                "Total Revenue Collected", "0.00 ETB", "Successful payments (net)", Color.FromArgb(16, 185, 129));
            lblPayMetricTotalVal = vTotal;
            lblPayMetricTotalSub = sTotal;

            var (cCash, vCash, sCash) = CreatePaymentMetricCard(
                "Cash Collected", "0.00 ETB", "0 cash transactions", Color.FromArgb(13, 94, 234));
            lblPayMetricCashVal = vCash;
            lblPayMetricCashSub = sCash;

            var (cDigital, vDigital, sDigital) = CreatePaymentMetricCard(
                "Digital Collected", "0.00 ETB", "Telebirr / CBE Birr / Card", Color.FromArgb(99, 102, 241));
            lblPayMetricDigitalVal = vDigital;
            lblPayMetricDigitalSub = sDigital;

            var (cRefund, vRefund, sRefund) = CreatePaymentMetricCard(
                "Refunded Payments", "0.00 ETB", "0 refunded transactions", Color.FromArgb(239, 68, 68));
            lblPayMetricRefundVal = vRefund;
            lblPayMetricRefundSub = sRefund;

            var (cStatus, vStatus, sStatus) = CreatePaymentMetricCard(
                "Status Monitor", "0 / 0 / 0", "Paid · Pending · Failed", Color.FromArgb(245, 158, 11));
            lblPayMetricStatusVal = vStatus;
            lblPayMetricStatusSub = sStatus;

            metricsBar.Controls.Add(cTotal, 0, 0);
            metricsBar.Controls.Add(cCash, 1, 0);
            metricsBar.Controls.Add(cDigital, 2, 0);
            metricsBar.Controls.Add(cRefund, 3, 0);
            metricsBar.Controls.Add(cStatus, 4, 0);
            return metricsBar;
        }

        private static (Panel Card, Label ValueLabel, Label SubtitleLabel) CreatePaymentMetricCard(
            string title,
            string initialVal,
            string subtitle,
            Color accentColor)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(4, 0, 4, 0),
                Padding = new Padding(14, 10, 10, 8)
            };
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var bounds = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using var path = CardPanel.GetRoundedRectanglePath(bounds, 8);
                using var fill = new SolidBrush(Color.White);
                using var border = new Pen(Color.FromArgb(226, 232, 240), 1);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);

                using var accentBrush = new SolidBrush(accentColor);
                e.Graphics.FillRectangle(accentBrush, 0, 12, 4, Math.Max(12, card.Height - 24));
            };

            var lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(14, 8),
                AutoSize = true
            };

            var lblValue = new Label
            {
                Text = initialVal,
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(14, 28),
                AutoSize = true
            };

            var lblSub = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 8f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(14, 58),
                AutoSize = true
            };

            card.Controls.Add(lblTitle);
            card.Controls.Add(lblValue);
            card.Controls.Add(lblSub);
            return (card, lblValue, lblSub);
        }

        private Panel BuildPaymentToolbar()
        {
            var toolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(24, 10, 24, 6),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            var controlsFlow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.FromArgb(248, 250, 252)
            };

            txtSearchPayments = new TextBox
            {
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(15, 23, 42),
                Width = 250,
                Margin = new Padding(0, 2, 10, 0),
                PlaceholderText = "Search txn ID, passenger, or ticket #..."
            };
            txtSearchPayments.TextChanged += (s, e) => ApplyPaymentFilters();

            cmbPaymentMethodFilter = new ComboBox
            {
                Font = new Font("Segoe UI", 9.5f),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 135,
                Margin = new Padding(0, 2, 10, 0)
            };
            cmbPaymentMethodFilter.Items.AddRange(new object[]
            {
                "All Methods",
                "Cash",
                "Digital (All)",
                "Telebirr",
                "CBE Birr",
                "Chapa",
                "Card"
            });
            cmbPaymentMethodFilter.SelectedIndex = 0;
            cmbPaymentMethodFilter.SelectedIndexChanged += (s, e) => ApplyPaymentFilters();

            cmbPaymentStatusFilter = new ComboBox
            {
                Font = new Font("Segoe UI", 9.5f),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 130,
                Margin = new Padding(0, 2, 10, 0)
            };
            cmbPaymentStatusFilter.Items.AddRange(new object[]
            {
                "All Statuses",
                "Paid",
                "Pending",
                "Failed",
                "Refunded",
                "Cancelled"
            });
            cmbPaymentStatusFilter.SelectedIndex = 0;
            cmbPaymentStatusFilter.SelectedIndexChanged += (s, e) =>
            {
                SyncRefundButtonState();
                ApplyPaymentFilters();
            };

            cmbPaymentDateFilter = new ComboBox
            {
                Font = new Font("Segoe UI", 9.5f),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 128,
                Margin = new Padding(0, 2, 8, 0)
            };
            cmbPaymentDateFilter.Items.AddRange(new object[]
            {
                "All Dates",
                "Today",
                "Last 7 Days",
                "This Month",
                "Specific Date"
            });
            cmbPaymentDateFilter.SelectedIndex = 0;
            cmbPaymentDateFilter.SelectedIndexChanged += (s, e) =>
            {
                bool isSpecific = cmbPaymentDateFilter.SelectedItem?.ToString() == "Specific Date";
                dtpPaymentDate.Enabled = isSpecific;
                dtpPaymentDate.Visible = isSpecific;
                ApplyPaymentFilters();
            };

            dtpPaymentDate = new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                Font = new Font("Segoe UI", 9.5f),
                Width = 112,
                Value = DateTime.Today,
                Enabled = false,
                Visible = false,
                Margin = new Padding(0, 2, 10, 0)
            };
            dtpPaymentDate.ValueChanged += (s, e) => ApplyPaymentFilters();

            var btnResetFilters = new Button
            {
                Text = "Reset Filters",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(51, 65, 85),
                BackColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(96, 28),
                Margin = new Padding(0, 1, 12, 0),
                Cursor = Cursors.Hand
            };
            btnResetFilters.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            btnResetFilters.Click += (s, e) => ResetPaymentFilters();

            lblPaymentsCount = new Label
            {
                Text = "Showing 0 of 0 transactions",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(100, 116, 139),
                AutoSize = true,
                Margin = new Padding(4, 7, 0, 0)
            };

            controlsFlow.Controls.Add(txtSearchPayments);
            controlsFlow.Controls.Add(cmbPaymentMethodFilter);
            controlsFlow.Controls.Add(cmbPaymentStatusFilter);
            controlsFlow.Controls.Add(cmbPaymentDateFilter);
            controlsFlow.Controls.Add(dtpPaymentDate);
            controlsFlow.Controls.Add(btnResetFilters);
            controlsFlow.Controls.Add(lblPaymentsCount);

            toolbar.Controls.Add(controlsFlow);
            return toolbar;
        }

        private Panel BuildPaymentGrid()
        {
            var gridContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 6, 24, 8),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            dgvPayments = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                GridColor = Color.FromArgb(226, 232, 240),
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false,
                RowTemplate = { Height = 34 }
            };
            dgvPayments.ColumnHeadersHeight = 36;
            dgvPayments.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(241, 245, 249);
            dgvPayments.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(30, 41, 59);
            dgvPayments.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            dgvPayments.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
            dgvPayments.DefaultCellStyle.ForeColor = Color.FromArgb(15, 23, 42);
            dgvPayments.DefaultCellStyle.SelectionBackColor = Color.FromArgb(219, 234, 254);
            dgvPayments.DefaultCellStyle.SelectionForeColor = Color.FromArgb(15, 23, 42);
            dgvPayments.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);

            dgvPayments.CellFormatting += DgvPayments_CellFormatting;
            dgvPayments.SelectionChanged += (s, e) => UpdatePaymentSelectionButtons();
            dgvPayments.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0) ViewSelectedPaymentDetails();
            };

            gridContainer.Controls.Add(dgvPayments);
            return gridContainer;
        }

        private Panel BuildPaymentActionBar()
        {
            var actionBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 58,
                BackColor = Color.White,
                Padding = new Padding(24, 9, 24, 9)
            };
            actionBar.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1);
                e.Graphics.DrawLine(pen, 0, 0, actionBar.Width, 0);
            };

            btnViewPaymentDetails = new Button
            {
                Text = "View Payment Details",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(13, 94, 234),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(185, 38),
                Location = new Point(24, 10),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            btnViewPaymentDetails.FlatAppearance.BorderSize = 0;
            btnViewPaymentDetails.Click += (s, e) => ViewSelectedPaymentDetails();

            var lblPolicyNote = new Label
            {
                Text = "Revenue includes Paid (Successful) transactions only; Refunded, Pending, and Failed records are excluded.",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                AutoSize = true,
                Location = new Point(228, 20)
            };

            actionBar.Controls.Add(btnViewPaymentDetails);
            actionBar.Controls.Add(lblPolicyNote);
            return actionBar;
        }

        public async void ShowPaymentManagementView()
        {
            HideAllPanels();
            panelPaymentManagement.Visible = true;
            panelPaymentManagement.BringToFront();
            SetActiveSidebarButton(btnNavPayments);
            lblPageHeading.Text = "Payment & Financial Monitoring";
            if (lblPageSubHeading != null)
            {
                lblPageSubHeading.Text = "View all payment transactions, channel breakdown, revenue, and refunds.";
            }
            await LoadPaymentsFromDatabaseAsync();
        }

        public async void PopulatePaymentsList()
        {
            await LoadPaymentsFromDatabaseAsync();
        }

        private async Task LoadPaymentsFromDatabaseAsync()
        {
            if (dgvPayments == null) return;

            int requestVersion = ++_paymentLoadVersion;
            SetPaymentLoading(true);
            try
            {
                var records = await Task.Run(PaymentStore.GetAll);
                if (requestVersion != _paymentLoadVersion || IsDisposed) return;

                _cachedPayments = records
                    .OrderByDescending(record => record.TransactionDate)
                    .ToList();
                ApplyPaymentFilters();
            }
            catch (Exception ex)
            {
                if (requestVersion != _paymentLoadVersion || IsDisposed) return;
                MessageBox.Show(
                    $"Could not load payment records from the database API: {ex.Message}",
                    "Payment Load Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            finally
            {
                if (requestVersion == _paymentLoadVersion && !IsDisposed)
                {
                    SetPaymentLoading(false);
                }
            }
        }

        private void ApplyPaymentFilters()
        {
            if (dgvPayments == null || _isResettingPaymentFilters) return;

            var dateScoped = _cachedPayments.Where(MatchesDateFilter).ToList();
            UpdatePaymentMetrics(dateScoped);

            string search = txtSearchPayments?.Text.Trim().ToLowerInvariant() ?? string.Empty;
            string methodFilter = cmbPaymentMethodFilter?.SelectedItem?.ToString() ?? "All Methods";
            string statusFilter = cmbPaymentStatusFilter?.SelectedItem?.ToString() ?? "All Statuses";

            var filtered = dateScoped.Where(payment =>
                MatchesSearchFilter(payment, search) &&
                MatchesMethodFilter(payment, methodFilter) &&
                MatchesStatusFilter(payment, statusFilter)).ToList();

            BindPaymentsGrid(filtered);

            if (lblPaymentsCount != null)
            {
                lblPaymentsCount.Text = $"Showing {filtered.Count} of {_cachedPayments.Count} transactions";
            }
        }

        private bool MatchesDateFilter(PaymentRecord payment)
        {
            string dateMode = cmbPaymentDateFilter?.SelectedItem?.ToString() ?? "All Dates";
            DateTime txDate = payment.TransactionDate.Date;
            DateTime today = DateTime.Today;

            return dateMode switch
            {
                "Today" => txDate == today,
                "Last 7 Days" => txDate >= today.AddDays(-6) && txDate <= today,
                "This Month" => txDate.Year == today.Year && txDate.Month == today.Month,
                "Specific Date" => txDate == dtpPaymentDate.Value.Date,
                _ => true
            };
        }

        private static bool MatchesSearchFilter(PaymentRecord payment, string search)
        {
            if (string.IsNullOrEmpty(search)) return true;

            return payment.ReceiptNumber.ToLowerInvariant().Contains(search) ||
                   payment.PassengerName.ToLowerInvariant().Contains(search) ||
                   payment.TicketId.ToLowerInvariant().Contains(search) ||
                   payment.BookingId.ToLowerInvariant().Contains(search);
        }

        private static bool MatchesMethodFilter(PaymentRecord payment, string methodFilter)
        {
            return methodFilter switch
            {
                "All Methods" => true,
                "Cash" => !PaymentStore.IsDigitalMethod(payment.PaymentMethod),
                "Digital (All)" => PaymentStore.IsDigitalMethod(payment.PaymentMethod),
                _ => payment.PaymentMethod.Equals(methodFilter, StringComparison.OrdinalIgnoreCase)
            };
        }

        private static bool MatchesStatusFilter(PaymentRecord payment, string statusFilter)
        {
            if (statusFilter == "All Statuses") return true;
            return PaymentStore.NormalizeStatus(payment.PaymentStatus)
                .Equals(statusFilter, StringComparison.OrdinalIgnoreCase);
        }

        private void UpdatePaymentMetrics(IReadOnlyList<PaymentRecord> scopeRecords)
        {
            var summary = PaymentStore.Summarize(scopeRecords);
            string dateLabel = cmbPaymentDateFilter?.SelectedItem?.ToString() ?? "All Dates";
            string scopeSuffix = dateLabel == "All Dates" ? "all time" : dateLabel.ToLowerInvariant();

            if (lblPayMetricTotalVal != null) lblPayMetricTotalVal.Text = $"{summary.TotalRevenueCollected:N2} ETB";
            if (lblPayMetricTotalSub != null) lblPayMetricTotalSub.Text = $"{summary.PaidCount} paid ({scopeSuffix})";

            if (lblPayMetricCashVal != null) lblPayMetricCashVal.Text = $"{summary.CashRevenue:N2} ETB";
            if (lblPayMetricCashSub != null) lblPayMetricCashSub.Text = $"{summary.CashCount} cash transactions";

            if (lblPayMetricDigitalVal != null) lblPayMetricDigitalVal.Text = $"{summary.DigitalRevenue:N2} ETB";
            if (lblPayMetricDigitalSub != null) lblPayMetricDigitalSub.Text = $"{summary.DigitalCount} digital transactions";

            if (lblPayMetricRefundVal != null) lblPayMetricRefundVal.Text = $"{summary.RefundedTotal:N2} ETB";
            if (lblPayMetricRefundSub != null) lblPayMetricRefundSub.Text = $"{summary.RefundedCount} refunded records";

            if (lblPayMetricStatusVal != null) lblPayMetricStatusVal.Text = $"{summary.PaidCount} / {summary.PendingCount} / {summary.FailedCount}";
            if (lblPayMetricStatusSub != null) lblPayMetricStatusSub.Text = "Paid · Pending · Failed";
        }

        private void BindPaymentsGrid(List<PaymentRecord> records)
        {
            var table = new DataTable();
            table.Columns.Add("Transaction ID");
            table.Columns.Add("Booking Ref");
            table.Columns.Add("Ticket #");
            table.Columns.Add("Passenger Name");
            table.Columns.Add("Route");
            table.Columns.Add("Amount (ETB)");
            table.Columns.Add("Method");
            table.Columns.Add("Channel");
            table.Columns.Add("Status");
            table.Columns.Add("Date & Time");
            table.Columns.Add("Processed By");

            foreach (var r in records)
            {
                table.Rows.Add(
                    r.ReceiptNumber,
                    r.BookingId,
                    string.IsNullOrWhiteSpace(r.TicketId) ? "—" : r.TicketId,
                    r.PassengerName,
                    r.RouteName,
                    r.Amount.ToString("N2"),
                    r.PaymentMethod,
                    PaymentStore.GetMethodCategory(r.PaymentMethod),
                    r.PaymentStatus,
                    r.TransactionDate.ToString("yyyy-MM-dd HH:mm"),
                    string.IsNullOrWhiteSpace(r.CashierName) ? "Online / Mobile" : r.CashierName
                );
            }

            dgvPayments.DataSource = table;
            if (dgvPayments.Columns.Contains("Amount (ETB)"))
            {
                dgvPayments.Columns["Amount (ETB)"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            }
            if (dgvPayments.Columns.Contains("Channel"))
            {
                dgvPayments.Columns["Channel"]!.FillWeight = 65;
            }
            if (dgvPayments.Columns.Contains("Status"))
            {
                dgvPayments.Columns["Status"]!.FillWeight = 75;
            }

            UpdatePaymentSelectionButtons();
        }

        private void DgvPayments_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (dgvPayments.Columns[e.ColumnIndex].Name != "Status" || e.Value == null) return;

            string status = e.Value.ToString() ?? string.Empty;
            (Color bg, Color fg) = GetPaymentStatusColors(status);
            e.CellStyle!.BackColor = bg;
            e.CellStyle.ForeColor = fg;
            _paymentStatusBoldFont ??= new Font(dgvPayments.DefaultCellStyle.Font ?? dgvPayments.Font, FontStyle.Bold);
            e.CellStyle.Font = _paymentStatusBoldFont;
        }

        private static (Color Back, Color Fore) GetPaymentStatusColors(string status) =>
            PaymentStore.NormalizeStatus(status).ToLowerInvariant() switch
            {
                "paid" => (Color.FromArgb(236, 253, 245), Color.FromArgb(4, 120, 87)),
                "pending" => (Color.FromArgb(255, 251, 235), Color.FromArgb(180, 83, 9)),
                "failed" => (Color.FromArgb(254, 242, 242), Color.FromArgb(185, 28, 28)),
                "refunded" => (Color.FromArgb(241, 245, 249), Color.FromArgb(71, 85, 105)),
                _ => (Color.FromArgb(248, 250, 252), Color.FromArgb(100, 116, 139))
            };

        private void ToggleRefundedOnlyFilter()
        {
            if (cmbPaymentStatusFilter == null) return;
            bool currentlyRefunded = cmbPaymentStatusFilter.SelectedItem?.ToString() == "Refunded";
            cmbPaymentStatusFilter.SelectedItem = currentlyRefunded ? "All Statuses" : "Refunded";
        }

        private void SyncRefundButtonState()
        {
            if (btnViewRefundedOnly == null || cmbPaymentStatusFilter == null) return;
            bool isRefunded = cmbPaymentStatusFilter.SelectedItem?.ToString() == "Refunded";
            btnViewRefundedOnly.Text = isRefunded ? "Show All Statuses" : "View Refunded";
            btnViewRefundedOnly.BackColor = isRefunded
                ? Color.FromArgb(185, 28, 28)
                : Color.FromArgb(254, 242, 242);
            btnViewRefundedOnly.ForeColor = isRefunded
                ? Color.White
                : Color.FromArgb(185, 28, 28);
        }

        private void ResetPaymentFilters()
        {
            _isResettingPaymentFilters = true;
            try
            {
                txtSearchPayments.Text = string.Empty;
                cmbPaymentMethodFilter.SelectedIndex = 0;
                cmbPaymentStatusFilter.SelectedIndex = 0;
                cmbPaymentDateFilter.SelectedIndex = 0;
                dtpPaymentDate.Value = DateTime.Today;
                dtpPaymentDate.Enabled = false;
                dtpPaymentDate.Visible = false;
                SyncRefundButtonState();
            }
            finally
            {
                _isResettingPaymentFilters = false;
            }
            ApplyPaymentFilters();
        }

        private void SetPaymentLoading(bool isLoading)
        {
            if (progressPayments != null) progressPayments.Visible = isLoading;
            if (btnRefreshPayments != null) btnRefreshPayments.Enabled = !isLoading;
        }

        private void UpdatePaymentSelectionButtons()
        {
            if (btnViewPaymentDetails == null || dgvPayments == null) return;
            btnViewPaymentDetails.Enabled = dgvPayments.SelectedRows.Count > 0;
        }

        private PaymentRecord? GetSelectedPaymentRecord()
        {
            if (dgvPayments == null || dgvPayments.SelectedRows.Count == 0) return null;
            string transactionId = dgvPayments.SelectedRows[0].Cells["Transaction ID"].Value?.ToString() ?? string.Empty;
            return _cachedPayments.FirstOrDefault(p =>
                p.ReceiptNumber.Equals(transactionId, StringComparison.OrdinalIgnoreCase));
        }

        private void ViewSelectedPaymentDetails()
        {
            var payment = GetSelectedPaymentRecord();
            if (payment == null)
            {
                MessageBox.Show("Please select a transaction to view details.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var dialog = new Form
            {
                Text = $"Payment Details - {payment.ReceiptNumber}",
                Size = new Size(500, 500),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Padding = new Padding(24, 20, 24, 16)
            };

            var (statusBg, statusFg) = GetPaymentStatusColors(payment.PaymentStatus);

            var lblHeader = new Label
            {
                Text = payment.ReceiptNumber,
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(24, 18),
                AutoSize = true
            };

            var lblStatusBadge = new Label
            {
                Text = $"  {payment.PaymentStatus.ToUpperInvariant()}  ",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BackColor = statusBg,
                ForeColor = statusFg,
                Location = new Point(24, 48),
                Padding = new Padding(4, 3, 4, 3),
                AutoSize = true
            };

            var detailsGrid = new TableLayoutPanel
            {
                Location = new Point(24, 86),
                Size = new Size(436, 310),
                ColumnCount = 2,
                RowCount = 10,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            detailsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            detailsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));

            var rows = new (string Label, string Value)[]
            {
                ("Amount", $"{payment.Amount:N2} ETB"),
                ("Method / Channel", $"{payment.PaymentMethod} ({PaymentStore.GetMethodCategory(payment.PaymentMethod)})"),
                ("Revenue Impact", PaymentStore.IsPaidStatus(payment.PaymentStatus)
                    ? "Included in Total Revenue Collected"
                    : PaymentStore.IsRefundedStatus(payment.PaymentStatus)
                        ? "Refunded (Excluded from Total Revenue)"
                        : "Excluded (Pending / Not Completed)"),
                ("Transaction Date", payment.TransactionDate.ToString("yyyy-MM-dd HH:mm:ss")),
                ("Passenger Name", payment.PassengerName),
                ("Booking Reference", payment.BookingId),
                ("Ticket Number(s)", string.IsNullOrWhiteSpace(payment.TicketId) ? "Not Issued" : payment.TicketId),
                ("Route", payment.RouteName),
                ("Processed By", string.IsNullOrWhiteSpace(payment.CashierName) ? "Online / Mobile Self-Service" : payment.CashierName),
                ("Notes", string.IsNullOrWhiteSpace(payment.Notes) ? "None" : payment.Notes)
            };

            for (int i = 0; i < rows.Length; i++)
            {
                detailsGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 10f));
                detailsGrid.Controls.Add(new Label
                {
                    Text = rows[i].Label,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(71, 85, 105),
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(8, 0, 4, 0)
                }, 0, i);
                detailsGrid.Controls.Add(new Label
                {
                    Text = rows[i].Value,
                    Font = new Font("Segoe UI", 9f),
                    ForeColor = Color.FromArgb(15, 23, 42),
                    Dock = DockStyle.Fill,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Padding = new Padding(8, 0, 8, 0),
                    AutoEllipsis = true
                }, 1, i);
            }

            var btnCloseDialog = new Button
            {
                Text = "Close",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(15, 23, 42),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(100, 36),
                Location = new Point(360, 412),
                DialogResult = DialogResult.OK,
                Cursor = Cursors.Hand
            };
            btnCloseDialog.FlatAppearance.BorderSize = 0;

            dialog.AcceptButton = btnCloseDialog;
            dialog.CancelButton = btnCloseDialog;
            dialog.Controls.Add(lblHeader);
            dialog.Controls.Add(lblStatusBadge);
            dialog.Controls.Add(detailsGrid);
            dialog.Controls.Add(btnCloseDialog);
            dialog.ShowDialog(this);
        }
    }
}

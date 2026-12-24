using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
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
        private Label lblPayStatusSummary = null!;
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

            btnViewRefundedOnly = CreateAdminActionButton("View Refunded");
            btnViewRefundedOnly.BackColor = Color.FromArgb(254, 242, 242);
            btnViewRefundedOnly.ForeColor = Color.FromArgb(185, 28, 28);
            btnViewRefundedOnly.FlatAppearance.BorderColor = Color.FromArgb(252, 165, 165);
            btnViewRefundedOnly.Click += (s, e) => ToggleRefundedOnlyFilter();

            btnRefreshPayments = CreateAdminActionButton("Refresh", isPrimary: true);
            btnRefreshPayments.Click += async (s, e) => await LoadPaymentsFromDatabaseAsync();

            var header = BuildAdminPageHeader(
                "Payment & Revenue Monitoring",
                "Audit all payment transactions, Cash vs Digital channels, statuses, and refunds.",
                btnViewRefundedOnly,
                btnRefreshPayments);

            var metricsBar = BuildPaymentMetricsBar();
            var toolbar = BuildPaymentToolbar();
            var statusStrip = BuildPaymentStatusStrip();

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

            // WinForms Dock order: Fill first, Bottom second, Tops in reverse order.
            panelPaymentManagement.Controls.Add(gridContainer);
            panelPaymentManagement.Controls.Add(actionBar);
            panelPaymentManagement.Controls.Add(progressPayments);
            panelPaymentManagement.Controls.Add(statusStrip);
            panelPaymentManagement.Controls.Add(toolbar);
            panelPaymentManagement.Controls.Add(metricsBar);
            panelPaymentManagement.Controls.Add(header);

            this.panelMain.Controls.Add(panelPaymentManagement);
        }

        private TableLayoutPanel BuildPaymentMetricsBar()
        {
            var metricsBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(19, 12, 19, 4),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            for (int i = 0; i < 4; i++)
            {
                metricsBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            }
            metricsBar.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var (cTotal, vTotal, sTotal) = CreateAdminMetricCard(
                "Total Revenue Collected", "0.00 ETB", "Successful payments (net)", Color.FromArgb(16, 185, 129));
            lblPayMetricTotalVal = vTotal;
            lblPayMetricTotalSub = sTotal;

            var (cCash, vCash, sCash) = CreateAdminMetricCard(
                "Cash Payments", "0.00 ETB", "0 cash transactions", Color.FromArgb(13, 94, 234));
            lblPayMetricCashVal = vCash;
            lblPayMetricCashSub = sCash;

            var (cDigital, vDigital, sDigital) = CreateAdminMetricCard(
                "Digital Payments", "0.00 ETB", "Telebirr / CBE / Chapa / Card", Color.FromArgb(99, 102, 241));
            lblPayMetricDigitalVal = vDigital;
            lblPayMetricDigitalSub = sDigital;

            var (cRefund, vRefund, sRefund) = CreateAdminMetricCard(
                "Refunded Payments", "0.00 ETB", "0 refunded transactions", Color.FromArgb(239, 68, 68));
            lblPayMetricRefundVal = vRefund;
            lblPayMetricRefundSub = sRefund;

            metricsBar.Controls.Add(cTotal, 0, 0);
            metricsBar.Controls.Add(cCash, 1, 0);
            metricsBar.Controls.Add(cDigital, 2, 0);
            metricsBar.Controls.Add(cRefund, 3, 0);
            return metricsBar;
        }

        private FlowLayoutPanel BuildPaymentToolbar()
        {
            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Padding = new Padding(24, 8, 24, 4),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            txtSearchPayments = new TextBox
            {
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(15, 23, 42),
                Width = 250,
                Margin = new Padding(0, 4, 10, 4),
                PlaceholderText = "Search txn ID, passenger, or ticket #..."
            };
            txtSearchPayments.TextChanged += (s, e) => ApplyPaymentFilters();

            cmbPaymentMethodFilter = new ComboBox
            {
                Font = new Font("Segoe UI", 9.5f),
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = 140,
                Margin = new Padding(0, 4, 10, 4)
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
                Width = 135,
                Margin = new Padding(0, 4, 10, 4)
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
                Width = 135,
                Margin = new Padding(0, 4, 8, 4)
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
                Width = 120,
                Value = DateTime.Today,
                Enabled = false,
                Visible = false,
                Margin = new Padding(0, 4, 10, 4)
            };
            dtpPaymentDate.ValueChanged += (s, e) => ApplyPaymentFilters();

            var btnResetFilters = CreateAdminActionButton("Reset Filters");
            btnResetFilters.MinimumSize = new Size(105, 32);
            btnResetFilters.Padding = new Padding(10, 4, 10, 4);
            btnResetFilters.Margin = new Padding(0, 2, 10, 4);
            btnResetFilters.Click += (s, e) => ResetPaymentFilters();

            toolbar.Controls.Add(txtSearchPayments);
            toolbar.Controls.Add(cmbPaymentMethodFilter);
            toolbar.Controls.Add(cmbPaymentStatusFilter);
            toolbar.Controls.Add(cmbPaymentDateFilter);
            toolbar.Controls.Add(dtpPaymentDate);
            toolbar.Controls.Add(btnResetFilters);
            return toolbar;
        }

        private Panel BuildPaymentStatusStrip()
        {
            var strip = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(24, 2, 24, 6),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65f));
            strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35f));
            strip.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            lblPayStatusSummary = new Label
            {
                Text = "Status Monitor:  Paid: 0   •   Pending: 0   •   Failed: 0   •   Refunded: 0",
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                AutoSize = true,
                Dock = DockStyle.Left,
                Margin = new Padding(0)
            };

            lblPaymentsCount = new Label
            {
                Text = "Showing 0 of 0 transactions",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(100, 116, 139),
                AutoSize = true,
                Dock = DockStyle.Right,
                TextAlign = ContentAlignment.MiddleRight,
                Margin = new Padding(0)
            };

            strip.Controls.Add(lblPayStatusSummary, 0, 0);
            strip.Controls.Add(lblPaymentsCount, 1, 0);
            return strip;
        }

        private Panel BuildPaymentGrid()
        {
            var gridContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 4, 24, 10),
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
                RowTemplate = { Height = 36 }
            };
            dgvPayments.ColumnHeadersHeight = 38;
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
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.White,
                Padding = new Padding(24, 10, 24, 10)
            };
            actionBar.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1);
                e.Graphics.DrawLine(pen, 0, 0, actionBar.Width, 0);
            };

            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White,
                Margin = new Padding(0)
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            btnViewPaymentDetails = CreateAdminActionButton("View Payment Details", isPrimary: true);
            btnViewPaymentDetails.BackColor = Color.FromArgb(13, 94, 234);
            btnViewPaymentDetails.Enabled = false;
            btnViewPaymentDetails.Margin = new Padding(0, 0, 16, 0);
            btnViewPaymentDetails.Click += (s, e) => ViewSelectedPaymentDetails();

            var lblPolicyNote = new Label
            {
                Text = "Revenue includes Paid (Successful) transactions only; Refunded, Pending, and Failed records are excluded.",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0)
            };

            row.Controls.Add(btnViewPaymentDetails, 0, 0);
            row.Controls.Add(lblPolicyNote, 1, 0);
            actionBar.Controls.Add(row);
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

            if (lblPayStatusSummary != null)
            {
                lblPayStatusSummary.Text =
                    $"Status Monitor:   Paid: {summary.PaidCount}   •   Pending: {summary.PendingCount}   •   Failed: {summary.FailedCount}   •   Refunded: {summary.RefundedCount}";
            }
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
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White,
                Padding = new Padding(24, 20, 24, 18)
            };

            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                RowCount = 4,
                BackColor = Color.White
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            var (statusBg, statusFg) = GetPaymentStatusColors(payment.PaymentStatus);

            root.Controls.Add(new Label
            {
                Text = payment.ReceiptNumber,
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            }, 0, 0);

            root.Controls.Add(new Label
            {
                Text = $"  {payment.PaymentStatus.ToUpperInvariant()}  ",
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                BackColor = statusBg,
                ForeColor = statusFg,
                Padding = new Padding(6, 4, 6, 4),
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 14)
            }, 0, 1);

            var detailsGrid = new TableLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
                BackColor = Color.FromArgb(248, 250, 252),
                MinimumSize = new Size(460, 0),
                Margin = new Padding(0, 0, 0, 14)
            };
            detailsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 165));
            detailsGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 310));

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

            detailsGrid.RowCount = rows.Length;
            for (int i = 0; i < rows.Length; i++)
            {
                detailsGrid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                detailsGrid.Controls.Add(new Label
                {
                    Text = rows[i].Label,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(71, 85, 105),
                    AutoSize = true,
                    Padding = new Padding(8, 7, 8, 7)
                }, 0, i);
                detailsGrid.Controls.Add(new Label
                {
                    Text = rows[i].Value,
                    Font = new Font("Segoe UI", 9f),
                    ForeColor = Color.FromArgb(15, 23, 42),
                    AutoSize = true,
                    MaximumSize = new Size(300, 0),
                    Padding = new Padding(8, 7, 8, 7)
                }, 1, i);
            }
            root.Controls.Add(detailsGrid, 0, 2);

            var btnCloseDialog = CreateAdminActionButton("Close", isPrimary: true);
            btnCloseDialog.DialogResult = DialogResult.OK;
            btnCloseDialog.Anchor = AnchorStyles.Right;
            root.Controls.Add(btnCloseDialog, 0, 3);

            dialog.AcceptButton = btnCloseDialog;
            dialog.CancelButton = btnCloseDialog;
            dialog.Controls.Add(root);
            dialog.ShowDialog(this);
        }
    }
}

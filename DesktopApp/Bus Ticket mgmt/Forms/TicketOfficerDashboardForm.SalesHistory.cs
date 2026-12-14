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
        private Button btnNavOfficerSales = null!;
        private Panel panelOfficerSales = null!;
        private ProgressBar progressOfficerSales = null!;

        private Label lblSalesDailyVal = null!;
        private Label lblSalesDailySub = null!;
        private Label lblSalesTotalVal = null!;
        private Label lblSalesTotalSub = null!;
        private Label lblSalesCashDigitalVal = null!;
        private Label lblSalesCashDigitalSub = null!;
        private Label lblSalesCancelledVal = null!;
        private Label lblSalesCancelledSub = null!;

        private ComboBox cmbSalesDateScope = null!;
        private TextBox txtSalesSearch = null!;
        private ListView lvMyTicketSales = null!;
        private ListView lvMyTransactions = null!;
        private ListView lvMyCancelledTickets = null!;

        private List<Ticket> _myTicketsCache = new();
        private List<PaymentRecord> _myPaymentsCache = new();
        private int _salesLoadVersion;

        private void InitializeOfficerSalesHistoryView()
        {
            btnNavOfficerSales = CreateOfficerSidebarButton("btnNavOfficerSales", "📊   My Sales");

            panelOfficerSales = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(248, 250, 252),
                Visible = false
            };

            var header = BuildOfficerViewHeader(
                "My Sales & Transaction History",
                $"Personal ticket sales, revenue collected, and cancelled tickets for {_officerName}.",
                ("Refresh", async (_, _) => await LoadOfficerSalesHistoryAsync()));

            progressOfficerSales = new ProgressBar
            {
                Dock = DockStyle.Top,
                Height = 4,
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 25,
                Visible = false
            };

            var metricsBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 96,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(16, 10, 16, 4),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            for (int i = 0; i < 4; i++)
            {
                metricsBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            }
            metricsBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var (c1, v1, s1) = CreateOfficerMetricCard("Daily Ticket Sales", "0", "0.00 ETB collected today", Color.FromArgb(13, 94, 234));
            lblSalesDailyVal = v1;
            lblSalesDailySub = s1;

            var (c2, v2, s2) = CreateOfficerMetricCard("Total Money Collected", "0.00 ETB", "0 active tickets sold", Color.FromArgb(16, 185, 129));
            lblSalesTotalVal = v2;
            lblSalesTotalSub = s2;

            var (c3, v3, s3) = CreateOfficerMetricCard("Cash / Digital Split", "0 / 0 ETB", "0 cash · 0 digital txns", Color.FromArgb(99, 102, 241));
            lblSalesCashDigitalVal = v3;
            lblSalesCashDigitalSub = s3;

            var (c4, v4, s4) = CreateOfficerMetricCard("Cancelled Tickets", "0", "0 refunded transactions", Color.FromArgb(239, 68, 68));
            lblSalesCancelledVal = v4;
            lblSalesCancelledSub = s4;

            metricsBar.Controls.Add(c1, 0, 0);
            metricsBar.Controls.Add(c2, 1, 0);
            metricsBar.Controls.Add(c3, 2, 0);
            metricsBar.Controls.Add(c4, 3, 0);

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(20, 6, 20, 6),
                WrapContents = true,
                BackColor = Color.FromArgb(248, 250, 252)
            };
            txtSalesSearch = new TextBox
            {
                Width = 270,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 4, 10, 4),
                PlaceholderText = "Search ticket #, receipt #, passenger..."
            };
            txtSalesSearch.TextChanged += (_, _) => BindOfficerSalesTables();

            cmbSalesDateScope = new ComboBox
            {
                Width = 155,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f),
                Margin = new Padding(0, 4, 10, 4)
            };
            cmbSalesDateScope.Items.AddRange(new object[] { "All Dates", "Today", "Last 7 Days", "This Month" });
            cmbSalesDateScope.SelectedIndex = 0;
            cmbSalesDateScope.SelectedIndexChanged += (_, _) => BindOfficerSalesTables();

            toolbar.Controls.Add(txtSalesSearch);
            toolbar.Controls.Add(cmbSalesDateScope);

            var tabsHost = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 4, 20, 16),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            var tabs = new TabControl { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };

            lvMyTicketSales = CreateOfficerListView(
                ("Ticket #", 120),
                ("Booking Ref", 110),
                ("Passenger", 150),
                ("Route", 180),
                ("Seat", 70),
                ("Fare (ETB)", 95),
                ("Payment", 85),
                ("Status", 85),
                ("Issued Date", 130));
            var pageSales = new TabPage("My Ticket Sales") { BackColor = Color.White, Padding = new Padding(6) };
            pageSales.Controls.Add(lvMyTicketSales);

            lvMyTransactions = CreateOfficerListView(
                ("Receipt #", 125),
                ("Booking Ref", 110),
                ("Ticket #", 120),
                ("Passenger", 150),
                ("Method", 90),
                ("Channel", 75),
                ("Amount (ETB)", 100),
                ("Status", 85),
                ("Date & Time", 130));
            var pageTransactions = new TabPage("My Transactions") { BackColor = Color.White, Padding = new Padding(6) };
            pageTransactions.Controls.Add(lvMyTransactions);

            lvMyCancelledTickets = CreateOfficerListView(
                ("Ticket #", 120),
                ("Booking Ref", 110),
                ("Passenger", 150),
                ("Route", 180),
                ("Seat", 70),
                ("Fare (ETB)", 95),
                ("Issued Date", 130));
            var pageCancelled = new TabPage("Cancelled Tickets") { BackColor = Color.White, Padding = new Padding(6) };
            pageCancelled.Controls.Add(lvMyCancelledTickets);

            tabs.TabPages.Add(pageSales);
            tabs.TabPages.Add(pageTransactions);
            tabs.TabPages.Add(pageCancelled);
            tabsHost.Controls.Add(tabs);

            panelOfficerSales.Controls.Add(tabsHost);
            panelOfficerSales.Controls.Add(toolbar);
            panelOfficerSales.Controls.Add(metricsBar);
            panelOfficerSales.Controls.Add(progressOfficerSales);
            panelOfficerSales.Controls.Add(header);

            panelMain.Controls.Add(panelOfficerSales);
        }

        private async void ShowOfficerSalesHistoryView()
        {
            HideAllViews();
            panelOfficerSales.Visible = true;
            panelOfficerSales.BringToFront();
            SetActiveNavButton(btnNavOfficerSales);
            lblPageHeading.Text = "My Sales & Transaction History";
            await LoadOfficerSalesHistoryAsync();
        }

        private async Task LoadOfficerSalesHistoryAsync()
        {
            int version = ++_salesLoadVersion;
            progressOfficerSales.Visible = true;
            try
            {
                var ticketsTask = Task.Run(TicketStore.GetAll);
                var paymentsTask = Task.Run(PaymentStore.GetAll);
                await Task.WhenAll(ticketsTask, paymentsTask);

                if (version != _salesLoadVersion || IsDisposed) return;

                _myTicketsCache = ticketsTask.Result;
                _myPaymentsCache = paymentsTask.Result;
                BindOfficerSalesTables();
            }
            catch (Exception ex)
            {
                if (version != _salesLoadVersion || IsDisposed) return;
                MessageBox.Show($"Could not load personal sales history: {ex.Message}", "Sales Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (version == _salesLoadVersion && !IsDisposed)
                {
                    progressOfficerSales.Visible = false;
                }
            }
        }

        private void BindOfficerSalesTables()
        {
            if (lvMyTicketSales == null) return;

            string scope = cmbSalesDateScope.SelectedItem?.ToString() ?? "All Dates";
            string search = txtSalesSearch.Text.Trim().ToLowerInvariant();
            DateTime today = DateTime.Today;

            bool MatchesScope(DateTime dt) => scope switch
            {
                "Today" => dt.Date == today,
                "Last 7 Days" => dt.Date >= today.AddDays(-6) && dt.Date <= today,
                "This Month" => dt.Year == today.Year && dt.Month == today.Month,
                _ => true
            };

            // Daily & overall metrics from officer's personal DB records
            int dailyTicketCount = _myTicketsCache.Count(t =>
                t.IssuedDate.Date == today && !t.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase));
            decimal dailyCollected = PaymentStore.Summarize(_myPaymentsCache.Where(p => p.TransactionDate.Date == today)).TotalRevenueCollected;

            var scopedPayments = _myPaymentsCache.Where(p => MatchesScope(p.TransactionDate)).ToList();
            var scopedPaySummary = PaymentStore.Summarize(scopedPayments);

            var scopedTickets = _myTicketsCache.Where(t => MatchesScope(t.IssuedDate)).ToList();
            var activeScopedTickets = scopedTickets.Where(t => !t.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)).ToList();
            var cancelledScopedTickets = scopedTickets.Where(t => t.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)).ToList();

            lblSalesDailyVal.Text = dailyTicketCount.ToString();
            lblSalesDailySub.Text = $"{dailyCollected:N2} ETB collected today";

            lblSalesTotalVal.Text = $"{scopedPaySummary.TotalRevenueCollected:N2} ETB";
            lblSalesTotalSub.Text = $"{activeScopedTickets.Count} active tickets ({scope.ToLowerInvariant()})";

            lblSalesCashDigitalVal.Text = $"{scopedPaySummary.CashRevenue:N0} / {scopedPaySummary.DigitalRevenue:N0} ETB";
            lblSalesCashDigitalSub.Text = $"{scopedPaySummary.CashCount} cash · {scopedPaySummary.DigitalCount} digital txns";

            lblSalesCancelledVal.Text = cancelledScopedTickets.Count.ToString();
            lblSalesCancelledSub.Text = $"{scopedPaySummary.RefundedCount} refunded ({scopedPaySummary.RefundedTotal:N2} ETB)";

            var filteredTickets = scopedTickets.Where(t =>
                string.IsNullOrEmpty(search) ||
                t.TicketId.ToLowerInvariant().Contains(search) ||
                t.BookingId.ToLowerInvariant().Contains(search) ||
                t.PassengerName.ToLowerInvariant().Contains(search) ||
                t.RouteName.ToLowerInvariant().Contains(search))
                .OrderByDescending(t => t.IssuedDate)
                .ToList();

            lvMyTicketSales.BeginUpdate();
            lvMyTicketSales.Items.Clear();
            foreach (var t in filteredTickets)
            {
                var item = new ListViewItem(t.TicketId);
                item.SubItems.Add(t.BookingId);
                item.SubItems.Add(t.PassengerName);
                item.SubItems.Add(t.RouteName);
                item.SubItems.Add(t.SeatDisplay);
                item.SubItems.Add($"{t.FareAmount:N2}");
                item.SubItems.Add(string.IsNullOrWhiteSpace(t.PaymentStatus) ? "Paid" : t.PaymentStatus);
                item.SubItems.Add(t.Status);
                item.SubItems.Add(t.IssuedDate.ToString("yyyy-MM-dd HH:mm"));
                lvMyTicketSales.Items.Add(item);
            }
            lvMyTicketSales.EndUpdate();

            var filteredTx = scopedPayments.Where(p =>
                string.IsNullOrEmpty(search) ||
                p.ReceiptNumber.ToLowerInvariant().Contains(search) ||
                p.BookingId.ToLowerInvariant().Contains(search) ||
                p.TicketId.ToLowerInvariant().Contains(search) ||
                p.PassengerName.ToLowerInvariant().Contains(search))
                .OrderByDescending(p => p.TransactionDate)
                .ToList();

            lvMyTransactions.BeginUpdate();
            lvMyTransactions.Items.Clear();
            foreach (var p in filteredTx)
            {
                var item = new ListViewItem(p.ReceiptNumber);
                item.SubItems.Add(p.BookingId);
                item.SubItems.Add(string.IsNullOrWhiteSpace(p.TicketId) ? "—" : p.TicketId);
                item.SubItems.Add(p.PassengerName);
                item.SubItems.Add(p.PaymentMethod);
                item.SubItems.Add(PaymentStore.GetMethodCategory(p.PaymentMethod));
                item.SubItems.Add($"{p.Amount:N2}");
                item.SubItems.Add(p.PaymentStatus);
                item.SubItems.Add(p.TransactionDate.ToString("yyyy-MM-dd HH:mm"));
                lvMyTransactions.Items.Add(item);
            }
            lvMyTransactions.EndUpdate();

            lvMyCancelledTickets.BeginUpdate();
            lvMyCancelledTickets.Items.Clear();
            foreach (var t in filteredTickets.Where(t => t.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase)))
            {
                var item = new ListViewItem(t.TicketId);
                item.SubItems.Add(t.BookingId);
                item.SubItems.Add(t.PassengerName);
                item.SubItems.Add(t.RouteName);
                item.SubItems.Add(t.SeatDisplay);
                item.SubItems.Add($"{t.FareAmount:N2}");
                item.SubItems.Add(t.IssuedDate.ToString("yyyy-MM-dd HH:mm"));
                lvMyCancelledTickets.Items.Add(item);
            }
            lvMyCancelledTickets.EndUpdate();
        }
    }
}

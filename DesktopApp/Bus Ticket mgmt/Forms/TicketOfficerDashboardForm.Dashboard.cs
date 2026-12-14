using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Bus_Ticket_mgmt.Data;
using Bus_Ticket_mgmt.Models;

namespace Bus_Ticket_mgmt.Forms
{
    public partial class TicketOfficerDashboardForm
    {
        private Button btnNavOfficerDashboard = null!;
        private Panel panelOfficerDashboard = null!;
        private ProgressBar progressOfficerDashboard = null!;

        private Label lblDashTicketsSoldVal = null!;
        private Label lblDashTicketsSoldSub = null!;
        private Label lblDashBookingsHandledVal = null!;
        private Label lblDashBookingsHandledSub = null!;
        private Label lblDashSuccessPaymentsVal = null!;
        private Label lblDashSuccessPaymentsSub = null!;
        private Label lblDashTotalCollectedVal = null!;
        private Label lblDashTotalCollectedSub = null!;

        private ListView lvDashRecentSales = null!;
        private ListView lvDashRecentTransactions = null!;
        private int _officerDashLoadVersion;

        private void InitializeOfficerDashboardView()
        {
            btnNavOfficerDashboard = CreateOfficerSidebarButton("btnNavOfficerDashboard", "🏠   Dashboard");

            panelOfficerDashboard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(248, 250, 252),
                Visible = false
            };

            var header = BuildOfficerViewHeader(
                "Ticket Officer Dashboard",
                $"Welcome back, {_officerName}. Track your daily sales, bookings, and transactions.",
                ("Refresh", async (_, _) => await RefreshOfficerDashboardAsync()),
                ("+ New Booking", (_, _) => OpenNewBookingFromShortcut()),
                ("+ Register Passenger", (_, _) => RegisterPassenger()));

            progressOfficerDashboard = new ProgressBar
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
                Height = 108,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(16, 12, 16, 4),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            for (int i = 0; i < 4; i++)
            {
                metricsBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            }
            metricsBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            var (c1, v1, s1) = CreateOfficerMetricCard("Tickets Sold (Mine)", "0", "Issued by you", Color.FromArgb(13, 94, 234));
            lblDashTicketsSoldVal = v1;
            lblDashTicketsSoldSub = s1;

            var (c2, v2, s2) = CreateOfficerMetricCard("Bookings Handled", "0", "0 pending confirmation", Color.FromArgb(99, 102, 241));
            lblDashBookingsHandledVal = v2;
            lblDashBookingsHandledSub = s2;

            var (c3, v3, s3) = CreateOfficerMetricCard("Successful Payments", "0", "Processed by you", Color.FromArgb(16, 185, 129));
            lblDashSuccessPaymentsVal = v3;
            lblDashSuccessPaymentsSub = s3;

            var (c4, v4, s4) = CreateOfficerMetricCard("Total Money Collected", "0.00 ETB", "Net successful receipts", Color.FromArgb(245, 158, 11));
            lblDashTotalCollectedVal = v4;
            lblDashTotalCollectedSub = s4;

            metricsBar.Controls.Add(c1, 0, 0);
            metricsBar.Controls.Add(c2, 1, 0);
            metricsBar.Controls.Add(c3, 2, 0);
            metricsBar.Controls.Add(c4, 3, 0);

            var listsSplit = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(20, 8, 20, 16),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            listsSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            listsSplit.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            listsSplit.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            lvDashRecentSales = CreateOfficerListView(
                ("Ticket #", 115),
                ("Passenger", 135),
                ("Route", 145),
                ("Seat", 65),
                ("Fare (ETB)", 90),
                ("Status", 75));
            var salesCard = WrapSectionCard("Recent Ticket Sales (My Issued Tickets)", lvDashRecentSales, "Open Tickets", (_, _) => ShowTicketsView());

            lvDashRecentTransactions = CreateOfficerListView(
                ("Receipt #", 115),
                ("Passenger", 135),
                ("Method", 85),
                ("Amount (ETB)", 95),
                ("Status", 75),
                ("Date", 115));
            var txCard = WrapSectionCard("Recent Transactions (My Payments)", lvDashRecentTransactions, "Open Payments", (_, _) => ShowPaymentsView());

            listsSplit.Controls.Add(salesCard, 0, 0);
            listsSplit.Controls.Add(txCard, 1, 0);

            panelOfficerDashboard.Controls.Add(listsSplit);
            panelOfficerDashboard.Controls.Add(metricsBar);
            panelOfficerDashboard.Controls.Add(progressOfficerDashboard);
            panelOfficerDashboard.Controls.Add(header);

            panelMain.Controls.Add(panelOfficerDashboard);
        }

        private async void ShowOfficerDashboardView()
        {
            HideAllViews();
            panelOfficerDashboard.Visible = true;
            panelOfficerDashboard.BringToFront();
            SetActiveNavButton(btnNavOfficerDashboard);
            lblPageHeading.Text = "Ticket Officer Dashboard";
            await RefreshOfficerDashboardAsync();
        }

        private async Task RefreshOfficerDashboardAsync()
        {
            if (lvDashRecentSales == null) return;
            int version = ++_officerDashLoadVersion;
            progressOfficerDashboard.Visible = true;
            try
            {
                var ticketsTask = Task.Run(TicketStore.GetAll);
                var bookingsTask = Task.Run(BookingStore.GetAll);
                var paymentsTask = Task.Run(PaymentStore.GetAll);
                await Task.WhenAll(ticketsTask, bookingsTask, paymentsTask);

                if (version != _officerDashLoadVersion || IsDisposed) return;

                var tickets = ticketsTask.Result;
                var bookings = bookingsTask.Result;
                var payments = paymentsTask.Result;

                int activeTickets = tickets.Count(t => !t.Status.Equals("Cancelled", StringComparison.OrdinalIgnoreCase));
                int todayTickets = tickets.Count(t => t.IssuedDate.Date == DateTime.Today);
                lblDashTicketsSoldVal.Text = activeTickets.ToString();
                lblDashTicketsSoldSub.Text = $"{todayTickets} issued today · {tickets.Count} total";

                int pendingBookings = bookings.Count(b => b.BookingStatus.Equals("Pending", StringComparison.OrdinalIgnoreCase));
                int confirmedBookings = bookings.Count(b => b.BookingStatus.Equals("Confirmed", StringComparison.OrdinalIgnoreCase));
                lblDashBookingsHandledVal.Text = bookings.Count.ToString();
                lblDashBookingsHandledSub.Text = $"{confirmedBookings} confirmed · {pendingBookings} pending";

                var paySummary = PaymentStore.Summarize(payments);
                lblDashSuccessPaymentsVal.Text = paySummary.PaidCount.ToString();
                lblDashSuccessPaymentsSub.Text = $"{paySummary.CashCount} cash · {paySummary.DigitalCount} digital";

                lblDashTotalCollectedVal.Text = $"{paySummary.TotalRevenueCollected:N2} ETB";
                lblDashTotalCollectedSub.Text = $"{paySummary.RefundedCount} refunded ({paySummary.RefundedTotal:N2} ETB)";

                lvDashRecentSales.BeginUpdate();
                lvDashRecentSales.Items.Clear();
                foreach (var t in tickets.OrderByDescending(t => t.IssuedDate).Take(12))
                {
                    var item = new ListViewItem(t.TicketId);
                    item.SubItems.Add(t.PassengerName);
                    item.SubItems.Add(t.RouteName);
                    item.SubItems.Add(t.SeatDisplay);
                    item.SubItems.Add($"{t.FareAmount:N2}");
                    item.SubItems.Add(t.Status);
                    lvDashRecentSales.Items.Add(item);
                }
                lvDashRecentSales.EndUpdate();

                lvDashRecentTransactions.BeginUpdate();
                lvDashRecentTransactions.Items.Clear();
                foreach (var p in payments.OrderByDescending(p => p.TransactionDate).Take(12))
                {
                    var item = new ListViewItem(p.ReceiptNumber);
                    item.SubItems.Add(p.PassengerName);
                    item.SubItems.Add(p.PaymentMethod);
                    item.SubItems.Add($"{p.Amount:N2}");
                    item.SubItems.Add(p.PaymentStatus);
                    item.SubItems.Add(p.TransactionDate.ToString("yyyy-MM-dd HH:mm"));
                    lvDashRecentTransactions.Items.Add(item);
                }
                lvDashRecentTransactions.EndUpdate();
            }
            catch (Exception ex)
            {
                if (version != _officerDashLoadVersion || IsDisposed) return;
                MessageBox.Show($"Could not load dashboard metrics: {ex.Message}", "Dashboard Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (version == _officerDashLoadVersion && !IsDisposed)
                {
                    progressOfficerDashboard.Visible = false;
                }
            }
        }

        private void OpenNewBookingFromShortcut()
        {
            using var dialog = new BookingDialogForm();
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _ = RefreshOfficerDashboardAsync();
            }
        }

        internal static Button CreateOfficerSidebarButton(string name, string text) => new()
        {
            Name = name,
            Text = text,
            BackColor = Color.White,
            ForeColor = Color.FromArgb(30, 41, 59),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 11f, FontStyle.Bold),
            Padding = new Padding(20, 0, 0, 0),
            TextAlign = ContentAlignment.MiddleLeft,
            UseVisualStyleBackColor = false
        };

        internal static Panel BuildOfficerViewHeader(
            string titleText,
            string subtitleText,
            params (string Text, EventHandler OnClick)[] actions)
        {
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.White,
                Padding = new Padding(24, 14, 24, 12)
            };
            header.Paint += (s, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1);
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            var titleStack = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var lblTitle = new Label
            {
                Text = titleText,
                Font = new Font("Segoe UI", 15.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Top,
                Height = 30,
                AutoEllipsis = true
            };
            var lblSub = new Label
            {
                Text = subtitleText,
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Top,
                Height = 20,
                AutoEllipsis = true
            };
            titleStack.Controls.Add(lblSub);
            titleStack.Controls.Add(lblTitle);
            header.Controls.Add(titleStack);

            if (actions.Length > 0)
            {
                var actionFlow = new FlowLayoutPanel
                {
                    Dock = DockStyle.Right,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    WrapContents = false,
                    Padding = new Padding(12, 4, 0, 0),
                    BackColor = Color.White
                };

                for (int i = 0; i < actions.Length; i++)
                {
                    bool primary = i == 0;
                    var (text, handler) = actions[i];
                    var btn = new Button
                    {
                        Text = text,
                        Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                        ForeColor = primary ? Color.White : Color.FromArgb(15, 23, 42),
                        BackColor = primary ? Color.FromArgb(15, 23, 42) : Color.FromArgb(241, 245, 249),
                        FlatStyle = FlatStyle.Flat,
                        AutoSize = true,
                        AutoSizeMode = AutoSizeMode.GrowAndShrink,
                        MinimumSize = new Size(115, 38),
                        Padding = new Padding(14, 0, 14, 0),
                        Margin = new Padding(10, 0, 0, 0),
                        Cursor = Cursors.Hand
                    };
                    if (primary) btn.FlatAppearance.BorderSize = 0;
                    else
                    {
                        btn.FlatAppearance.BorderSize = 1;
                        btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
                    }
                    btn.Click += handler;
                    actionFlow.Controls.Add(btn);
                }

                header.Controls.Add(actionFlow);
            }

            return header;
        }

        internal static (Panel Card, Label ValueLabel, Label SubtitleLabel) CreateOfficerMetricCard(
            string title,
            string initialValue,
            string subtitle,
            Color accentColor)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(6, 0, 6, 0),
                Padding = new Padding(16, 10, 12, 8)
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

                using var accent = new SolidBrush(accentColor);
                e.Graphics.FillRectangle(accent, 0, 12, 4, Math.Max(12, card.Height - 24));
            };

            var lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Top,
                Height = 20,
                AutoEllipsis = true
            };
            var lblValue = new Label
            {
                Text = initialValue,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Top,
                Height = 34,
                AutoEllipsis = true
            };
            var lblSub = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Top,
                Height = 20,
                AutoEllipsis = true
            };

            card.Controls.Add(lblSub);
            card.Controls.Add(lblValue);
            card.Controls.Add(lblTitle);
            return (card, lblValue, lblSub);
        }

        internal static ListView CreateOfficerListView(params (string Header, int Width)[] columns)
        {
            var lv = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,
                MultiSelect = false,
                Font = new Font("Segoe UI", 9.5f),
                BackColor = Color.White,
                BorderStyle = BorderStyle.None
            };
            foreach (var (header, width) in columns)
            {
                lv.Columns.Add(header, width);
            }
            return lv;
        }

        private static Panel WrapSectionCard(string title, Control body, string actionText, EventHandler onAction)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Margin = new Padding(6),
                Padding = new Padding(14)
            };
            card.Paint += (_, e) =>
            {
                using var border = new Pen(Color.FromArgb(226, 232, 240), 1);
                e.Graphics.DrawRectangle(border, 0, 0, card.Width - 1, card.Height - 1);
            };

            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(0, 0, 0, 8),
                BackColor = Color.White
            };
            topBar.Paint += (_, e) =>
            {
                using var divider = new Pen(Color.FromArgb(241, 245, 249), 1);
                e.Graphics.DrawLine(divider, 0, topBar.Height - 1, topBar.Width, topBar.Height - 1);
            };

            var titleLbl = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            var linkBtn = new Button
            {
                Text = actionText,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(13, 94, 234),
                BackColor = Color.FromArgb(239, 246, 255),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(124, 32),
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand
            };
            linkBtn.FlatAppearance.BorderSize = 0;
            linkBtn.Click += onAction;
            topBar.Controls.Add(titleLbl);
            topBar.Controls.Add(linkBtn);

            card.Controls.Add(body);
            card.Controls.Add(topBar);
            return card;
        }
    }
}

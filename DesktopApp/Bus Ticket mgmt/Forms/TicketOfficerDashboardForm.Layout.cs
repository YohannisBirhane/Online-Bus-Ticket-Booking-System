using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Bus_Ticket_mgmt.Forms
{
    public partial class TicketOfficerDashboardForm
    {
        private Button btnConfirmBookingPay = null!;

        private void ApplyTicketOfficerResponsiveLayout()
        {
            MinimumSize = new Size(1160, 720);
            panelSidebar.Width = 268;

            if (panelHeaderInfo != null)
            {
                panelHeaderInfo.Visible = false;
                panelHeaderInfo.Height = 0;
            }

            panelMain.AutoScroll = false;
            panelMain.Padding = new Padding(0);
            ConfigureTopBarAlignment();

            NormalizeOfficerSection(
                panelPassengers,
                lblPassengersTitle.Text,
                lblPassengersSubtitle.Text,
                new Control[] { btnAddPassenger },
                new[]
                {
                    (cardTotalPassengers, lblMetricTotalPassengersTitle, lblMetricTotalPassengersVal, Color.FromArgb(13, 94, 234)),
                    (cardActivePassengers, lblMetricActivePassengersTitle, lblMetricActivePassengersVal, Color.FromArgb(16, 185, 129)),
                    (cardNewPassengersToday, lblMetricNewPassengersTodayTitle, lblMetricNewPassengersTodayVal, Color.FromArgb(99, 102, 241))
                },
                new Control[] { txtSearchPassenger, cmbPassengerStatusFilter, btnRefreshPassengers },
                lvPassengers,
                new Control[] { btnEditPassenger, btnViewPassenger },
                lblPassengerCount);

            NormalizeOfficerSection(
                panelBookingManagement,
                lblBookingsTitle.Text,
                lblBookingsSubtitle.Text,
                new Control[] { btnNewBooking },
                new[]
                {
                    (cardTotalBookings, lblMetricTotalBookingsTitle, lblMetricTotalBookingsVal, Color.FromArgb(13, 94, 234)),
                    (cardConfirmedBookings, lblMetricConfirmedBookingsTitle, lblMetricConfirmedBookingsVal, Color.FromArgb(16, 185, 129)),
                    (cardPendingBookings, lblMetricPendingBookingsTitle, lblMetricPendingBookingsVal, Color.FromArgb(245, 158, 11)),
                    (cardCancelledBookings, lblMetricCancelledBookingsTitle, lblMetricCancelledBookingsVal, Color.FromArgb(239, 68, 68)),
                    (cardTodayBookings, lblMetricTodayBookingsTitle, lblMetricTodayBookingsVal, Color.FromArgb(99, 102, 241))
                },
                new Control[] { txtSearchBooking, cmbBookingStatusFilter, cmbBookingRouteFilter, chkEnableDateFilter, dtpBookingFilterDate, btnResetBookingFilters },
                lvBookings,
                new Control[] { btnConfirmBookingPay, btnViewBookingDetails, btnModifyBooking, btnPrintTicket, btnCancelBookingAction },
                lblBookingCount);

            NormalizeOfficerSection(
                panelTicketManagement,
                lblTicketsTitle.Text,
                lblTicketsSubtitle.Text,
                new Control[] { btnNewTicket, btnVerifyBoardModal },
                new[]
                {
                    (cardTotalTickets, lblMetricTotalTicketsTitle, lblMetricTotalTicketsVal, Color.FromArgb(13, 94, 234)),
                    (cardValidTickets, lblMetricValidTicketsTitle, lblMetricValidTicketsVal, Color.FromArgb(16, 185, 129)),
                    (cardBoardedTickets, lblMetricBoardedTicketsTitle, lblMetricBoardedTicketsVal, Color.FromArgb(99, 102, 241)),
                    (cardCancelledTickets, lblMetricCancelledTicketsTitle, lblMetricCancelledTicketsVal, Color.FromArgb(239, 68, 68)),
                    (cardTodayTickets, lblMetricTodayTicketsTitle, lblMetricTodayTicketsVal, Color.FromArgb(245, 158, 11))
                },
                new Control[] { txtSearchTicketFilter, cmbTicketStatusFilter, cmbTicketRouteFilter, chkEnableTicketDateFilter, dtpTicketFilterDate, btnResetTicketFilters },
                lvTickets,
                new Control[] { btnVerifyAndBoard, btnViewTicketDetails, btnPrintTicketPass, btnCancelTicketAction },
                lblTicketCount);

            NormalizeOfficerSection(
                panelPayments,
                lblPaymentsTitle.Text,
                lblPaymentsSubtitle.Text,
                Array.Empty<Control>(),
                new[]
                {
                    (cardPayTotal, lblPayTotalTitle, lblPayTotalVal, Color.FromArgb(13, 94, 234)),
                    (cardPayCash, lblPayCashTitle, lblPayCashVal, Color.FromArgb(16, 185, 129)),
                    (cardPayDigital, lblPayDigitalTitle, lblPayDigitalVal, Color.FromArgb(99, 102, 241)),
                    (cardPayRefunds, lblPayRefundsTitle, lblPayRefundsVal, Color.FromArgb(239, 68, 68))
                },
                new Control[] { txtSearchPayments, cmbPaymentMethodFilter, cmbPaymentStatusFilter, btnRefreshPayments },
                lvPayments,
                new Control[] { btnRecordPayment, btnPrintReceipt, btnProcessRefund },
                lblPaymentCount);

            NormalizeOfficerSection(
                panelBookingHistory,
                lblHistoryTitle.Text,
                "Audit completed trips, past reservations, and cancelled bookings.",
                Array.Empty<Control>(),
                new[]
                {
                    (cardHistoryTotal, lblMetricHistoryTotalTitle, lblMetricHistoryTotalVal, Color.FromArgb(13, 94, 234)),
                    (cardHistoryCompleted, lblMetricHistoryCompletedTitle, lblMetricHistoryCompletedVal, Color.FromArgb(16, 185, 129)),
                    (cardHistoryCancelled, lblMetricHistoryCancelledTitle, lblMetricHistoryCancelledVal, Color.FromArgb(239, 68, 68))
                },
                new Control[] { txtSearchHistory, cmbHistoryStatusFilter, btnRefreshHistory },
                lvBookingHistory,
                new Control[] { btnViewHistoryDetails, btnPrintHistoryPass },
                lblHistoryCount);

            LayoutSidebarButtons();
        }

        private void ConfigureTopBarAlignment()
        {
            panelOfficerProfile.Dock = DockStyle.Right;
            panelOfficerProfile.Width = 240;
            panelOfficerProfile.Padding = new Padding(0, 6, 12, 0);

            lblOfficerName.Dock = DockStyle.Top;
            lblOfficerName.Height = 24;
            lblOfficerRole.Dock = DockStyle.Top;
            lblOfficerRole.Height = 18;

            // Index 0 (front) docks last among Right-docked controls, placing profile cleanly left of Minimize.
            panelOfficerProfile.BringToFront();
        }

        private static void NormalizeOfficerSection(
            Panel host,
            string title,
            string subtitle,
            Control[] headerActions,
            (Panel Card, Label TitleLabel, Label ValueLabel, Color Accent)[] metricCards,
            Control[] filterControls,
            ListView listView,
            Control[] actionButtons,
            Label countLabel)
        {
            host.SuspendLayout();
            host.AutoScroll = false;
            host.BackColor = Color.FromArgb(248, 250, 252);
            host.Dock = DockStyle.Fill;
            host.Padding = new Padding(0);
            host.Controls.Clear();

            var header = BuildHeaderPanel(title, subtitle, headerActions);
            var metricsBar = BuildMetricsGrid(metricCards);
            var toolbar = BuildFilterToolbar(filterControls);
            var actionBar = BuildBottomActionBar(actionButtons, countLabel);

            var gridContainer = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 4, 20, 10),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            listView.Dock = DockStyle.Fill;
            listView.BorderStyle = BorderStyle.FixedSingle;
            listView.Font = new Font("Segoe UI", 9f);
            listView.FullRowSelect = true;
            listView.GridLines = true;
            gridContainer.Controls.Add(listView);

            // WinForms Dock order: Fill first, Bottom second, Tops in reverse visual order.
            host.Controls.Add(gridContainer);
            host.Controls.Add(actionBar);
            host.Controls.Add(toolbar);
            host.Controls.Add(metricsBar);
            host.Controls.Add(header);
            host.ResumeLayout(true);
        }

        private static Panel BuildHeaderPanel(string title, string subtitle, Control[] actions)
        {
            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.White,
                Padding = new Padding(24, 14, 24, 12)
            };
            header.Paint += (_, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1);
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
            };

            var titleStack = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            var lblTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 15.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Dock = DockStyle.Top,
                Height = 30,
                AutoEllipsis = true
            };
            var lblSub = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Dock = DockStyle.Top,
                Height = 20,
                AutoEllipsis = true
            };
            titleStack.Controls.Add(lblSub);
            titleStack.Controls.Add(lblTitle);
            // Add Fill first so Right-docked actionFlow reserves space before titleStack fills the remainder.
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
                    if (actions[i] is Button btn)
                    {
                        StyleHeaderOrActionButton(btn, isPrimary: i == 0);
                        btn.Margin = new Padding(8, 0, 0, 0);
                    }
                    actionFlow.Controls.Add(actions[i]);
                }
                header.Controls.Add(actionFlow);
            }
            return header;
        }

        private static TableLayoutPanel BuildMetricsGrid(
            (Panel Card, Label TitleLabel, Label ValueLabel, Color Accent)[] cards)
        {
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 102,
                ColumnCount = cards.Length,
                RowCount = 1,
                Padding = new Padding(16, 12, 16, 4),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            float colWidth = 100f / cards.Length;
            for (int i = 0; i < cards.Length; i++)
            {
                grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, colWidth));
            }
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            for (int i = 0; i < cards.Length; i++)
            {
                var (card, titleLbl, valLbl, accentColor) = cards[i];
                card.Dock = DockStyle.Fill;
                card.BorderStyle = BorderStyle.None;
                card.BackColor = Color.White;
                card.Margin = new Padding(6, 0, 6, 0);
                card.Padding = new Padding(16, 10, 12, 8);
                card.Controls.Clear();

                valLbl.Dock = DockStyle.Top;
                valLbl.Height = 36;
                valLbl.Font = new Font("Segoe UI", 16.5f, FontStyle.Bold);
                valLbl.ForeColor = Color.FromArgb(15, 23, 42);
                valLbl.AutoEllipsis = true;
                valLbl.TextAlign = ContentAlignment.MiddleLeft;

                titleLbl.Dock = DockStyle.Top;
                titleLbl.Height = 22;
                titleLbl.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                titleLbl.ForeColor = Color.FromArgb(100, 116, 139);
                titleLbl.AutoEllipsis = true;
                titleLbl.TextAlign = ContentAlignment.MiddleLeft;

                card.Controls.Add(valLbl);
                card.Controls.Add(titleLbl);
                card.Paint += (_, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    var bounds = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                    using var path = CardPanel.GetRoundedRectanglePath(bounds, 8);
                    using var border = new Pen(Color.FromArgb(226, 232, 240), 1);
                    e.Graphics.DrawPath(border, path);
                    using var accent = new SolidBrush(accentColor);
                    e.Graphics.FillRectangle(accent, 0, 10, 4, Math.Max(12, card.Height - 20));
                };

                grid.Controls.Add(card, i, 0);
            }
            return grid;
        }

        private static FlowLayoutPanel BuildFilterToolbar(Control[] controls)
        {
            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                Padding = new Padding(20, 6, 20, 6),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            foreach (var ctrl in controls)
            {
                ctrl.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                switch (ctrl)
                {
                    case TextBox txt:
                        txt.Width = 260;
                        txt.Font = new Font("Segoe UI", 9.5f);
                        txt.Margin = new Padding(0, 4, 10, 4);
                        break;
                    case ComboBox cmb:
                        cmb.Width = 175;
                        cmb.Font = new Font("Segoe UI", 9.5f);
                        cmb.Margin = new Padding(0, 4, 10, 4);
                        break;
                    case CheckBox chk:
                        chk.Font = new Font("Segoe UI", 9f);
                        chk.Margin = new Padding(2, 8, 4, 4);
                        break;
                    case DateTimePicker dtp:
                        dtp.Width = 120;
                        dtp.Font = new Font("Segoe UI", 9.5f);
                        dtp.Margin = new Padding(0, 4, 10, 4);
                        break;
                    case Button btn:
                        StyleHeaderOrActionButton(btn, isPrimary: false, width: 100, height: 30);
                        btn.Margin = new Padding(0, 3, 8, 3);
                        break;
                }
                toolbar.Controls.Add(ctrl);
            }
            return toolbar;
        }

        private static Panel BuildBottomActionBar(Control[] buttons, Label countLabel)
        {
            var bar = new Panel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.White,
                Padding = new Padding(20, 8, 20, 8)
            };
            bar.Paint += (_, e) =>
            {
                using var pen = new Pen(Color.FromArgb(226, 232, 240), 1);
                e.Graphics.DrawLine(pen, 0, 0, bar.Width, 0);
            };

            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.White
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            row.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                BackColor = Color.White
            };
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] is Button btn)
                {
                    bool isPrimary = i == 0;
                    StyleHeaderOrActionButton(btn, isPrimary: isPrimary, width: 0, height: 38);
                    btn.AutoSize = true;
                    btn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                    btn.MinimumSize = new Size(132, 38);
                    btn.Padding = new Padding(14, 0, 14, 0);
                    btn.Margin = new Padding(0, 3, 10, 3);
                }
                flow.Controls.Add(buttons[i]);
            }

            countLabel.Dock = DockStyle.Fill;
            countLabel.AutoSize = true;
            countLabel.MinimumSize = new Size(180, 38);
            countLabel.Font = new Font("Segoe UI", 9f);
            countLabel.ForeColor = Color.FromArgb(100, 116, 139);
            countLabel.TextAlign = ContentAlignment.MiddleRight;
            countLabel.Padding = new Padding(12, 0, 0, 0);

            row.Controls.Add(flow, 0, 0);
            row.Controls.Add(countLabel, 1, 0);
            bar.Controls.Add(row);
            return bar;
        }

        private static void StyleHeaderOrActionButton(Button btn, bool isPrimary, int width = 175, int height = 38)
        {
            btn.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            btn.FlatStyle = FlatStyle.Flat;
            btn.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            if (width > 0)
            {
                btn.Size = new Size(width, height);
            }
            else
            {
                btn.Height = height;
            }
            btn.Cursor = Cursors.Hand;
            if (isPrimary)
            {
                btn.BackColor = Color.FromArgb(15, 23, 42);
                btn.ForeColor = Color.White;
                btn.FlatAppearance.BorderSize = 0;
            }
            else
            {
                btn.BackColor = Color.FromArgb(241, 245, 249);
                btn.ForeColor = Color.FromArgb(30, 41, 59);
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            }
        }
    }
}

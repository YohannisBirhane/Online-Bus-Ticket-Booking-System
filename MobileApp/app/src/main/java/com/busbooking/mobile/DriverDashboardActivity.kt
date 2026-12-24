package com.busbooking.mobile

import android.app.DatePickerDialog
import android.app.TimePickerDialog
import android.content.Intent
import android.content.res.ColorStateList
import android.os.Bundle
import android.view.View
import android.widget.ArrayAdapter
import android.widget.AutoCompleteTextView
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.RadioButton
import android.widget.RadioGroup
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.busbooking.mobile.model.CreateTripRequest
import com.busbooking.mobile.model.DriverDashboard
import com.busbooking.mobile.model.DriverLineupStatus
import com.busbooking.mobile.model.DriverTrip
import com.busbooking.mobile.model.FeedbackBoardResponse
import com.busbooking.mobile.model.FeedbackItemResponse
import com.busbooking.mobile.model.NotificationBoardResponse
import com.busbooking.mobile.model.NotificationResponse
import com.busbooking.mobile.model.SendFeedbackRequest
import com.google.android.material.bottomnavigation.BottomNavigationView
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout
import java.text.ParsePosition
import java.text.SimpleDateFormat
import java.util.Calendar
import java.util.Locale
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

class DriverDashboardActivity : com.busbooking.mobile.ui.base.BaseNetworkActivity() {
    private val repository = BookingRepository()
    private val session get() = AuthSessionStore.session

    private var startCalendar: Calendar? = null
    private var endCalendar: Calendar? = null
    private var currentDashboard: DriverDashboard? = null
    private var selectedFeedbackRating: Int = 5

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_driver_dashboard)

        AuthSessionStore.init(applicationContext)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.driverRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        if (session?.role != "Driver") {
            signOut()
            return
        }

        setupBottomNavigation()
        setupNotificationsForDashboard()
        setupFeedbackRatingDropdown()

        findViewById<MaterialButton>(R.id.btnDriverLogout).setOnClickListener { signOut() }
        findViewById<MaterialButton>(R.id.btnPickStartTime).setOnClickListener { pickTime(isStart = true) }
        findViewById<MaterialButton>(R.id.btnPickEndTime).setOnClickListener { pickTime(isStart = false) }
        findViewById<MaterialButton>(R.id.btnSubmitTrip).setOnClickListener { submitTrip() }
        findViewById<MaterialButton>(R.id.btnSaveDriverProfile).setOnClickListener { saveProfile() }
        findViewById<MaterialButton>(R.id.btnChangeDriverPassword).setOnClickListener { changePassword() }
        findViewById<MaterialButton>(R.id.btnRefreshDriverLineup).setOnClickListener { loadDashboard() }
        findViewById<MaterialButton>(R.id.btnDriverMarkAllRead).setOnClickListener { markAllNotificationsRead() }
        findViewById<MaterialButton>(R.id.btnDriverClearNotifications).setOnClickListener { confirmDeleteAllNotifications() }
        findViewById<MaterialButton>(R.id.btnSendDriverFeedback).setOnClickListener { sendFeedbackToAdmin() }

        loadDashboard()
        loadNotifications(showToastForNew = false)
        loadFeedbackBoard()
        startLivePolling()
        handleNotificationNavigation(intent)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        setIntent(intent)
        handleNotificationNavigation(intent)
    }

    private fun handleNotificationNavigation(intent: Intent?) {
        if (intent?.getBooleanExtra(com.busbooking.mobile.notification.NotificationHelper.EXTRA_NAVIGATE_TO_NOTIFICATIONS, false) == true) {
            findViewById<BottomNavigationView>(R.id.bottomNavDriver).selectedItemId = R.id.nav_driver_notifications
            intent.removeExtra(com.busbooking.mobile.notification.NotificationHelper.EXTRA_NAVIGATE_TO_NOTIFICATIONS)
        }
    }

    private fun startLivePolling() {
        lifecycleScope.launch {
            while (isActive) {
                delay(15_000)
                loadDashboard(silent = true)
                loadNotifications(showToastForNew = true)
            }
        }
    }

    private fun setupBottomNavigation() {
        val bottomNav = findViewById<BottomNavigationView>(R.id.bottomNavDriver)
        val tripTab = findViewById<View>(R.id.scrollDriverTripTab)
        val lineupTab = findViewById<View>(R.id.scrollDriverLineupTab)
        val notificationsTab = findViewById<View>(R.id.scrollDriverNotificationsTab)
        val feedbackTab = findViewById<View>(R.id.scrollDriverFeedbackTab)
        val profileTab = findViewById<View>(R.id.scrollDriverProfileTab)
        val headerTitle = findViewById<TextView>(R.id.tvDriverHeaderTitle)

        fun hideAllTabs() {
            tripTab.visibility = View.GONE
            lineupTab.visibility = View.GONE
            notificationsTab.visibility = View.GONE
            feedbackTab.visibility = View.GONE
            profileTab.visibility = View.GONE
        }

        bottomNav.setOnItemSelectedListener { item ->
            hideAllTabs()
            when (item.itemId) {
                R.id.nav_driver_trips -> {
                    tripTab.visibility = View.VISIBLE
                    headerTitle.text = "Driver Workspace"
                    loadDashboard()
                    true
                }
                R.id.nav_driver_lineup -> {
                    lineupTab.visibility = View.VISIBLE
                    headerTitle.text = "Live Lineup Board"
                    loadDashboard()
                    true
                }
                R.id.nav_driver_notifications -> {
                    notificationsTab.visibility = View.VISIBLE
                    headerTitle.text = "Notification Board"
                    loadNotifications(showToastForNew = false)
                    true
                }
                R.id.nav_driver_feedback -> {
                    feedbackTab.visibility = View.VISIBLE
                    headerTitle.text = "Feedback Dashboard"
                    loadFeedbackBoard()
                    true
                }
                R.id.nav_driver_profile -> {
                    profileTab.visibility = View.VISIBLE
                    headerTitle.text = "Profile & Settings"
                    true
                }
                else -> false
            }
        }
    }

    private fun setupFeedbackRatingDropdown() {
        val ratings = arrayOf(
            "5 - Excellent",
            "4 - Good",
            "3 - Average",
            "2 - Poor",
            "1 - Very Poor"
        )
        val ratingValues = intArrayOf(5, 4, 3, 2, 1)
        val actv = findViewById<AutoCompleteTextView>(R.id.actvDriverFeedbackRating)
        actv.setAdapter(ArrayAdapter(this, android.R.layout.simple_dropdown_item_1line, ratings))
        actv.setOnItemClickListener { _, _, position, _ ->
            selectedFeedbackRating = ratingValues[position]
        }
    }

    private fun loadDashboard(silent: Boolean = false) {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.driverProgress)
        if (!silent) progress.visibility = View.VISIBLE
        lifecycleScope.launch {
            repository.getDriverDashboard(token)
                .onSuccess(::renderDashboard)
                .onFailure { if (!silent) showError(it) }
            if (!silent) progress.visibility = View.GONE
        }
    }

    private fun renderDashboard(dashboard: DriverDashboard) {
        currentDashboard = dashboard
        val assignment = dashboard.assignment
        val lineup = dashboard.lineup

        findViewById<TextView>(R.id.tvDriverGreeting).text = "Hello, ${dashboard.profile.fullName}"
        findViewById<TextView>(R.id.tvDriverNamePhoneFixed).text =
            "Driver: ${assignment.driverName}\nPhone: ${assignment.driverPhone}"
        findViewById<TextView>(R.id.tvDriverBusFixed).text =
            "Bus: ${assignment.busName} (${assignment.busModel})\nPlate: ${assignment.plateNumber} · Level: ${assignment.busLevel} · Capacity: ${assignment.seatCapacity} seats"
        findViewById<TextView>(R.id.tvDriverRouteFixed).text =
            "Assigned Route: ${assignment.origin} to ${assignment.destination}"
        findViewById<TextView>(R.id.tvDriverPriceFixed).text =
            "Fixed Fare per Seat: ETB ${formatFare(assignment.pricePerSeat)}"

        // Profile Form Setup
        findViewById<TextInputEditText>(R.id.etDriverName).setText(dashboard.profile.fullName)
        findViewById<TextInputEditText>(R.id.etDriverEmail).setText(dashboard.profile.email)
        findViewById<TextInputEditText>(R.id.etDriverPhone).setText(dashboard.profile.phoneNumber)

        // Enforce Active Lineup Owner + 1 Active Trip Limit
        val hasActiveTrip = dashboard.trips.any { it.status == "Scheduled" }
        val isActiveInLineup = lineup?.isActive == true
        val btnSubmit = findViewById<MaterialButton>(R.id.btnSubmitTrip)
        val btnStart = findViewById<MaterialButton>(R.id.btnPickStartTime)
        val btnEnd = findViewById<MaterialButton>(R.id.btnPickEndTime)
        val tvNotice = findViewById<TextView>(R.id.tvOneTripLimitNotice)

        when {
            hasActiveTrip -> {
                btnSubmit.isEnabled = false
                btnStart.isEnabled = false
                btnEnd.isEnabled = false
                tvNotice.text = "You are the Active Trip Owner (#1). Delete your current trip after all seats are sold to advance the lineup."
                tvNotice.setTextColor(getColor(R.color.ink_muted))
            }
            lineup == null || !lineup.inLineup -> {
                btnSubmit.isEnabled = false
                btnStart.isEnabled = false
                btnEnd.isEnabled = false
                tvNotice.text = "Not checked into station lineup. Ask the Driver Lineup Manager to add you for your route."
                tvNotice.setTextColor(getColor(R.color.brand_coral))
            }
            !isActiveInLineup -> {
                btnSubmit.isEnabled = false
                btnStart.isEnabled = false
                btnEnd.isEnabled = false
                val ahead = lineup.driversAheadCount
                tvNotice.text = "Lineup Position #${lineup.queuePosition} (${ahead} driver(s) in front of you). Only the Active driver (#1) can add a trip."
                tvNotice.setTextColor(getColor(R.color.brand_coral))
            }
            else -> {
                btnSubmit.isEnabled = true
                btnStart.isEnabled = true
                btnEnd.isEnabled = true
                tvNotice.text = "You are #1 ACTIVE for ${lineup.routeName ?: "your route"}! Select Departure & Arrival Times."
                tvNotice.setTextColor(getColor(R.color.brand_teal))
            }
        }

        // Render Live Lineup Board Tab
        renderLineupBoard(lineup, dashboard.profile.fullName)

        // Render Trip List
        val tripList = findViewById<LinearLayout>(R.id.driverTripList)
        tripList.removeAllViews()
        findViewById<TextView>(R.id.tvDriverEmptyTrips).visibility =
            if (dashboard.trips.isEmpty()) View.VISIBLE else View.GONE
        dashboard.trips.forEach { trip -> tripList.addView(createTripCard(trip)) }
    }

    private fun renderLineupBoard(lineup: DriverLineupStatus?, myName: String) {
        val badgeView = findViewById<TextView>(R.id.tvDriverLineupBadge)
        val detailsView = findViewById<TextView>(R.id.tvDriverLineupDetails)
        val listView = findViewById<LinearLayout>(R.id.driverLineupList)
        val emptyView = findViewById<TextView>(R.id.tvEmptyDriverLineup)

        listView.removeAllViews()

        if (lineup == null || !lineup.inLineup) {
            badgeView.text = "Not Checked In"
            badgeView.setTextColor(getColor(R.color.ink_muted))
            detailsView.text = "Enter the bus station and tell the Driver Lineup Manager your route to join the lineup."
            emptyView.visibility = View.VISIBLE
            return
        }

        emptyView.visibility = if (lineup.routeQueue.isEmpty()) View.VISIBLE else View.GONE

        if (lineup.isActive) {
            badgeView.text = "YOU ARE ACTIVE (#1)"
            badgeView.setTextColor(getColor(R.color.brand_teal))
            detailsView.text = "Route: ${lineup.routeName}\n0 drivers in front of you. You own the active trip slot!"
        } else {
            badgeView.text = "IN LINEUP — POSITION #${lineup.queuePosition}"
            badgeView.setTextColor(getColor(R.color.brand_coral))
            detailsView.text = "Route: ${lineup.routeName}\n${lineup.driversAheadCount} driver(s) in front of you. You will be notified when you move forward and when you become Active."
        }

        lineup.routeQueue.forEach { entry ->
            val isMe = entry.driverName.equals(myName, ignoreCase = true) ||
                entry.queuePosition == lineup.queuePosition
            val card = MaterialCardView(this).apply {
                radius = dp(14).toFloat()
                cardElevation = dp(1).toFloat()
                strokeWidth = dp(if (isMe) 2 else 1)
                setStrokeColor(getColor(if (entry.queuePosition == 1) R.color.brand_teal else if (isMe) R.color.brand_coral else R.color.card_border))
                setCardBackgroundColor(getColor(R.color.card_surface))
                val params = LinearLayout.LayoutParams(
                    LinearLayout.LayoutParams.MATCH_PARENT,
                    LinearLayout.LayoutParams.WRAP_CONTENT
                )
                params.topMargin = dp(10)
                layoutParams = params
            }
            val content = LinearLayout(this).apply {
                orientation = LinearLayout.VERTICAL
                setPadding(dp(14), dp(12), dp(14), dp(12))
            }
            val roleTag = if (entry.queuePosition == 1) "ACTIVE TRIP OWNER" else "WAITING"
            val youTag = if (isMe) " (YOU)" else ""
            val tripState = if (entry.hasActiveTrip) " · Trip Posted" else ""

            content.addView(label("#${entry.queuePosition} $roleTag — ${entry.driverName}$youTag", 15, true))
            content.addView(label("${entry.busName} (${entry.plateNumber}) · ${entry.driverPhone}$tripState", 13))
            card.addView(content)
            listView.addView(card)
        }
    }

    private fun loadNotifications(showToastForNew: Boolean) {
        val token = session?.accessToken ?: return
        lifecycleScope.launch {
            repository.getNotifications(token)
                .onSuccess { board ->
                    updateNotificationBadge(board.unreadCount)
                    renderNotificationBoard(board)
                    val newlyAlerted = com.busbooking.mobile.notification.NotificationHelper.dispatchNewNotifications(
                        context = this@DriverDashboardActivity,
                        board = board,
                        role = "Driver"
                    )
                    if (showToastForNew && newlyAlerted.isNotEmpty()) {
                        val newest = newlyAlerted.first()
                        Snackbar.make(
                            findViewById(R.id.driverRoot),
                            "${newest.title}: ${newest.message}",
                            Snackbar.LENGTH_LONG
                        ).show()
                    }
                }
        }
    }

    private fun updateNotificationBadge(unreadCount: Int) {
        val bottomNav = findViewById<BottomNavigationView>(R.id.bottomNavDriver)
        if (unreadCount > 0) {
            val badge = bottomNav.getOrCreateBadge(R.id.nav_driver_notifications)
            badge.isVisible = true
            badge.number = unreadCount
        } else {
            bottomNav.removeBadge(R.id.nav_driver_notifications)
        }
    }

    private fun renderNotificationBoard(board: NotificationBoardResponse) {
        val list = findViewById<LinearLayout>(R.id.driverNotificationList)
        val empty = findViewById<TextView>(R.id.tvEmptyDriverNotifications)
        list.removeAllViews()
        empty.visibility = if (board.notifications.isEmpty()) View.VISIBLE else View.GONE

        board.notifications.forEach { item ->
            list.addView(createNotificationCard(item))
        }
    }

    private fun createNotificationCard(item: NotificationResponse): View {
        val card = MaterialCardView(this).apply {
            radius = dp(14).toFloat()
            cardElevation = dp(1).toFloat()
            strokeWidth = dp(if (item.isRead) 1 else 2)
            setStrokeColor(getColor(if (item.isRead) R.color.card_border else R.color.brand_teal))
            setCardBackgroundColor(getColor(R.color.card_surface))
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            )
            params.topMargin = dp(10)
            layoutParams = params
        }

        val content = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(14), dp(12), dp(14), dp(12))
        }

        val unreadTag = if (!item.isRead) "NEW · " else ""
        content.addView(label("$unreadTag${item.title}", 15, true))
        content.addView(label(item.message, 13))
        content.addView(label(formatDeparture(item.createdAt), 12))

        val actions = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, dp(8), 0, 0)
        }

        if (!item.isRead) {
            val markBtn = MaterialButton(this, null, com.google.android.material.R.attr.materialButtonOutlinedStyle).apply {
                text = "Mark Read"
                isAllCaps = false
                textSize = 12f
                setOnClickListener {
                    val token = session?.accessToken ?: return@setOnClickListener
                    lifecycleScope.launch {
                        repository.markNotificationRead(token, item.notificationId)
                            .onSuccess { loadNotifications(showToastForNew = false) }
                            .onFailure(::showError)
                    }
                }
            }
            actions.addView(markBtn)
        }

        val deleteBtn = MaterialButton(this, null, com.google.android.material.R.attr.materialButtonOutlinedStyle).apply {
            text = "Delete"
            isAllCaps = false
            textSize = 12f
            setTextColor(getColor(R.color.danger_red))
            strokeColor = ColorStateList.valueOf(getColor(R.color.danger_red))
            val lp = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.WRAP_CONTENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            )
            if (!item.isRead) lp.marginStart = dp(8)
            layoutParams = lp
            setOnClickListener {
                val token = session?.accessToken ?: return@setOnClickListener
                lifecycleScope.launch {
                    repository.deleteNotification(token, item.notificationId)
                        .onSuccess { loadNotifications(showToastForNew = false) }
                        .onFailure(::showError)
                }
            }
        }
        actions.addView(deleteBtn)
        content.addView(actions)
        card.addView(content)
        return card
    }

    private fun markAllNotificationsRead() {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.markAllNotificationsRead(token)
                .onSuccess { loadNotifications(showToastForNew = false) }
                .onFailure(::showError)
        }
    }

    private fun confirmDeleteAllNotifications() {
        AlertDialog.Builder(this)
            .setTitle("Delete All Notifications")
            .setMessage("Are you sure you want to delete all notifications from your board?")
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton("Delete All") { _, _ ->
                val token = session?.accessToken ?: return@setPositiveButton
                lifecycleScope.launch {
                    repository.deleteAllNotifications(token)
                        .onSuccess { loadNotifications(showToastForNew = false) }
                        .onFailure(::showError)
                }
            }
            .show()
    }

    private fun loadFeedbackBoard() {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.getFeedbackBoard(token)
                .onSuccess(::renderFeedbackBoard)
                .onFailure(::showError)
        }
    }

    private fun renderFeedbackBoard(board: FeedbackBoardResponse) {
        val receivedList = findViewById<LinearLayout>(R.id.driverReceivedFeedbackList)
        val emptyReceived = findViewById<TextView>(R.id.tvEmptyDriverReceivedFeedback)
        receivedList.removeAllViews()
        emptyReceived.visibility = if (board.receivedFeedbacks.isEmpty()) View.VISIBLE else View.GONE
        board.receivedFeedbacks.forEach { item ->
            receivedList.addView(createFeedbackCard(item, isReceived = true))
        }

        val sentList = findViewById<LinearLayout>(R.id.driverSentFeedbackList)
        val emptySent = findViewById<TextView>(R.id.tvEmptyDriverSentFeedback)
        sentList.removeAllViews()
        emptySent.visibility = if (board.sentFeedbacks.isEmpty()) View.VISIBLE else View.GONE
        board.sentFeedbacks.forEach { item ->
            sentList.addView(createFeedbackCard(item, isReceived = false))
        }
    }

    private fun createFeedbackCard(item: FeedbackItemResponse, isReceived: Boolean): View {
        val card = MaterialCardView(this).apply {
            radius = dp(14).toFloat()
            cardElevation = dp(1).toFloat()
            strokeWidth = dp(1)
            setStrokeColor(getColor(R.color.card_border))
            setCardBackgroundColor(getColor(R.color.card_surface))
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            )
            params.topMargin = dp(10)
            layoutParams = params
        }

        val content = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(14), dp(12), dp(14), dp(12))
        }

        val header = if (isReceived) {
            "From: ${item.senderName} (${item.senderRole}) · ${item.rating}/5 ★"
        } else {
            "To: ${item.recipientName} · ${item.rating}/5 ★"
        }
        content.addView(label(header, 15, true))
        if (!item.subject.isNullOrBlank()) {
            content.addView(label("Subject: ${item.subject}", 13, true))
        }
        content.addView(label(item.comment, 14))
        content.addView(label(formatDeparture(item.createdAt), 12))
        card.addView(content)
        return card
    }

    private fun sendFeedbackToAdmin() {
        val token = session?.accessToken ?: return signOut()
        val subjectInput = findViewById<TextInputEditText>(R.id.etDriverFeedbackSubject)
        val commentInput = findViewById<TextInputEditText>(R.id.etDriverFeedbackComment)
        val subject = subjectInput.text?.toString()?.trim()?.takeIf { it.isNotBlank() }
        val comment = commentInput.text?.toString()?.trim().orEmpty()

        if (comment.isBlank()) {
            Snackbar.make(
                findViewById(R.id.driverRoot),
                "Please enter your feedback message.",
                Snackbar.LENGTH_LONG
            ).show()
            return
        }

        val btn = findViewById<MaterialButton>(R.id.btnSendDriverFeedback)
        btn.isEnabled = false
        lifecycleScope.launch {
            repository.sendFeedback(
                token,
                SendFeedbackRequest(
                    recipientType = "Admin",
                    recipientUserId = null,
                    rating = selectedFeedbackRating,
                    subject = subject,
                    comment = comment
                )
            )
                .onSuccess {
                    subjectInput.setText("")
                    commentInput.setText("")
                    Snackbar.make(
                        findViewById(R.id.driverRoot),
                        "Feedback sent to System Admin (Default).",
                        Snackbar.LENGTH_LONG
                    ).show()
                    loadFeedbackBoard()
                }
                .onFailure(::showError)
            btn.isEnabled = true
        }
    }

    private fun createTripCard(trip: DriverTrip): View {
        val card = MaterialCardView(this).apply {
            radius = dp(16).toFloat()
            cardElevation = dp(1).toFloat()
            strokeWidth = dp(1)
            setStrokeColor(getColor(R.color.card_border))
            setCardBackgroundColor(getColor(R.color.card_surface))
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            )
            params.topMargin = dp(12)
            layoutParams = params
        }
        val content = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(16), dp(14), dp(16), dp(14))
        }
        content.addView(label("${trip.origin} to ${trip.destination}", 17, true))
        content.addView(label("${trip.busName} · Level: ${trip.busLevel} · Status: ${trip.status}", 14, true))
        if (!trip.delayReason.isNullOrBlank()) {
            content.addView(label(getString(R.string.delay_reason_format, trip.delayReason), 13))
        }
        content.addView(label("Departure: ${formatDeparture(trip.departureTime)}", 13))
        content.addView(label("Arrival: ${formatDeparture(trip.expectedArrival)}", 13))
        content.addView(label("Fare per seat: ETB ${formatFare(trip.fare)}", 14, true))
        content.addView(label(
            "Available Seats: ${trip.seatsAvailable} of ${trip.seatCapacity}",
            15,
            true
        ))

        content.addView(label("Passenger Ticket Manifest (${trip.passengers.size})", 14, true))
        if (trip.passengers.isEmpty()) {
            content.addView(label("No tickets sold yet.", 13))
        } else {
            trip.passengers.forEach { passenger ->
                content.addView(label(
                    "• Seat(s) ${passenger.seatNumber}: ${passenger.passengerName} (${passenger.phoneNumber})\n" +
                        "  Ticket: ${passenger.ticketNumber} · Total Seats: ${passenger.totalTicketsForPassenger}",
                    13
                ))
            }
        }

        val buttonContainer = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            )
            params.topMargin = dp(8)
            layoutParams = params
        }

        val row1 = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            )
            layoutParams = params
        }

        val row2 = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            )
            params.topMargin = dp(4)
            layoutParams = params
        }

        val statusButton = MaterialButton(this).apply {
            text = getString(R.string.update_status)
            isAllCaps = false
            setOnClickListener { showUpdateTripStatusDialog(trip) }
            val params = LinearLayout.LayoutParams(
                0,
                LinearLayout.LayoutParams.WRAP_CONTENT,
                1f
            )
            params.marginEnd = dp(4)
            layoutParams = params
        }

        val manifestButton = MaterialButton(this).apply {
            text = getString(R.string.view_manifest, trip.passengers.size)
            isAllCaps = false
            setOnClickListener { openPassengerManifest(trip) }
            val params = LinearLayout.LayoutParams(
                0,
                LinearLayout.LayoutParams.WRAP_CONTENT,
                1f
            )
            params.marginStart = dp(4)
            layoutParams = params
        }

        val scanButton = MaterialButton(this).apply {
            text = getString(R.string.scan_qr_code)
            isAllCaps = false
            setOnClickListener { openTicketScanner(trip) }
            val params = LinearLayout.LayoutParams(
                0,
                LinearLayout.LayoutParams.WRAP_CONTENT,
                1f
            )
            params.marginEnd = dp(4)
            layoutParams = params
        }

        val allSoldOut = (trip.seatsAvailable == 0)
        val deleteButton = MaterialButton(this, null, com.google.android.material.R.attr.materialButtonOutlinedStyle).apply {
            text = if (allSoldOut) getString(R.string.delete_trip) else "Delete Trip (Locked)"
            isAllCaps = false
            isEnabled = true
            setOnClickListener {
                if (trip.seatsAvailable > 0) {
                    AlertDialog.Builder(this@DriverDashboardActivity)
                        .setTitle("Cannot Delete Trip")
                        .setMessage("You can only delete this trip after ALL seats are sold. Currently, ${trip.seatsAvailable} seats remain available.")
                        .setPositiveButton("OK", null)
                        .show()
                } else {
                    confirmDeleteTrip(trip)
                }
            }
            val params = LinearLayout.LayoutParams(
                0,
                LinearLayout.LayoutParams.WRAP_CONTENT,
                1f
            )
            params.marginStart = dp(4)
            layoutParams = params
        }

        row1.addView(statusButton)
        row1.addView(manifestButton)
        row2.addView(scanButton)
        row2.addView(deleteButton)
        buttonContainer.addView(row1)
        buttonContainer.addView(row2)
        content.addView(buttonContainer)
        card.addView(content)
        return card
    }

    private fun showUpdateTripStatusDialog(trip: DriverTrip) {
        val dialogView = layoutInflater.inflate(R.layout.dialog_update_trip_status, null)
        val dialog = AlertDialog.Builder(this)
            .setView(dialogView)
            .create()

        dialog.window?.setBackgroundDrawableResource(android.R.color.transparent)

        val rgStatus = dialogView.findViewById<RadioGroup>(R.id.rgTripStatus)
        val tilDelay = dialogView.findViewById<TextInputLayout>(R.id.tilDelayReason)
        val etDelay = dialogView.findViewById<TextInputEditText>(R.id.etDelayReason)
        val btnSave = dialogView.findViewById<MaterialButton>(R.id.btnSaveStatus)
        val btnCancel = dialogView.findViewById<MaterialButton>(R.id.btnCancelStatus)

        when (trip.status.lowercase()) {
            "boarding" -> dialogView.findViewById<RadioButton>(R.id.rbStatusBoarding).isChecked = true
            "on route", "onroute", "started" -> dialogView.findViewById<RadioButton>(R.id.rbStatusOnRoute).isChecked = true
            "delayed" -> {
                dialogView.findViewById<RadioButton>(R.id.rbStatusDelayed).isChecked = true
                tilDelay.visibility = View.VISIBLE
            }
            "completed" -> dialogView.findViewById<RadioButton>(R.id.rbStatusCompleted).isChecked = true
            else -> dialogView.findViewById<RadioButton>(R.id.rbStatusScheduled).isChecked = true
        }

        if (!trip.delayReason.isNullOrBlank()) {
            etDelay.setText(trip.delayReason)
        }

        rgStatus.setOnCheckedChangeListener { _, checkedId ->
            tilDelay.visibility = if (checkedId == R.id.rbStatusDelayed) View.VISIBLE else View.GONE
        }

        btnCancel.setOnClickListener { dialog.dismiss() }

        btnSave.setOnClickListener {
            val selectedStatus = when (rgStatus.checkedRadioButtonId) {
                R.id.rbStatusBoarding -> "Boarding"
                R.id.rbStatusOnRoute -> "On Route"
                R.id.rbStatusDelayed -> "Delayed"
                R.id.rbStatusCompleted -> "Completed"
                else -> "Scheduled"
            }
            val delayReasonText = if (selectedStatus == "Delayed") etDelay.text?.toString()?.trim() else null

            dialog.dismiss()
            updateTripStatus(trip.tripId, selectedStatus, delayReasonText)
        }

        dialog.show()
    }

    private fun updateTripStatus(tripId: String, status: String, delayReason: String?) {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.driverProgress)
        progress.visibility = View.VISIBLE
        lifecycleScope.launch {
            repository.updateTripStatus(token, tripId, status, delayReason)
                .onSuccess { updatedTrip ->
                    progress.visibility = View.GONE
                    Snackbar.make(
                        findViewById(R.id.driverRoot),
                        getString(R.string.status_updated_format, updatedTrip.status),
                        Snackbar.LENGTH_LONG
                    ).show()
                    loadDashboard()
                }
                .onFailure { error ->
                    progress.visibility = View.GONE
                    showError(error)
                }
        }
    }

    private fun openTicketScanner(trip: DriverTrip) {
        val intent = Intent(this, TicketScannerActivity::class.java).apply {
            putExtra(TicketScannerActivity.EXTRA_TRIP_ID, trip.tripId)
            putExtra(TicketScannerActivity.EXTRA_PASSENGERS_JSON, com.google.gson.Gson().toJson(trip.passengers))
        }
        startActivity(intent)
    }

    private fun openPassengerManifest(trip: DriverTrip) {
        val intent = Intent(this, PassengerManifestActivity::class.java).apply {
            putExtra(PassengerManifestActivity.EXTRA_TRIP_ID, trip.tripId)
            putExtra(PassengerManifestActivity.EXTRA_TRIP_ROUTE, "${trip.origin} to ${trip.destination}")
            putExtra(PassengerManifestActivity.EXTRA_DEPARTURE_TIME, trip.departureTime)
            putExtra(PassengerManifestActivity.EXTRA_PASSENGERS_JSON, com.google.gson.Gson().toJson(trip.passengers))
        }
        startActivity(intent)
    }

    private fun pickTime(isStart: Boolean) {
        val initial = Calendar.getInstance().apply {
            add(Calendar.DAY_OF_MONTH, 1)
            set(Calendar.HOUR_OF_DAY, if (isStart) 8 else 11)
            set(Calendar.MINUTE, 0)
        }
        DatePickerDialog(
            this,
            { _, year, month, day ->
                val selected = Calendar.getInstance().apply {
                    set(Calendar.YEAR, year)
                    set(Calendar.MONTH, month)
                    set(Calendar.DAY_OF_MONTH, day)
                    set(Calendar.SECOND, 0)
                    set(Calendar.MILLISECOND, 0)
                }
                TimePickerDialog(
                    this,
                    { _, hour, minute ->
                        selected.set(Calendar.HOUR_OF_DAY, hour)
                        selected.set(Calendar.MINUTE, minute)
                        if (isStart) {
                            startCalendar = selected
                        } else {
                            endCalendar = selected
                        }
                        updateSelectedTimesLabel()
                    },
                    initial.get(Calendar.HOUR_OF_DAY),
                    initial.get(Calendar.MINUTE),
                    false
                ).show()
            },
            initial.get(Calendar.YEAR),
            initial.get(Calendar.MONTH),
            initial.get(Calendar.DAY_OF_MONTH)
        ).show()
    }

    private fun updateSelectedTimesLabel() {
        val formatter = SimpleDateFormat("EEE, MMM d 'at' h:mm a", Locale.getDefault())
        val startStr = startCalendar?.time?.let { formatter.format(it) } ?: "Not Selected"
        val endStr = endCalendar?.time?.let { formatter.format(it) } ?: "Not Selected"
        findViewById<TextView>(R.id.tvSelectedTimes).text =
            "Starting Time: $startStr\nEnding Time: $endStr"
    }

    private fun submitTrip() {
        val startCal = startCalendar
        val endCal = endCalendar

        if (startCal == null || endCal == null) {
            Snackbar.make(
                findViewById(R.id.driverRoot),
                "Please select both starting time and ending time.",
                Snackbar.LENGTH_LONG
            ).show()
            return
        }

        if (startCal.timeInMillis <= System.currentTimeMillis()) {
            Snackbar.make(
                findViewById(R.id.driverRoot),
                "Starting time must be in the future.",
                Snackbar.LENGTH_LONG
            ).show()
            return
        }

        if (endCal.timeInMillis <= startCal.timeInMillis) {
            Snackbar.make(
                findViewById(R.id.driverRoot),
                "Ending time must be after starting time.",
                Snackbar.LENGTH_LONG
            ).show()
            return
        }

        val token = session?.accessToken ?: return signOut()
        val isoFormatter = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ssXXX", Locale.US)
        val request = CreateTripRequest(
            departureTime = isoFormatter.format(startCal.time),
            expectedArrival = isoFormatter.format(endCal.time)
        )

        lifecycleScope.launch {
            repository.createTrip(token, request)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.driverRoot), "Trip scheduled successfully!", Snackbar.LENGTH_LONG)
                        .show()
                    startCalendar = null
                    endCalendar = null
                    updateSelectedTimesLabel()
                    loadDashboard()
                }
                .onFailure(::showError)
        }
    }

    private fun confirmDeleteTrip(trip: DriverTrip) {
        AlertDialog.Builder(this)
            .setTitle("Delete Trip")
            .setMessage("All seats for this trip have been sold out. Delete this trip and pass the Active slot to the next driver in the lineup?")
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton("Delete Trip") { _, _ -> deleteTrip(trip.tripId) }
            .show()
    }

    private fun deleteTrip(tripId: String) {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.deleteTrip(token, tripId)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.driverRoot), "Trip deleted and next lineup driver notified.", Snackbar.LENGTH_LONG)
                        .show()
                    loadDashboard()
                    loadNotifications(showToastForNew = false)
                }
                .onFailure(::showError)
        }
    }

    private fun saveProfile() {
        val token = session?.accessToken ?: return signOut()
        val name = findViewById<TextInputEditText>(R.id.etDriverName).text?.toString().orEmpty()
        val phone = findViewById<TextInputEditText>(R.id.etDriverPhone).text?.toString().orEmpty()
        val email = findViewById<TextInputEditText>(R.id.etDriverEmail).text?.toString().orEmpty()

        lifecycleScope.launch {
            repository.updateProfile(token, name, phone, email)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.driverRoot), R.string.profile_saved, Snackbar.LENGTH_LONG)
                        .show()
                    loadDashboard()
                }
                .onFailure(::showError)
        }
    }

    private fun changePassword() {
        val token = session?.accessToken ?: return signOut()
        val oldPass = findViewById<TextInputEditText>(R.id.etDriverOldPassword).text?.toString().orEmpty()
        val newPass = findViewById<TextInputEditText>(R.id.etDriverNewPassword).text?.toString().orEmpty()

        if (oldPass.isBlank() || newPass.isBlank()) {
            Snackbar.make(findViewById(R.id.driverRoot), "Enter your current and new passwords.", Snackbar.LENGTH_LONG).show()
            return
        }

        lifecycleScope.launch {
            repository.changePassword(token, oldPass, newPass)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.driverRoot), "Password changed successfully!", Snackbar.LENGTH_LONG).show()
                    findViewById<TextInputEditText>(R.id.etDriverOldPassword).setText("")
                    findViewById<TextInputEditText>(R.id.etDriverNewPassword).setText("")
                }
                .onFailure(::showError)
        }
    }

    private fun signOut() {
        com.busbooking.mobile.notification.NotificationPollWorker.cancel(applicationContext)
        com.busbooking.mobile.notification.NotificationHelper.clearShownHistory(applicationContext)
        AuthSessionStore.clear(applicationContext)
        val intent = Intent(this, MainActivity::class.java)
        intent.flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
        startActivity(intent)
        finish()
    }

    private fun showError(error: Throwable) {
        Snackbar.make(
            findViewById(R.id.driverRoot),
            error.localizedMessage ?: getString(R.string.request_failed),
            Snackbar.LENGTH_LONG
        ).show()
    }

    private fun label(text: String, size: Int, bold: Boolean = false) =
        TextView(this).apply {
            this.text = text
            textSize = size.toFloat()
            setTextColor(getColor(if (bold) R.color.ink else R.color.ink_muted))
            if (bold) setTypeface(typeface, android.graphics.Typeface.BOLD)
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            )
            params.topMargin = dp(4)
            layoutParams = params
        }

    private fun formatDeparture(value: String): String {
        val cleaned = value.replace("Z", "+00:00").replace(Regex("\\.\\d+(?=[+-])"), "")
        val parser = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ssXXX", Locale.US)
        val date = parser.parse(cleaned, ParsePosition(0)) ?: return value
        return SimpleDateFormat("EEE, MMM d 'at' h:mm a", Locale.getDefault()).format(date)
    }

    private fun formatFare(value: Double) = String.format(Locale.US, "%.2f", value)

    private fun dp(value: Int) = (value * resources.displayMetrics.density).toInt()
}

package com.busbooking.mobile

import android.app.Activity
import android.app.AlertDialog
import android.content.Intent
import android.content.res.ColorStateList
import android.os.Bundle
import android.os.CountDownTimer
import android.view.View
import android.view.ViewGroup
import android.widget.ArrayAdapter
import android.widget.AutoCompleteTextView
import android.widget.GridLayout
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.RadioButton
import android.widget.RadioGroup
import android.widget.ScrollView
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.busbooking.mobile.model.BatchReservationResponse
import com.busbooking.mobile.model.FeedbackBoardResponse
import com.busbooking.mobile.model.FeedbackItemResponse
import com.busbooking.mobile.model.FeedbackRecipientDriverResponse
import com.busbooking.mobile.model.NotificationBoardResponse
import com.busbooking.mobile.model.NotificationResponse
import android.widget.Filter
import com.busbooking.mobile.model.PassengerTicketResponse
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.PaymentMethodOptionResponse
import com.busbooking.mobile.model.RouteOptionResponse
import com.busbooking.mobile.model.SendFeedbackRequest
import com.google.android.material.bottomnavigation.BottomNavigationView
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import java.text.ParsePosition
import java.text.SimpleDateFormat
import java.util.Locale
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

class PassengerDashboardActivity : com.busbooking.mobile.ui.base.BaseNetworkActivity() {
    private val repository = BookingRepository()
    private val session get() = AuthSessionStore.session

    private var allTrips: List<PassengerTrip> = emptyList()
    private var availableRoutes: List<RouteOptionResponse> = emptyList()
    private var routeFilterOptions: List<String> = listOf("All Routes")
    private var selectedRouteId: Long? = null

    private var availableDrivers: List<FeedbackRecipientDriverResponse> = emptyList()
    private var selectedFeedbackRecipientType: String = "Driver"
    private var selectedFeedbackDriverUserId: String? = null
    private var selectedFeedbackRating: Int = 5
    private var availablePaymentMethods: List<PaymentMethodOptionResponse> = defaultPaymentMethodOptions()

    private val chapaCheckoutLauncher = registerForActivityResult(
        ActivityResultContracts.StartActivityForResult()
    ) { result ->
        if (result.resultCode == Activity.RESULT_OK) {
            val txRef = result.data?.getStringExtra(ChapaCheckoutActivity.EXTRA_TX_REF).orEmpty()
            if (txRef.isNotBlank()) {
                verifyChapaPayment(txRef)
            }
        } else {
            Snackbar.make(
                findViewById(R.id.passengerRoot),
                "Chapa checkout was closed before confirmation.",
                Snackbar.LENGTH_LONG
            ).show()
            loadTrips()
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_passenger_dashboard)

        AuthSessionStore.init(applicationContext)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.passengerRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        if (session?.role != "Passenger") {
            signOut()
            return
        }

        setupBottomNavigation()
        setupNotificationsForDashboard()
        findViewById<MaterialButton>(R.id.btnPassengerAppGuide)?.setOnClickListener {
            com.busbooking.mobile.ui.components.GuideDialogHelper.showGuideIfNeeded(this, forceShow = true)
        }
        com.busbooking.mobile.ui.components.GuideDialogHelper.showGuideIfNeeded(this, forceShow = false)

        findViewById<MaterialButton>(R.id.btnPassengerLogout).setOnClickListener { signOut() }
        findViewById<MaterialButton>(R.id.btnSavePassengerProfile).setOnClickListener { saveProfile() }
        findViewById<MaterialButton>(R.id.btnChangePassengerPassword).setOnClickListener { changePassword() }
        findViewById<MaterialButton>(R.id.btnPassengerMarkAllRead).setOnClickListener { markAllNotificationsRead() }
        findViewById<MaterialButton>(R.id.btnPassengerClearNotifications).setOnClickListener { confirmDeleteAllNotifications() }
        findViewById<MaterialButton>(R.id.btnSendPassengerFeedback).setOnClickListener { submitFeedback() }

        findViewById<TextView>(R.id.tvPassengerGreeting).text = "Hello, ${session?.fullName.orEmpty()}"

        setupRouteFilter()
        setupFeedbackForm()
        loadRoutesForFilter()
        loadPaymentMethods()
        loadProfile()
        loadTrips()
        loadTickets()
        loadNotifications(showToastForNew = false)
        loadFeedbackBoard()
        startNotificationPolling()
        handleNotificationNavigation(intent)
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        setIntent(intent)
        handleNotificationNavigation(intent)
    }

    private fun handleNotificationNavigation(intent: Intent?) {
        if (intent?.getBooleanExtra(com.busbooking.mobile.notification.NotificationHelper.EXTRA_NAVIGATE_TO_NOTIFICATIONS, false) == true) {
            findViewById<BottomNavigationView>(R.id.bottomNavPassenger).selectedItemId = R.id.nav_passenger_notifications
            intent.removeExtra(com.busbooking.mobile.notification.NotificationHelper.EXTRA_NAVIGATE_TO_NOTIFICATIONS)
        }
    }

    private fun startNotificationPolling() {
        lifecycleScope.launch {
            while (isActive) {
                delay(15_000)
                loadNotifications(showToastForNew = true)
            }
        }
    }

    private fun setupBottomNavigation() {
        val bottomNav = findViewById<BottomNavigationView>(R.id.bottomNavPassenger)
        val bookTab = findViewById<View>(R.id.scrollPassengerBookTab)
        val ticketsTab = findViewById<View>(R.id.scrollPassengerTicketsTab)
        val notificationsTab = findViewById<View>(R.id.scrollPassengerNotificationsTab)
        val feedbackTab = findViewById<View>(R.id.scrollPassengerFeedbackTab)
        val profileTab = findViewById<View>(R.id.scrollPassengerProfileTab)
        val headerTitle = findViewById<TextView>(R.id.tvPassengerHeaderTitle)

        fun hideAllTabs() {
            bookTab.visibility = View.GONE
            ticketsTab.visibility = View.GONE
            notificationsTab.visibility = View.GONE
            feedbackTab.visibility = View.GONE
            profileTab.visibility = View.GONE
        }

        bottomNav.setOnItemSelectedListener { item ->
            hideAllTabs()
            when (item.itemId) {
                R.id.nav_passenger_trips -> {
                    bookTab.visibility = View.VISIBLE
                    headerTitle.text = "Book Trips"
                    loadTrips()
                    true
                }
                R.id.nav_passenger_tickets -> {
                    ticketsTab.visibility = View.VISIBLE
                    headerTitle.text = "My Tickets"
                    loadTickets()
                    true
                }
                R.id.nav_passenger_notifications -> {
                    notificationsTab.visibility = View.VISIBLE
                    headerTitle.text = "Notification Board"
                    loadNotifications(showToastForNew = false)
                    true
                }
                R.id.nav_passenger_feedback -> {
                    feedbackTab.visibility = View.VISIBLE
                    headerTitle.text = "Feedback Board"
                    loadFeedbackBoard()
                    true
                }
                R.id.nav_passenger_profile -> {
                    profileTab.visibility = View.VISIBLE
                    headerTitle.text = "Profile & Settings"
                    loadProfile()
                    true
                }
                else -> false
            }
        }
    }

    private fun setupRouteFilter() {
        val autoComplete = findViewById<AutoCompleteTextView>(R.id.actvRouteFilter)
        bindRouteFilterAdapter(autoComplete)
        autoComplete.threshold = 0
        autoComplete.setOnClickListener { autoComplete.showDropDown() }
        autoComplete.setOnItemClickListener { _, _, position, _ ->
            if (position == 0) {
                selectedRouteId = null
            } else {
                val routeIndex = position - 1
                if (routeIndex in availableRoutes.indices) {
                    selectedRouteId = availableRoutes[routeIndex].routeId
                }
            }
            applyTripFilter()
        }
    }

    private fun bindRouteFilterAdapter(autoComplete: AutoCompleteTextView) {
        val items = routeFilterOptions.toList()
        val adapter = object : ArrayAdapter<String>(
            this,
            android.R.layout.simple_dropdown_item_1line,
            items
        ) {
            private val noFilter = object : Filter() {
                override fun performFiltering(constraint: CharSequence?): FilterResults {
                    return FilterResults().apply {
                        values = items
                        count = items.size
                    }
                }

                override fun publishResults(constraint: CharSequence?, results: FilterResults?) {
                    notifyDataSetChanged()
                }
            }

            override fun getFilter(): Filter = noFilter
        }
        autoComplete.setAdapter(adapter)
    }

    private fun loadRoutesForFilter() {
        val token = session?.accessToken ?: return
        lifecycleScope.launch {
            repository.getRoutes(token)
                .onSuccess { routes ->
                    availableRoutes = routes
                    val duplicateDirections = routes
                        .groupingBy { "${it.origin.lowercase(Locale.US)}|${it.destination.lowercase(Locale.US)}" }
                        .eachCount()
                    routeFilterOptions = listOf("All Routes") + routes.map { route ->
                        val key = "${route.origin.lowercase(Locale.US)}|${route.destination.lowercase(Locale.US)}"
                        if ((duplicateDirections[key] ?: 0) > 1) {
                            "${route.origin} to ${route.destination} (${route.routeName})"
                        } else {
                            "${route.origin} to ${route.destination}"
                        }
                    }
                    val autoComplete = findViewById<AutoCompleteTextView>(R.id.actvRouteFilter)
                    bindRouteFilterAdapter(autoComplete)
                    val selectedIndex = availableRoutes.indexOfFirst { it.routeId == selectedRouteId }
                    if (selectedIndex >= 0 && selectedIndex + 1 < routeFilterOptions.size) {
                        autoComplete.setText(routeFilterOptions[selectedIndex + 1], false)
                    } else {
                        selectedRouteId = null
                        autoComplete.setText("All Routes", false)
                    }
                    applyTripFilter()
                }
        }
    }

    private fun setupFeedbackForm() {
        val recipientTypes = arrayOf("Driver", "Admin")
        val actvType = findViewById<AutoCompleteTextView>(R.id.actvPassengerFeedbackRecipientType)
        val tilDriver = findViewById<View>(R.id.tilPassengerSelectDriver)
        val tvDefaultAdmin = findViewById<View>(R.id.tvPassengerDefaultAdminLabel)

        actvType.setAdapter(ArrayAdapter(this, android.R.layout.simple_dropdown_item_1line, recipientTypes))
        actvType.setOnItemClickListener { _, _, position, _ ->
            selectedFeedbackRecipientType = recipientTypes[position]
            if (selectedFeedbackRecipientType == "Admin") {
                tilDriver.visibility = View.GONE
                tvDefaultAdmin.visibility = View.VISIBLE
                selectedFeedbackDriverUserId = null
            } else {
                tilDriver.visibility = View.VISIBLE
                tvDefaultAdmin.visibility = View.GONE
            }
        }

        val ratings = arrayOf(
            "5 - Excellent",
            "4 - Good",
            "3 - Average",
            "2 - Poor",
            "1 - Very Poor"
        )
        val ratingValues = intArrayOf(5, 4, 3, 2, 1)
        val actvRating = findViewById<AutoCompleteTextView>(R.id.actvPassengerFeedbackRating)
        actvRating.setAdapter(ArrayAdapter(this, android.R.layout.simple_dropdown_item_1line, ratings))
        actvRating.setOnItemClickListener { _, _, position, _ ->
            selectedFeedbackRating = ratingValues[position]
        }
    }

    private fun loadProfile() {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.getProfile(token)
                .onSuccess { profile ->
                    findViewById<TextInputEditText>(R.id.etPassengerName).setText(profile.fullName)
                    findViewById<TextInputEditText>(R.id.etPassengerEmail).setText(profile.email)
                    findViewById<TextInputEditText>(R.id.etPassengerPhone).setText(profile.phoneNumber)
                }
                .onFailure(::showError)
        }
    }

    private fun loadTrips() {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.passengerProgress)
        progress.visibility = View.VISIBLE
        lifecycleScope.launch {
            repository.getPassengerTrips(token)
                .onSuccess { trips ->
                    allTrips = trips
                    applyTripFilter()
                }
                .onFailure(::showError)
            progress.visibility = View.GONE
        }
    }

    private fun applyTripFilter() {
        val selectedRoute = availableRoutes.firstOrNull { it.routeId == selectedRouteId }
        val filtered = if (selectedRoute == null) {
            allTrips
        } else {
            allTrips.filter { trip ->
                (trip.routeId > 0L && trip.routeId == selectedRoute.routeId) ||
                    (trip.origin.trim().equals(selectedRoute.origin.trim(), ignoreCase = true) &&
                        trip.destination.trim().equals(selectedRoute.destination.trim(), ignoreCase = true))
            }
        }
        renderTrips(filtered)
    }

    private fun renderTrips(trips: List<PassengerTrip>) {
        val tripList = findViewById<LinearLayout>(R.id.passengerTripList)
        tripList.removeAllViews()
        findViewById<TextView>(R.id.tvPassengerEmptyTrips).visibility =
            if (trips.isEmpty()) View.VISIBLE else View.GONE
        trips.forEach { trip -> tripList.addView(createTripCard(trip)) }
    }

    private fun createTripCard(trip: PassengerTrip): View {
        val card = MaterialCardView(this).apply {
            radius = dp(16).toFloat()
            cardElevation = dp(2).toFloat()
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
        content.addView(label("${trip.origin} to ${trip.destination}", 19, true, getColor(R.color.ink)))
        content.addView(label(
            "${trip.busName} · Level: ${trip.busLevel} · ${trip.seatCapacity} Seats Bus · Status: ${trip.status}",
            14, false, getColor(R.color.ink_muted)
        ))
        content.addView(label("Departure: ${formatDeparture(trip.departureTime)}", 13, false, getColor(R.color.ink_muted)))
        content.addView(label("Expected Arrival: ${formatDeparture(trip.expectedArrival)}", 13, false, getColor(R.color.ink_muted)))
        content.addView(label(
            "Fare: ETB ${formatFare(trip.fare)} per seat",
            15, true, getColor(R.color.brand_teal)
        ))
        if (!trip.delayReason.isNullOrBlank()) {
            content.addView(label(getString(R.string.delay_reason_format, trip.delayReason), 13))
        }
        content.addView(label(
            "Available Seats: ${trip.seatsAvailable} of ${trip.seatCapacity}",
            15, true, if (trip.seatsAvailable > 0) getColor(R.color.brand_teal) else getColor(R.color.danger_red)
        ))
        content.addView(label(
            "Driver: ${trip.driverName} · Phone: ${trip.driverPhone}",
            13, false, getColor(R.color.ink_muted)
        ))
        val isCompleted = trip.status.equals("Completed", ignoreCase = true)
        val bookButton = MaterialButton(this).apply {
            text = if (isCompleted) getString(R.string.trip_completed) else "Select Seat(s) & Book"
            isAllCaps = false
            textSize = 15f
            isEnabled = trip.seatsAvailable > 0 && !isCompleted
            backgroundTintList = ColorStateList.valueOf(getColor(R.color.brand_teal))
            setOnClickListener { showSeatPicker(trip) }
        }
        content.addView(bookButton)
        card.addView(content)
        return card
    }

    private fun showSeatPicker(trip: PassengerTrip) {
        val selectedSeats = mutableSetOf<Int>()

        val container = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(16), dp(12), dp(16), dp(12))
        }

        val tvInstructions = TextView(this).apply {
            text = "Tap one or more available seats to select them:"
            textSize = 14f
            setTextColor(getColor(R.color.ink_muted))
        }
        container.addView(tvInstructions)

        val grid = GridLayout(this).apply {
            columnCount = 5
            setPadding(0, dp(12), 0, dp(12))
        }

        val seatButtons = mutableMapOf<Int, MaterialButton>()

        for (seatNumber in 1..trip.seatCapacity) {
            val occupied = seatNumber in trip.occupiedSeats
            val seatBtn = MaterialButton(this).apply {
                text = seatNumber.toString()
                textSize = 14f
                setTypeface(typeface, android.graphics.Typeface.BOLD)
                minimumWidth = dp(52)
                minimumHeight = dp(52)
                insetTop = 0
                insetBottom = 0

                if (occupied) {
                    isEnabled = false
                    backgroundTintList = ColorStateList.valueOf(getColor(R.color.seat_occupied_bg))
                    setTextColor(getColor(R.color.seat_occupied_text))
                } else {
                    isEnabled = true
                    backgroundTintList = ColorStateList.valueOf(getColor(R.color.seat_available_bg))
                    setTextColor(getColor(R.color.seat_available_text))
                }
            }
            seatButtons[seatNumber] = seatBtn

            val params = GridLayout.LayoutParams().apply {
                width = dp(56)
                height = dp(56)
                setMargins(dp(3), dp(3), dp(3), dp(3))
            }
            grid.addView(seatBtn, params)
        }

        val scrollView = ScrollView(this).apply {
            addView(grid)
            layoutParams = ViewGroup.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(320))
        }
        container.addView(scrollView)

        val tvSelectionSummary = TextView(this).apply {
            text = "Selected: None (0 seats)\nTotal Fare: ETB 0.00"
            textSize = 15f
            setTextColor(getColor(R.color.brand_teal))
            setTypeface(typeface, android.graphics.Typeface.BOLD)
            setPadding(0, dp(8), 0, dp(8))
        }
        container.addView(tvSelectionSummary)

        var alertDialog: AlertDialog? = null

        val btnProceed = MaterialButton(this).apply {
            text = "Proceed to 1-Min Hold & Payment"
            isAllCaps = false
            textSize = 15f
            isEnabled = false
            backgroundTintList = ColorStateList.valueOf(getColor(R.color.brand_teal))
            setOnClickListener {
                alertDialog?.dismiss()
                reserveSelectedSeats(trip, selectedSeats.sorted())
            }
        }
        container.addView(btnProceed)

        // Wire click handlers for multi-seat selection
        seatButtons.forEach { (seatNum, button) ->
            if (button.isEnabled) {
                button.setOnClickListener {
                    if (seatNum in selectedSeats) {
                        selectedSeats.remove(seatNum)
                        button.backgroundTintList = ColorStateList.valueOf(getColor(R.color.seat_available_bg))
                        button.setTextColor(getColor(R.color.seat_available_text))
                    } else {
                        selectedSeats.add(seatNum)
                        button.backgroundTintList = ColorStateList.valueOf(getColor(R.color.seat_selected_bg))
                        button.setTextColor(getColor(R.color.seat_selected_text))
                    }

                    if (selectedSeats.isEmpty()) {
                        tvSelectionSummary.text = "Selected: None (0 seats)\nTotal Fare: ETB 0.00"
                        btnProceed.isEnabled = false
                    } else {
                        val totalFare = selectedSeats.size * trip.fare
                        tvSelectionSummary.text = "Selected Seats: ${selectedSeats.sorted().joinToString(", ")} (${selectedSeats.size} seats)\nTotal Fare: ETB ${formatFare(totalFare)}"
                        btnProceed.isEnabled = true
                    }
                }
            }
        }

        alertDialog = AlertDialog.Builder(this)
            .setTitle("Select Seats - ${trip.origin} to ${trip.destination}")
            .setView(container)
            .setNegativeButton(android.R.string.cancel, null)
            .create()

        alertDialog.show()
    }

    private fun reserveSelectedSeats(trip: PassengerTrip, seatNumbers: List<Int>) {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.passengerProgress)
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            repository.reserveSeatsBatch(token, trip.tripId, seatNumbers)
                .onSuccess { batchRes ->
                    loadTrips()
                    showMultiPaymentTimerDialog(trip, batchRes)
                }
                .onFailure { err ->
                    showError(err)
                    loadTrips()
                }
            progress.visibility = View.GONE
        }
    }

    private fun showMultiPaymentTimerDialog(trip: PassengerTrip, batchRes: BatchReservationResponse) {
        val layout = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(16), dp(20), dp(16))
        }

        val seatNumsStr = batchRes.reservations.map { it.seatNumber }.joinToString(", ")
        val plateNo = batchRes.plateNumber ?: "ET-B-10001"

        val tvDetails = TextView(this).apply {
            text = "Trip: ${trip.origin} to ${trip.destination}\n" +
                "Bus Plate Number: $plateNo\n" +
                "Seat Numbers: $seatNumsStr (${batchRes.reservations.size} seats)\n" +
                "Total Amount: ETB ${formatFare(batchRes.totalAmount)}"
            textSize = 15f
            setTextColor(getColor(R.color.ink))
        }
        val tvTimer = TextView(this).apply {
            text = "Hold Expires In: 1:00"
            textSize = 18f
            setTextColor(getColor(R.color.brand_teal))
            setTypeface(typeface, android.graphics.Typeface.BOLD)
            setPadding(0, dp(12), 0, dp(12))
        }
        val tvNote = TextView(this).apply {
            text = "Your seats are held while you complete payment. Choose a payment method below:"
            textSize = 13f
            setTextColor(getColor(R.color.ink_muted))
        }

        val methods = availablePaymentMethods.ifEmpty { defaultPaymentMethodOptions() }
        var selectedMethod = methods.first()

        val tvMethodHeader = TextView(this).apply {
            text = "Select Payment Method"
            textSize = 15f
            setTextColor(getColor(R.color.ink))
            setTypeface(typeface, android.graphics.Typeface.BOLD)
            setPadding(0, dp(14), 0, dp(6))
        }

        val radioGroup = RadioGroup(this).apply {
            orientation = RadioGroup.VERTICAL
        }

        methods.forEachIndexed { index, method ->
            val radioBtn = RadioButton(this).apply {
                id = View.generateViewId()
                text = "${method.label}\n${method.description}"
                textSize = 14f
                setTextColor(getColor(R.color.ink))
                buttonTintList = ColorStateList.valueOf(getColor(R.color.brand_teal))
                setPadding(dp(8), dp(6), dp(8), dp(6))
            }
            radioGroup.addView(radioBtn)
            if (index == 0) {
                radioGroup.check(radioBtn.id)
            }
            radioBtn.setOnCheckedChangeListener { _, isChecked ->
                if (isChecked) {
                    selectedMethod = method
                }
            }
        }

        layout.addView(tvDetails)
        layout.addView(tvTimer)
        layout.addView(tvNote)
        layout.addView(tvMethodHeader)
        layout.addView(radioGroup)

        val scrollWrapper = ScrollView(this).apply {
            addView(layout)
        }

        var dialog: AlertDialog? = null
        var isCompleted = false

        val countDownTimer = object : CountDownTimer(60_000, 1000) {
            override fun onTick(millisUntilFinished: Long) {
                val secondsLeft = (millisUntilFinished / 1000).toInt()
                tvTimer.text = String.format(Locale.US, "Hold Expires In: 0:%02d", secondsLeft)
            }

            override fun onFinish() {
                if (!isCompleted) {
                    isCompleted = true
                    dialog?.dismiss()
                    Snackbar.make(
                        findViewById(R.id.passengerRoot),
                        "1 minute payment window expired. Held seats were released.",
                        Snackbar.LENGTH_LONG
                    ).show()
                    loadTrips()
                }
            }
        }

        val resIds = batchRes.reservations.map { it.reservationId }

        dialog = AlertDialog.Builder(this)
            .setTitle("Complete Payment (Chapa)")
            .setView(scrollWrapper)
            .setCancelable(false)
            .setNegativeButton("Cancel Hold") { _, _ ->
                if (!isCompleted) {
                    isCompleted = true
                    countDownTimer.cancel()
                    submitMultiSimulatedPayment(resIds, succeeded = false)
                }
            }
            .setPositiveButton("Pay Now") { _, _ ->
                if (!isCompleted) {
                    isCompleted = true
                    countDownTimer.cancel()
                    startChapaCheckout(resIds, selectedMethod.code, selectedMethod.label)
                }
            }
            .create()

        dialog.show()
        countDownTimer.start()
    }

    private fun loadPaymentMethods() {
        val token = session?.accessToken ?: return
        lifecycleScope.launch {
            repository.getPaymentMethods(token)
                .onSuccess { methods ->
                    if (methods.isNotEmpty()) {
                        availablePaymentMethods = methods
                    }
                }
        }
    }

    private fun defaultPaymentMethodOptions(): List<PaymentMethodOptionResponse> = listOf(
        PaymentMethodOptionResponse("TELEBIRR", "Telebirr", "Pay with your Telebirr wallet via Chapa"),
        PaymentMethodOptionResponse("CBE_BIRR", "CBE Birr", "Pay with CBE Birr mobile wallet via Chapa"),
        PaymentMethodOptionResponse("MOBILE_BANKING", "Mobile Banking", "Pay with Ethiopian banks, M-Pesa, or card via Chapa")
    )

    private fun startChapaCheckout(
        reservationIds: List<String>,
        paymentMethodCode: String,
        paymentMethodLabel: String
    ) {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.passengerProgress)
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            repository.initializeChapaPayment(token, reservationIds, paymentMethodCode)
                .onSuccess { init ->
                    val intent = Intent(this@PassengerDashboardActivity, ChapaCheckoutActivity::class.java).apply {
                        putExtra(ChapaCheckoutActivity.EXTRA_CHECKOUT_URL, init.checkoutUrl)
                        putExtra(ChapaCheckoutActivity.EXTRA_RETURN_URL_PREFIX, init.returnUrlPrefix)
                        putExtra(ChapaCheckoutActivity.EXTRA_TX_REF, init.txRef)
                        putExtra(ChapaCheckoutActivity.EXTRA_PAYMENT_METHOD_LABEL, paymentMethodLabel)
                    }
                    chapaCheckoutLauncher.launch(intent)
                }
                .onFailure { error ->
                    showError(error)
                    loadTrips()
                }
            progress.visibility = View.GONE
        }
    }

    private fun verifyChapaPayment(txRef: String) {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.passengerProgress)
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            repository.verifyChapaPayment(token, txRef)
                .onSuccess { batchRes ->
                    showConfirmedBookingDialog(batchRes)
                    loadTrips()
                    loadTickets()
                    loadNotifications(showToastForNew = true)
                }
                .onFailure { error ->
                    showError(error)
                    loadTrips()
                }
            progress.visibility = View.GONE
        }
    }

    private fun showConfirmedBookingDialog(batchRes: BatchReservationResponse) {
        if (batchRes.reservations.isNotEmpty()) {
            val ticketLines = batchRes.reservations.joinToString("\n") { res ->
                "• Seat ${res.seatNumber} → Ticket ID: ${res.ticketNumber ?: "Pending"}"
            }
            AlertDialog.Builder(this@PassengerDashboardActivity)
                .setTitle("Booking & Payment Confirmed!")
                .setMessage(
                    "${batchRes.reservations.size} Ticket(s) Issued (1 Ticket per Seat):\n\n" +
                        "$ticketLines\n\n" +
                        "Bus Plate Number: ${batchRes.plateNumber ?: "ET-B-10001"}\n" +
                        "Total Amount Paid: ETB ${formatFare(batchRes.totalAmount)}"
                )
                .setPositiveButton("View in My Tickets") { d, _ ->
                    d.dismiss()
                    findViewById<BottomNavigationView>(R.id.bottomNavPassenger).selectedItemId = R.id.nav_passenger_tickets
                }
                .show()
        }
    }

    private fun submitMultiSimulatedPayment(reservationIds: List<String>, succeeded: Boolean) {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.passengerProgress)
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            repository.simulatePaymentBatch(token, reservationIds, succeeded)
                .onSuccess { batchRes ->
                    if (succeeded && batchRes.reservations.isNotEmpty()) {
                        showConfirmedBookingDialog(batchRes)
                    } else {
                        Snackbar.make(
                            findViewById(R.id.passengerRoot),
                            "Payment was cancelled; seats released.",
                            Snackbar.LENGTH_LONG
                        ).show()
                    }
                    loadTrips()
                    loadTickets()
                    loadNotifications(showToastForNew = true)
                }
                .onFailure { error ->
                    showError(error)
                    loadTrips()
                }
            progress.visibility = View.GONE
        }
    }

    private fun loadTickets() {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.passengerProgress)
        progress.visibility = View.VISIBLE
        lifecycleScope.launch {
            repository.getPassengerTickets(token)
                .onSuccess(::renderTickets)
                .onFailure(::showError)
            progress.visibility = View.GONE
        }
    }

    private fun renderTickets(tickets: List<PassengerTicketResponse>) {
        val ticketList = findViewById<LinearLayout>(R.id.passengerTicketList)
        ticketList.removeAllViews()
        findViewById<TextView>(R.id.tvEmptyTickets).visibility =
            if (tickets.isEmpty()) View.VISIBLE else View.GONE

        tickets.forEach { ticket -> ticketList.addView(createTicketCard(ticket)) }
    }

    private fun createTicketCard(ticket: PassengerTicketResponse): View {
        val card = MaterialCardView(this).apply {
            radius = dp(16).toFloat()
            cardElevation = dp(2).toFloat()
            strokeWidth = dp(1)
            setStrokeColor(getColor(R.color.brand_teal))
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
        content.addView(label("Ticket ID: ${ticket.ticketNumber}", 17, true, getColor(R.color.ink)))
        content.addView(label("Route: ${ticket.origin} to ${ticket.destination}", 15, false, getColor(R.color.ink_muted)))
        content.addView(label("Bus Plate Number: ${ticket.plateNumber} (${ticket.busName})", 14, false, getColor(R.color.ink_muted)))
        content.addView(label("Seat Number: ${ticket.seatNumber} (1 Ticket = 1 Seat)", 14, true, getColor(R.color.ink)))
        content.addView(label("Fare Paid: ETB ${formatFare(ticket.totalAmount)}", 15, true, getColor(R.color.brand_teal)))
        content.addView(label("Departure: ${formatDeparture(ticket.departureTime)}", 13, false, getColor(R.color.ink_muted)))

        val isIssued = ticket.ticketStatus.equals("Issued", ignoreCase = true)
        val isScanned = ticket.ticketStatus.equals("Scanned", ignoreCase = true) ||
            ticket.ticketStatus.equals("Used", ignoreCase = true)
        val statusLabel = when {
            isIssued -> "Issued (Valid)"
            isScanned -> "Scanned"
            else -> ticket.ticketStatus
        }
        content.addView(
            label(
                "Status: $statusLabel",
                13,
                true,
                when {
                    isIssued -> getColor(R.color.brand_teal)
                    isScanned -> getColor(R.color.brand_coral)
                    else -> getColor(R.color.ink_muted)
                }
            )
        )

        if (isIssued) {
            val cancelButton = MaterialButton(this).apply {
                text = "Cancel Ticket"
                isAllCaps = false
                textSize = 14f
                backgroundTintList = ColorStateList.valueOf(getColor(R.color.danger_red))
                setOnClickListener { confirmDeleteTicket(ticket) }
            }
            content.addView(cancelButton)
        }
        card.addView(content)
        return card
    }

    private fun confirmDeleteTicket(ticket: PassengerTicketResponse) {
        val feePercent = ticket.refundFeePercent.coerceIn(0.0, 100.0)
        val refundLine = when {
            !ticket.allowRefunds -> "Refund policy: Refunds are currently disabled (no refund will be issued)."
            feePercent >= 100.0 -> "Cancellation fee: 100% (ETB 0.00 refund)."
            feePercent > 0.0 -> {
                val netRefund = kotlin.math.round(ticket.totalAmount * (1.0 - feePercent / 100.0) * 100.0) / 100.0
                val penaltyFee = (ticket.totalAmount - netRefund).coerceAtLeast(0.0)
                val feeLabel = if (feePercent % 1.0 == 0.0) "${feePercent.toInt()}%" else String.format(Locale.US, "%.2f%%", feePercent)
                "Cancellation fee ($feeLabel): ETB ${formatFare(penaltyFee)}\nEstimated refund: ETB ${formatFare(netRefund)}"
            }
            else -> "Full refund: ETB ${formatFare(ticket.totalAmount)}"
        }

        AlertDialog.Builder(this)
            .setTitle("Cancel Ticket")
            .setMessage(
                "Are you sure you want to cancel ticket '${ticket.ticketNumber}' (Seat ${ticket.seatNumber})?\n\n" +
                    "$refundLine\n\n" +
                    "Your seat will be released back to available status."
            )
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton("Confirm Cancel") { _, _ -> deleteTicket(ticket.ticketId) }
            .show()
    }

    private fun deleteTicket(ticketId: String) {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.deletePassengerTicket(token, ticketId)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.passengerRoot), "Ticket cancelled and seat released!", Snackbar.LENGTH_LONG)
                        .show()
                    loadTickets()
                    loadTrips()
                    loadNotifications(showToastForNew = true)
                }
                .onFailure(::showError)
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
                        context = this@PassengerDashboardActivity,
                        board = board,
                        role = "Passenger"
                    )
                    if (showToastForNew && newlyAlerted.isNotEmpty()) {
                        val newest = newlyAlerted.first()
                        Snackbar.make(
                            findViewById(R.id.passengerRoot),
                            "${newest.title}: ${newest.message}",
                            Snackbar.LENGTH_LONG
                        ).show()
                    }
                }
        }
    }

    private fun updateNotificationBadge(unreadCount: Int) {
        val bottomNav = findViewById<BottomNavigationView>(R.id.bottomNavPassenger)
        if (unreadCount > 0) {
            val badge = bottomNav.getOrCreateBadge(R.id.nav_passenger_notifications)
            badge.isVisible = true
            badge.number = unreadCount
        } else {
            bottomNav.removeBadge(R.id.nav_passenger_notifications)
        }
    }

    private fun renderNotificationBoard(board: NotificationBoardResponse) {
        val list = findViewById<LinearLayout>(R.id.passengerNotificationList)
        val empty = findViewById<TextView>(R.id.tvEmptyPassengerNotifications)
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
        content.addView(label("$unreadTag${item.title}", 15, true, getColor(R.color.ink)))
        content.addView(label(item.message, 13, false, getColor(R.color.ink_muted)))
        content.addView(label(formatDeparture(item.createdAt), 12, false, getColor(R.color.ink_muted)))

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
        availableDrivers = board.availableDrivers
        val driverNames = availableDrivers.map { "${it.driverName} (${it.plateNumber})" }
        val actvDriver = findViewById<AutoCompleteTextView>(R.id.actvPassengerFeedbackDriver)
        actvDriver.setAdapter(ArrayAdapter(this, android.R.layout.simple_dropdown_item_1line, driverNames))
        actvDriver.setOnItemClickListener { _, _, position, _ ->
            if (position in availableDrivers.indices) {
                selectedFeedbackDriverUserId = availableDrivers[position].userId
            }
        }

        val sentList = findViewById<LinearLayout>(R.id.passengerSentFeedbackList)
        val emptySent = findViewById<TextView>(R.id.tvEmptyPassengerFeedback)
        sentList.removeAllViews()
        emptySent.visibility = if (board.sentFeedbacks.isEmpty()) View.VISIBLE else View.GONE
        board.sentFeedbacks.forEach { item ->
            sentList.addView(createFeedbackCard(item))
        }
    }

    private fun createFeedbackCard(item: FeedbackItemResponse): View {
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

        content.addView(label("To: ${item.recipientName} (${item.recipientRole}) · ${item.rating}/5 ★", 15, true, getColor(R.color.ink)))
        if (!item.subject.isNullOrBlank()) {
            content.addView(label("Subject: ${item.subject}", 13, true, getColor(R.color.ink)))
        }
        content.addView(label(item.comment, 14, false, getColor(R.color.ink_muted)))
        content.addView(label(formatDeparture(item.createdAt), 12, false, getColor(R.color.ink_muted)))
        card.addView(content)
        return card
    }

    private fun submitFeedback() {
        val token = session?.accessToken ?: return signOut()
        val subjectInput = findViewById<TextInputEditText>(R.id.etPassengerFeedbackSubject)
        val commentInput = findViewById<TextInputEditText>(R.id.etPassengerFeedbackComment)
        val subject = subjectInput.text?.toString()?.trim()?.takeIf { it.isNotBlank() }
        val comment = commentInput.text?.toString()?.trim().orEmpty()

        if (selectedFeedbackRecipientType == "Driver" && selectedFeedbackDriverUserId.isNullOrBlank()) {
            Snackbar.make(
                findViewById(R.id.passengerRoot),
                "Please choose a driver by name.",
                Snackbar.LENGTH_LONG
            ).show()
            return
        }

        if (comment.isBlank()) {
            Snackbar.make(
                findViewById(R.id.passengerRoot),
                "Please enter your feedback message.",
                Snackbar.LENGTH_LONG
            ).show()
            return
        }

        val btn = findViewById<MaterialButton>(R.id.btnSendPassengerFeedback)
        btn.isEnabled = false
        lifecycleScope.launch {
            repository.sendFeedback(
                token,
                SendFeedbackRequest(
                    recipientType = selectedFeedbackRecipientType,
                    recipientUserId = if (selectedFeedbackRecipientType == "Driver") selectedFeedbackDriverUserId else null,
                    rating = selectedFeedbackRating,
                    subject = subject,
                    comment = comment
                )
            )
                .onSuccess {
                    subjectInput.setText("")
                    commentInput.setText("")
                    Snackbar.make(
                        findViewById(R.id.passengerRoot),
                        if (selectedFeedbackRecipientType == "Admin") "Feedback sent to System Admin (Default)." else "Feedback sent to driver!",
                        Snackbar.LENGTH_LONG
                    ).show()
                    loadFeedbackBoard()
                }
                .onFailure(::showError)
            btn.isEnabled = true
        }
    }

    private fun saveProfile() {
        val token = session?.accessToken ?: return signOut()
        val name = findViewById<TextInputEditText>(R.id.etPassengerName).text?.toString().orEmpty()
        val phone = findViewById<TextInputEditText>(R.id.etPassengerPhone).text?.toString().orEmpty()
        val email = findViewById<TextInputEditText>(R.id.etPassengerEmail).text?.toString().orEmpty()

        lifecycleScope.launch {
            repository.updateProfile(token, name, phone, email)
                .onSuccess {
                    Snackbar.make(
                        findViewById(R.id.passengerRoot),
                        R.string.profile_saved,
                        Snackbar.LENGTH_LONG
                    ).show()
                    loadProfile()
                }
                .onFailure(::showError)
        }
    }

    private fun changePassword() {
        val token = session?.accessToken ?: return signOut()
        val oldPass = findViewById<TextInputEditText>(R.id.etPassengerOldPassword).text?.toString().orEmpty()
        val newPass = findViewById<TextInputEditText>(R.id.etPassengerNewPassword).text?.toString().orEmpty()

        if (oldPass.isBlank() || newPass.isBlank()) {
            Snackbar.make(findViewById(R.id.passengerRoot), "Enter your current and new passwords.", Snackbar.LENGTH_LONG).show()
            return
        }

        lifecycleScope.launch {
            repository.changePassword(token, oldPass, newPass)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.passengerRoot), "Password changed successfully!", Snackbar.LENGTH_LONG).show()
                    findViewById<TextInputEditText>(R.id.etPassengerOldPassword).setText("")
                    findViewById<TextInputEditText>(R.id.etPassengerNewPassword).setText("")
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
            findViewById(R.id.passengerRoot),
            error.localizedMessage ?: getString(R.string.request_failed),
            Snackbar.LENGTH_LONG
        ).show()
    }

    private fun label(text: String, size: Int, bold: Boolean = false, color: Int = getColor(R.color.ink_muted)) =
        TextView(this).apply {
            this.text = text
            textSize = size.toFloat()
            setTextColor(color)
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

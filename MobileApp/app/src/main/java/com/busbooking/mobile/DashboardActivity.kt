package com.busbooking.mobile

import android.app.DatePickerDialog
import android.app.TimePickerDialog
import android.content.Intent
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.view.View
import android.widget.ArrayAdapter
import android.widget.LinearLayout
import android.widget.Spinner
import android.widget.TextView
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.lifecycle.lifecycleScope
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import com.busbooking.mobile.data.UserRepository
import com.busbooking.mobile.model.CreateDriverTripRequest
import com.busbooking.mobile.model.DriverAssignment
import com.busbooking.mobile.model.DriverWorkspaceResponse
import com.busbooking.mobile.model.PassengerRoute
import com.busbooking.mobile.model.PassengerTicket
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.SeatHold
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.dialog.MaterialAlertDialogBuilder
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout
import java.time.Instant
import java.time.LocalDateTime
import java.time.OffsetDateTime
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException
import java.util.Locale
import android.text.format.DateFormat
import kotlinx.coroutines.launch

class DashboardActivity : AppCompatActivity() {
    private val userRepository = UserRepository()
    private val handler = Handler(Looper.getMainLooper())
    private var driverAssignment: DriverAssignment? = null
    private var selectedDeparture: LocalDateTime? = null
    private var selectedArrival: LocalDateTime? = null
    private var passengerRoutes: List<PassengerRoute> = emptyList()
    private var activeSeatHold: SeatHold? = null
    private var showingTickets = false
    private var roleName: String = ""
    private val dateTimeFormatter =
        DateTimeFormatter.ofPattern("EEE, dd MMM yyyy 'at' HH:mm", Locale.getDefault())
    private val driverRefreshTask = object : Runnable {
        override fun run() {
            if (roleName.equals("driver", ignoreCase = true)) {
                loadDriverWorkspace()
                handler.postDelayed(this, DRIVER_REFRESH_INTERVAL_MS)
            }
        }
    }
    private val holdCountdownTask = object : Runnable {
        override fun run() {
            val hold = activeSeatHold ?: return
            val remainingMillis = try {
                Instant.parse(hold.expiresAt).toEpochMilli() - System.currentTimeMillis()
            } catch (_: DateTimeParseException) {
                activeSeatHold = null
                findViewById<View>(R.id.passengerHoldCard).visibility = View.GONE
                showMessage(getString(R.string.passenger_hold_expired))
                loadPassengerTrips()
                return
            }

            if (remainingMillis <= 0) {
                activeSeatHold = null
                findViewById<View>(R.id.passengerHoldCard).visibility = View.GONE
                showMessage(getString(R.string.passenger_hold_expired))
                loadPassengerTrips()
                return
            }

            val totalSeconds = remainingMillis / 1000
            findViewById<TextView>(R.id.tvPassengerHoldCountdown).text =
                getString(
                    R.string.passenger_hold_countdown,
                    totalSeconds / 60,
                    totalSeconds % 60
                )
            handler.postDelayed(this, 1000)
        }
    }
    private val profileLauncher =
        registerForActivityResult(ActivityResultContracts.StartActivityForResult()) {
            if (it.resultCode == RESULT_OK) {
                refreshWelcomeName()
            }
        }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_dashboard)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.dashboardRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        val fullName = intent.getStringExtra(EXTRA_FULL_NAME).orEmpty()
        roleName = intent.getStringExtra(EXTRA_ROLE_NAME).orEmpty()
        val roleCopy = when (roleName.lowercase()) {
            "passenger" -> R.string.passenger_dashboard_message
            "driver" -> R.string.driver_dashboard_message
            "admin" -> R.string.admin_dashboard_message
            else -> R.string.default_dashboard_message
        }

        findViewById<TextView>(R.id.tvDashboardWelcome).text =
            getString(R.string.dashboard_welcome, fullName)
        findViewById<TextView>(R.id.tvDashboardRole).text =
            getString(R.string.dashboard_role, roleName.replaceFirstChar { it.uppercase() })
        findViewById<TextView>(R.id.tvDashboardMessage).setText(roleCopy)

        if (roleName.equals("driver", ignoreCase = true)) {
            findViewById<View>(R.id.dashboardIntroCard).visibility = View.GONE
            findViewById<View>(R.id.driverWorkspace).visibility = View.VISIBLE
            setupDriverWorkspace()
        } else if (roleName.equals("passenger", ignoreCase = true)) {
            findViewById<View>(R.id.dashboardIntroCard).visibility = View.GONE
            findViewById<View>(R.id.passengerWorkspace).visibility = View.VISIBLE
            setupPassengerWorkspace()
        }

        findViewById<MaterialButton>(R.id.btnOpenProfile).setOnClickListener {
            val userId = intent.getStringExtra(EXTRA_USER_ID)
            if (userId.isNullOrBlank()) {
                showMessage(getString(R.string.profile_load_error))
            } else {
                profileLauncher.launch(Intent(this, ProfileActivity::class.java).apply {
                    putExtra(EXTRA_USER_ID, userId)
                    putExtra(EXTRA_ROLE_NAME, roleName)
                })
            }
        }
        findViewById<MaterialButton>(R.id.btnLogout).setOnClickListener {
            finish()
        }
    }

    override fun onResume() {
        super.onResume()
        if (roleName.equals("driver", ignoreCase = true)) {
            handler.removeCallbacks(driverRefreshTask)
            handler.postDelayed(driverRefreshTask, DRIVER_REFRESH_INTERVAL_MS)
        }
        if (activeSeatHold != null) {
            handler.removeCallbacks(holdCountdownTask)
            handler.post(holdCountdownTask)
        }
    }

    override fun onPause() {
        handler.removeCallbacks(driverRefreshTask)
        handler.removeCallbacks(holdCountdownTask)
        super.onPause()
    }

    private fun setupDriverWorkspace() {
        configureDateTimePicker(R.id.etDriverDeparture, true)
        configureDateTimePicker(R.id.etDriverArrival, false)
        findViewById<MaterialButton>(R.id.btnRefreshDriverWorkspace).setOnClickListener {
            loadDriverWorkspace()
        }
        findViewById<MaterialButton>(R.id.btnCreateDriverTrip).setOnClickListener {
            createDriverTrip()
        }
        loadDriverWorkspace()
    }

    private fun setupPassengerWorkspace() {
        findViewById<MaterialButton>(R.id.btnPassengerSearch).setOnClickListener {
            showingTickets = false
            findViewById<TextView>(R.id.tvPassengerListTitle).setText(R.string.passenger_trips_title)
            loadPassengerTrips()
        }
        findViewById<MaterialButton>(R.id.btnPassengerTickets).setOnClickListener {
            showingTickets = true
            loadPassengerTickets()
        }
        loadPassengerRoutes()
    }

    private fun loadPassengerRoutes() {
        val passengerId = intent.getStringExtra(EXTRA_USER_ID)
        if (passengerId.isNullOrBlank()) {
            showMessage(getString(R.string.passenger_workspace_error))
            return
        }

        lifecycleScope.launch {
            userRepository.getPassengerRoutes(passengerId)
                .onSuccess { routes ->
                    passengerRoutes = routes
                    val labels = listOf(getString(R.string.passenger_all_routes)) +
                        routes.map { "${it.origin} to ${it.destination}" }
                    val adapter = ArrayAdapter(
                        this@DashboardActivity,
                        android.R.layout.simple_spinner_item,
                        labels
                    ).apply {
                        setDropDownViewResource(android.R.layout.simple_spinner_dropdown_item)
                    }
                    findViewById<Spinner>(R.id.spPassengerRoute).adapter = adapter
                    loadPassengerTrips()
                }
                .onFailure {
                    findViewById<TextView>(R.id.tvPassengerStatus).text =
                        it.localizedMessage ?: getString(R.string.passenger_workspace_error)
                }
        }
    }

    private fun loadPassengerTrips() {
        val passengerId = intent.getStringExtra(EXTRA_USER_ID)
        if (passengerId.isNullOrBlank()) {
            showMessage(getString(R.string.passenger_workspace_error))
            return
        }

        val selectedPosition = findViewById<Spinner>(R.id.spPassengerRoute).selectedItemPosition
        val routeId = if (selectedPosition > 0) {
            passengerRoutes.getOrNull(selectedPosition - 1)?.routeId
        } else {
            null
        }
        findViewById<TextView>(R.id.tvPassengerStatus).text = ""
        lifecycleScope.launch {
            userRepository.searchPassengerTrips(passengerId, routeId)
                .onSuccess(::renderPassengerTrips)
                .onFailure {
                    findViewById<TextView>(R.id.tvPassengerStatus).text =
                        it.localizedMessage ?: getString(R.string.passenger_workspace_error)
                }
        }
    }

    private fun renderPassengerTrips(trips: List<PassengerTrip>) {
        val container = findViewById<LinearLayout>(R.id.passengerTripsContainer)
        container.removeAllViews()
        if (trips.isEmpty()) {
            container.addView(makeInfoText(getString(R.string.passenger_no_trips)))
            return
        }

        trips.forEach { trip ->
            val card = makeCard()
            val content = makeCardContent()
            content.addView(makeInfoText(getString(
                R.string.passenger_trip_details,
                trip.origin,
                trip.destination,
                formatDateTime(trip.departureTime),
                formatDateTime(trip.expectedArrival),
                trip.busLevel,
                trip.seatsAvailable,
                trip.driverName,
                trip.pricePerSeat
            ), emphasized = true))
            content.addView(MaterialButton(this).apply {
                text = getString(R.string.passenger_book_seats)
                isAllCaps = false
                isEnabled = activeSeatHold == null
                setOnClickListener { createPassengerSeatHold(trip) }
            })
            card.addView(content)
            container.addView(card)
        }
    }

    private fun createPassengerSeatHold(trip: PassengerTrip) {
        if (activeSeatHold != null) {
            showMessage(getString(R.string.passenger_existing_hold))
            return
        }

        val seatCount = findViewById<TextInputEditText>(R.id.etPassengerSeatCount)
            .text?.toString()?.toIntOrNull()
        if (seatCount == null || seatCount !in 1..8) {
            showMessage(getString(R.string.passenger_seat_count_invalid))
            return
        }

        val passengerId = intent.getStringExtra(EXTRA_USER_ID) ?: return
        lifecycleScope.launch {
            userRepository.createSeatHold(passengerId, trip.tripId, seatCount)
                .onSuccess { hold ->
                    activeSeatHold = hold
                    showActiveSeatHold(hold)
                    loadPassengerTrips()
                }
                .onFailure { showMessage(it.localizedMessage ?: getString(R.string.passenger_workspace_error)) }
        }
    }

    private fun showActiveSeatHold(hold: SeatHold) {
        findViewById<View>(R.id.passengerHoldCard).visibility = View.VISIBLE
        findViewById<TextView>(R.id.tvPassengerHoldDetails).text = getString(
            R.string.passenger_hold_details,
            hold.bookingReference,
            hold.seatNumbers,
            hold.seatCount,
            hold.pricePerSeat,
            hold.totalAmount
        )
        findViewById<MaterialButton>(R.id.btnPassengerPay).apply {
            text = getString(R.string.passenger_pay_button, hold.totalAmount)
            setOnClickListener { confirmSimulatedPayment(hold) }
        }
        handler.removeCallbacks(holdCountdownTask)
        handler.post(holdCountdownTask)
    }

    private fun confirmSimulatedPayment(hold: SeatHold) {
        MaterialAlertDialogBuilder(this)
            .setTitle(R.string.passenger_payment_title)
            .setMessage(getString(R.string.passenger_payment_confirmation, hold.totalAmount))
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton(R.string.passenger_simulate_payment) { _, _ ->
                completeSimulatedPayment(hold)
            }
            .show()
    }

    private fun completeSimulatedPayment(hold: SeatHold) {
        val passengerId = intent.getStringExtra(EXTRA_USER_ID) ?: return
        val payButton = findViewById<MaterialButton>(R.id.btnPassengerPay)
        payButton.isEnabled = false
        lifecycleScope.launch {
            userRepository.payForBooking(passengerId, hold.bookingId)
                .onSuccess { payment ->
                    activeSeatHold = null
                    handler.removeCallbacks(holdCountdownTask)
                    findViewById<View>(R.id.passengerHoldCard).visibility = View.GONE
                    val issuedTickets = payment.tickets.joinToString("\n\n") { ticket ->
                        getString(
                            R.string.passenger_ticket_details,
                            ticket.ticketNumber,
                            ticket.bookingReference,
                            ticket.origin,
                            ticket.destination,
                            formatDateTime(ticket.departureTime),
                            ticket.seatNumber,
                            ticket.price,
                            ticket.qrCodeToken
                        )
                    }
                    MaterialAlertDialogBuilder(this@DashboardActivity)
                        .setTitle(R.string.passenger_payment_complete)
                        .setMessage(
                            getString(
                                R.string.passenger_payment_success,
                                payment.tickets.size,
                                payment.bookingReference
                            ) + "\n\n" + issuedTickets
                        )
                        .setPositiveButton(android.R.string.ok, null)
                        .show()
                    loadPassengerTrips()
                    if (showingTickets) loadPassengerTickets()
                }
                .onFailure {
                    showMessage(it.localizedMessage ?: getString(R.string.passenger_workspace_error))
                    payButton.isEnabled = activeSeatHold != null
                }
        }
    }

    private fun loadPassengerTickets() {
        val passengerId = intent.getStringExtra(EXTRA_USER_ID)
        if (passengerId.isNullOrBlank()) {
            showMessage(getString(R.string.passenger_workspace_error))
            return
        }

        findViewById<TextView>(R.id.tvPassengerListTitle).setText(R.string.passenger_tickets_title)
        lifecycleScope.launch {
            userRepository.getPassengerTickets(passengerId)
                .onSuccess(::renderPassengerTickets)
                .onFailure {
                    findViewById<TextView>(R.id.tvPassengerStatus).text =
                        it.localizedMessage ?: getString(R.string.passenger_workspace_error)
                }
        }
    }

    private fun renderPassengerTickets(tickets: List<PassengerTicket>) {
        val container = findViewById<LinearLayout>(R.id.passengerTripsContainer)
        container.removeAllViews()
        if (tickets.isEmpty()) {
            container.addView(makeInfoText(getString(R.string.passenger_no_tickets)))
            return
        }

        tickets.forEach { ticket ->
            val card = makeCard()
            val content = makeCardContent()
            content.addView(makeInfoText(getString(
                R.string.passenger_ticket_details,
                ticket.ticketNumber,
                ticket.bookingReference,
                ticket.origin,
                ticket.destination,
                formatDateTime(ticket.departureTime),
                ticket.seatNumber,
                ticket.price,
                ticket.qrCodeToken
            ), emphasized = true))
            card.addView(content)
            container.addView(card)
        }
    }

    private fun makeCard(): MaterialCardView = MaterialCardView(this).apply {
        radius = resources.getDimension(R.dimen.driver_card_radius)
        cardElevation = resources.getDimension(R.dimen.driver_card_elevation)
        setCardBackgroundColor(getColor(R.color.card_surface))
        strokeColor = getColor(R.color.card_border)
        strokeWidth = resources.getDimensionPixelSize(R.dimen.driver_card_stroke)
        layoutParams = LinearLayout.LayoutParams(
            LinearLayout.LayoutParams.MATCH_PARENT,
            LinearLayout.LayoutParams.WRAP_CONTENT
        ).apply {
            bottomMargin = resources.getDimensionPixelSize(R.dimen.driver_card_spacing)
        }
    }

    private fun makeCardContent() = LinearLayout(this).apply {
        orientation = LinearLayout.VERTICAL
        setPadding(
            resources.getDimensionPixelSize(R.dimen.driver_card_padding),
            resources.getDimensionPixelSize(R.dimen.driver_card_padding),
            resources.getDimensionPixelSize(R.dimen.driver_card_padding),
            resources.getDimensionPixelSize(R.dimen.driver_card_padding)
        )
    }

    private fun makeInfoText(textValue: String, emphasized: Boolean = false) = TextView(this).apply {
        text = textValue
        setTextColor(getColor(if (emphasized) R.color.ink else R.color.ink_muted))
        textSize = if (emphasized) 14f else 13f
        if (emphasized) setLineSpacing(4f, 1f)
        setPadding(0, 8, 0, 8)
    }

    private fun loadDriverWorkspace() {
        val userId = intent.getStringExtra(EXTRA_USER_ID)
        if (userId.isNullOrBlank()) {
            showMessage(getString(R.string.driver_workspace_error))
            return
        }

        val refreshButton = findViewById<MaterialButton>(R.id.btnRefreshDriverWorkspace)
        refreshButton.isEnabled = false
        lifecycleScope.launch {
            userRepository.getDriverWorkspace(userId)
                .onSuccess(::renderDriverWorkspace)
                .onFailure { showMessage(it.localizedMessage ?: getString(R.string.driver_workspace_error)) }
            refreshButton.isEnabled = true
        }
    }

    private fun renderDriverWorkspace(workspace: DriverWorkspaceResponse) {
        val assignmentView = findViewById<TextView>(R.id.tvDriverAssignment)
        val tripForm = findViewById<View>(R.id.driverTripForm)
        val assignment = workspace.assignment
        driverAssignment = assignment
        if (assignment == null) {
            assignmentView.setText(R.string.driver_assignment_missing)
            tripForm.visibility = View.GONE
        } else {
            val busLabel = assignment.busName?.takeIf(String::isNotBlank)
                ?: assignment.busPlateNumber
            assignmentView.text = getString(
                R.string.driver_assignment_details,
                assignment.driverName,
                assignment.phoneNumber,
                busLabel,
                assignment.busPlateNumber,
                assignment.licenseNumber,
                assignment.licenseExpiry ?: getString(R.string.unknown_value),
                assignment.busLevel,
                assignment.seatCapacity,
                assignment.origin,
                assignment.destination,
                assignment.pricePerSeat
            )
            tripForm.visibility = View.VISIBLE
        }

        val tripsContainer = findViewById<LinearLayout>(R.id.driverTripsContainer)
        tripsContainer.removeAllViews()
        if (workspace.trips.isEmpty()) {
            tripsContainer.addView(TextView(this).apply {
                text = getString(R.string.driver_no_trips)
                setTextColor(getColor(R.color.ink_muted))
                textSize = 14f
                setPadding(0, 10, 0, 10)
            })
            return
        }

        workspace.trips.forEach { trip ->
            val card = MaterialCardView(this).apply {
                radius = resources.getDimension(R.dimen.driver_card_radius)
                cardElevation = resources.getDimension(R.dimen.driver_card_elevation)
                setCardBackgroundColor(getColor(R.color.card_surface))
                strokeColor = getColor(R.color.card_border)
                strokeWidth = resources.getDimensionPixelSize(R.dimen.driver_card_stroke)
                val params = LinearLayout.LayoutParams(
                    LinearLayout.LayoutParams.MATCH_PARENT,
                    LinearLayout.LayoutParams.WRAP_CONTENT
                )
                params.bottomMargin = resources.getDimensionPixelSize(R.dimen.driver_card_spacing)
                layoutParams = params
            }
            val content = LinearLayout(this).apply {
                orientation = LinearLayout.VERTICAL
                setPadding(
                    resources.getDimensionPixelSize(R.dimen.driver_card_padding),
                    resources.getDimensionPixelSize(R.dimen.driver_card_padding),
                    resources.getDimensionPixelSize(R.dimen.driver_card_padding),
                    resources.getDimensionPixelSize(R.dimen.driver_card_padding)
                )
            }
            content.addView(TextView(this).apply {
                text = getString(
                    R.string.driver_trip_details,
                    trip.tripId,
                    trip.tripStatus,
                    trip.departureTime,
                    trip.expectedArrival,
                    trip.seatsRemaining,
                    trip.seatCapacity,
                    trip.ticketsSold
                )
                setTextColor(getColor(R.color.ink))
                textSize = 14f
            })
            if (trip.passengers.isEmpty()) {
                content.addView(TextView(this).apply {
                    text = getString(R.string.driver_no_passengers)
                    setTextColor(getColor(R.color.ink_muted))
                    textSize = 13f
                    setPadding(0, 10, 0, 0)
                })
            } else {
                trip.passengers.forEach { passenger ->
                    content.addView(TextView(this).apply {
                        text = getString(
                            R.string.driver_passenger_details,
                            passenger.fullName,
                            passenger.phoneNumber,
                            passenger.ticketCount,
                            passenger.seatNumbers
                        )
                        setTextColor(getColor(R.color.ink_muted))
                        textSize = 13f
                        setPadding(0, 10, 0, 0)
                    })
                }
            }
            if (trip.seatsRemaining == 0 && trip.ticketsSold > 0) {
                content.addView(MaterialButton(this).apply {
                    text = getString(R.string.driver_archive_trip)
                    isAllCaps = false
                    setOnClickListener { confirmArchiveTrip(trip.tripId) }
                })
            }
            card.addView(content)
            tripsContainer.addView(card)
        }
    }

    private fun createDriverTrip() {
        val departureLayout = findViewById<TextInputLayout>(R.id.tilDriverDeparture)
        val arrivalLayout = findViewById<TextInputLayout>(R.id.tilDriverArrival)
        val departure = selectedDeparture
        val arrival = selectedArrival
        if (departure == null || arrival == null ||
            departure <= LocalDateTime.now() || arrival <= departure
        ) {
            val message = getString(R.string.driver_trip_time_invalid)
            departureLayout.error = if (departure == null || departure <= LocalDateTime.now()) message else null
            arrivalLayout.error = if (arrival == null || departure == null || arrival <= departure) message else null
            return
        }
        departureLayout.error = null
        arrivalLayout.error = null

        val assignment = driverAssignment
        if (assignment == null) {
            showMessage(getString(R.string.driver_assignment_missing))
            return
        }

        val busLabel = assignment.busName?.takeIf(String::isNotBlank)
            ?: assignment.busPlateNumber
        val confirmation = getString(
            R.string.driver_trip_confirmation,
            assignment.origin,
            assignment.destination,
            busLabel,
            assignment.busPlateNumber,
            assignment.seatCapacity,
            assignment.pricePerSeat,
            departure.format(dateTimeFormatter),
            arrival.format(dateTimeFormatter)
        )
        MaterialAlertDialogBuilder(this)
            .setTitle(R.string.driver_create_trip)
            .setMessage(confirmation)
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton(R.string.driver_confirm_trip) { _, _ ->
                submitDriverTrip(departure, arrival)
            }
            .show()
    }

    private fun configureDateTimePicker(viewId: Int, isDeparture: Boolean) {
        val input = findViewById<TextInputEditText>(viewId)
        input.isFocusable = false
        input.isFocusableInTouchMode = false
        input.showSoftInputOnFocus = false
        input.setOnClickListener {
            val initial = when {
                isDeparture -> selectedDeparture ?: LocalDateTime.now().plusHours(1)
                else -> selectedArrival ?: selectedDeparture?.plusHours(4)
                    ?: LocalDateTime.now().plusHours(5)
            }
            DatePickerDialog(
                this,
                { _, year, month, day ->
                    TimePickerDialog(
                        this,
                        { _, hour, minute ->
                            val selected = LocalDateTime.of(year, month + 1, day, hour, minute)
                            if (isDeparture) {
                                selectedDeparture = selected
                                findViewById<TextInputEditText>(R.id.etDriverDeparture)
                                    .setText(selected.format(dateTimeFormatter))
                            } else {
                                selectedArrival = selected
                                findViewById<TextInputEditText>(R.id.etDriverArrival)
                                    .setText(selected.format(dateTimeFormatter))
                            }
                            findViewById<TextInputLayout>(
                                if (isDeparture) R.id.tilDriverDeparture else R.id.tilDriverArrival
                            ).error = null
                        },
                        initial.hour,
                        initial.minute,
                        DateFormat.is24HourFormat(this)
                    ).show()
                },
                initial.year,
                initial.monthValue - 1,
                initial.dayOfMonth
            ).show()
        }
    }

    private fun submitDriverTrip(departure: LocalDateTime, arrival: LocalDateTime) {
        val userId = intent.getStringExtra(EXTRA_USER_ID)
        if (userId.isNullOrBlank()) {
            showMessage(getString(R.string.driver_workspace_error))
            return
        }

        val createButton = findViewById<MaterialButton>(R.id.btnCreateDriverTrip)
        createButton.isEnabled = false
        lifecycleScope.launch {
            userRepository.createDriverTrip(
                userId,
                CreateDriverTripRequest(
                    departure.atZone(ZoneId.systemDefault()).toOffsetDateTime().toString(),
                    arrival.atZone(ZoneId.systemDefault()).toOffsetDateTime().toString()
                )
            ).onSuccess {
                selectedDeparture = null
                selectedArrival = null
                findViewById<TextInputEditText>(R.id.etDriverDeparture).text?.clear()
                findViewById<TextInputEditText>(R.id.etDriverArrival).text?.clear()
                showMessage(getString(R.string.driver_trip_created))
                loadDriverWorkspace()
            }.onFailure {
                showMessage(it.localizedMessage ?: getString(R.string.driver_workspace_error))
            }
            createButton.isEnabled = true
        }
    }

    private fun confirmArchiveTrip(tripId: Long) {
        MaterialAlertDialogBuilder(this)
            .setMessage(R.string.driver_archive_confirmation)
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton(R.string.driver_archive_confirm) { _, _ -> archiveTrip(tripId) }
            .show()
    }

    private fun archiveTrip(tripId: Long) {
        val userId = intent.getStringExtra(EXTRA_USER_ID) ?: return
        lifecycleScope.launch {
            userRepository.archiveDriverTrip(userId, tripId)
                .onSuccess {
                    showMessage(getString(R.string.driver_trip_archived))
                    loadDriverWorkspace()
                }
                .onFailure { showMessage(it.localizedMessage ?: getString(R.string.driver_workspace_error)) }
        }
    }

    private fun formatDateTime(value: String): String {
        val localDateTime = try {
            OffsetDateTime.parse(value)
                .atZoneSameInstant(ZoneId.systemDefault())
                .toLocalDateTime()
        } catch (_: DateTimeParseException) {
            try {
                LocalDateTime.parse(value)
            } catch (_: DateTimeParseException) {
                return value
            }
        }
        return localDateTime.format(dateTimeFormatter)
    }

    private fun refreshWelcomeName() {
        val userId = intent.getStringExtra(EXTRA_USER_ID) ?: return
        lifecycleScope.launch {
            userRepository.getProfile(userId).onSuccess { profile ->
                findViewById<TextView>(R.id.tvDashboardWelcome).text =
                    getString(R.string.dashboard_welcome, profile.fullName)
            }
        }
    }

    private fun showMessage(message: String) {
        Snackbar.make(findViewById(R.id.dashboardRoot), message, Snackbar.LENGTH_LONG).show()
    }

    companion object {
        const val EXTRA_USER_ID = "com.busbooking.mobile.extra.USER_ID"
        const val EXTRA_FULL_NAME = "com.busbooking.mobile.extra.FULL_NAME"
        const val EXTRA_ROLE_NAME = "com.busbooking.mobile.extra.ROLE_NAME"
        private const val DRIVER_REFRESH_INTERVAL_MS = 30_000L
    }
}

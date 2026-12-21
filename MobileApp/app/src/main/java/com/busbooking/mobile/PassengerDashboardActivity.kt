package com.busbooking.mobile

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
import android.widget.ScrollView
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.busbooking.mobile.model.BatchReservationResponse
import com.busbooking.mobile.model.PassengerTicketResponse
import com.busbooking.mobile.model.PassengerTrip
import com.google.android.material.bottomnavigation.BottomNavigationView
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import java.text.ParsePosition
import java.text.SimpleDateFormat
import java.util.Locale
import kotlinx.coroutines.launch

class PassengerDashboardActivity : AppCompatActivity() {
    private val repository = BookingRepository()
    private val session get() = AuthSessionStore.session

    private var allTrips: List<PassengerTrip> = emptyList()
    private var selectedRouteFilter: String = "All Routes"

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_passenger_dashboard)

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
        findViewById<MaterialButton>(R.id.btnPassengerLogout).setOnClickListener { signOut() }
        findViewById<MaterialButton>(R.id.btnSavePassengerProfile).setOnClickListener { saveProfile() }
        findViewById<MaterialButton>(R.id.btnChangePassengerPassword).setOnClickListener { changePassword() }

        findViewById<TextView>(R.id.tvPassengerGreeting).text = "Hello, ${session?.fullName.orEmpty()}"

        setupRouteFilter()
        loadProfile()
        loadTrips()
        loadTickets()
    }

    private fun setupBottomNavigation() {
        val bottomNav = findViewById<BottomNavigationView>(R.id.bottomNavPassenger)
        val bookTab = findViewById<View>(R.id.scrollPassengerBookTab)
        val ticketsTab = findViewById<View>(R.id.scrollPassengerTicketsTab)
        val profileTab = findViewById<View>(R.id.scrollPassengerProfileTab)
        val headerTitle = findViewById<TextView>(R.id.tvPassengerHeaderTitle)

        bottomNav.setOnItemSelectedListener { item ->
            when (item.itemId) {
                R.id.nav_passenger_trips -> {
                    bookTab.visibility = View.VISIBLE
                    ticketsTab.visibility = View.GONE
                    profileTab.visibility = View.GONE
                    headerTitle.text = "Book Trips"
                    loadTrips()
                    true
                }
                R.id.nav_passenger_tickets -> {
                    bookTab.visibility = View.GONE
                    ticketsTab.visibility = View.VISIBLE
                    profileTab.visibility = View.GONE
                    headerTitle.text = "My Tickets"
                    loadTickets()
                    true
                }
                R.id.nav_passenger_profile -> {
                    bookTab.visibility = View.GONE
                    ticketsTab.visibility = View.GONE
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
        val filterOptions = arrayOf(
            "All Routes",
            "Debre Berhan to Addis Ababa",
            "Debre Berhan to Dessie",
            "Debre Berhan to Hawassa"
        )
        val adapter = ArrayAdapter(this, android.R.layout.simple_dropdown_item_1line, filterOptions)
        val autoComplete = findViewById<AutoCompleteTextView>(R.id.actvRouteFilter)
        autoComplete.setAdapter(adapter)
        autoComplete.setOnItemClickListener { _, _, position, _ ->
            selectedRouteFilter = filterOptions[position]
            applyTripFilter()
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
        val filtered = if (selectedRouteFilter == "All Routes") {
            allTrips
        } else {
            val destinationTarget = selectedRouteFilter.substringAfter("Debre Berhan to ").trim()
            allTrips.filter { it.destination.equals(destinationTarget, ignoreCase = true) }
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
            text = "Your seats are held for 1 minute while you complete payment. If not paid within 1 minute, the hold expires and seats are released to other passengers."
            textSize = 13f
            setTextColor(getColor(R.color.ink_muted))
        }

        layout.addView(tvDetails)
        layout.addView(tvTimer)
        layout.addView(tvNote)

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
            .setTitle("Complete Payment (1-Min Hold)")
            .setView(layout)
            .setCancelable(false)
            .setNegativeButton("Cancel Hold") { _, _ ->
                if (!isCompleted) {
                    isCompleted = true
                    countDownTimer.cancel()
                    submitMultiSimulatedPayment(resIds, succeeded = false)
                }
            }
            .setPositiveButton("Pay Now (Simulate)") { _, _ ->
                if (!isCompleted) {
                    isCompleted = true
                    countDownTimer.cancel()
                    submitMultiSimulatedPayment(resIds, succeeded = true)
                }
            }
            .create()

        dialog.show()
        countDownTimer.start()
    }

    private fun submitMultiSimulatedPayment(reservationIds: List<String>, succeeded: Boolean) {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.passengerProgress)
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            repository.simulatePaymentBatch(token, reservationIds, succeeded)
                .onSuccess { batchRes ->
                    if (succeeded && batchRes.reservations.isNotEmpty()) {
                        val ticketNums = batchRes.reservations.mapNotNull { it.ticketNumber }
                        val seatNums = batchRes.reservations.map { it.seatNumber }.joinToString(", ")
                        AlertDialog.Builder(this@PassengerDashboardActivity)
                            .setTitle("Booking & Payment Confirmed!")
                            .setMessage(
                                "Tickets Issued Successfully!\n\n" +
                                    "Ticket Numbers: ${ticketNums.joinToString(", ")}\n" +
                                    "Seat Numbers: $seatNums (${batchRes.reservations.size} seats)\n" +
                                    "Bus Plate Number: ${batchRes.plateNumber ?: "ET-B-10001"}\n" +
                                    "Total Amount Paid: ETB ${formatFare(batchRes.totalAmount)}"
                            )
                            .setPositiveButton("View in My Tickets") { d, _ ->
                                d.dismiss()
                                findViewById<BottomNavigationView>(R.id.bottomNavPassenger).selectedItemId = R.id.nav_passenger_tickets
                            }
                            .show()
                    } else {
                        Snackbar.make(
                            findViewById(R.id.passengerRoot),
                            "Payment was cancelled; seats released.",
                            Snackbar.LENGTH_LONG
                        ).show()
                    }
                    loadTrips()
                    loadTickets()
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
        content.addView(label("Seat Number: ${ticket.seatNumber} · Quantity: ${ticket.seatsBought} seat", 14, false, getColor(R.color.ink_muted)))
        content.addView(label("Total Paid: ETB ${formatFare(ticket.totalAmount)}", 15, true, getColor(R.color.brand_teal)))
        content.addView(label("Departure: ${formatDeparture(ticket.departureTime)}", 13, false, getColor(R.color.ink_muted)))

        val deleteButton = MaterialButton(this).apply {
            text = "Delete / Cancel Ticket"
            isAllCaps = false
            textSize = 14f
            backgroundTintList = ColorStateList.valueOf(getColor(R.color.danger_red))
            setOnClickListener { confirmDeleteTicket(ticket) }
        }
        content.addView(deleteButton)
        card.addView(content)
        return card
    }

    private fun confirmDeleteTicket(ticket: PassengerTicketResponse) {
        AlertDialog.Builder(this)
            .setTitle("Delete / Cancel Ticket")
            .setMessage("Are you sure you want to cancel ticket '${ticket.ticketNumber}'? Your seat (Seat ${ticket.seatNumber}) will be released back to available status.")
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton("Delete Ticket") { _, _ -> deleteTicket(ticket.ticketId) }
            .show()
    }

    private fun deleteTicket(ticketId: String) {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.deletePassengerTicket(token, ticketId)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.passengerRoot), "Ticket deleted and seat released back to available!", Snackbar.LENGTH_LONG)
                        .show()
                    loadTickets()
                    loadTrips()
                }
                .onFailure(::showError)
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
        AuthSessionStore.clear()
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
        val parser = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ssXXX", Locale.US)
        val date = parser.parse(value, ParsePosition(0)) ?: return value
        return SimpleDateFormat("EEE, MMM d 'at' h:mm a", Locale.getDefault()).format(date)
    }

    private fun formatFare(value: Double) = String.format(Locale.US, "%.2f", value)

    private fun dp(value: Int) = (value * resources.displayMetrics.density).toInt()
}

package com.busbooking.mobile

import android.app.AlertDialog
import android.content.Intent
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
import com.busbooking.mobile.model.PassengerTicketResponse
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.ReservationResponse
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
        content.addView(label("${trip.origin} to ${trip.destination}", 18, true))
        content.addView(label(
            "${trip.busName} · ${trip.busLevel} · ${trip.seatCapacity} total seats",
            14
        ))
        content.addView(label("Departure: ${formatDeparture(trip.departureTime)}", 13))
        content.addView(label("Expected Arrival: ${formatDeparture(trip.expectedArrival)}", 13))
        content.addView(label(
            "Fare per seat: ETB ${formatFare(trip.fare)}",
            15,
            true
        ))
        content.addView(label(
            "Available Seats: ${trip.seatsAvailable} of ${trip.seatCapacity}",
            15,
            true
        ))
        content.addView(label(
            "Driver: ${trip.driverName}\nPhone: ${trip.driverPhone}",
            13
        ))
        val bookButton = MaterialButton(this).apply {
            text = getString(R.string.select_seat)
            isAllCaps = false
            isEnabled = trip.seatsAvailable > 0
            setOnClickListener { showSeatPicker(trip) }
        }
        content.addView(bookButton)
        card.addView(content)
        return card
    }

    private fun showSeatPicker(trip: PassengerTrip) {
        val grid = GridLayout(this).apply { columnCount = 5 }
        for (seatNumber in 1..trip.seatCapacity) {
            val occupied = seatNumber in trip.occupiedSeats
            val seat = MaterialButton(this).apply {
                text = seatNumber.toString()
                contentDescription = getString(
                    if (occupied) R.string.seat_unavailable_accessibility
                    else R.string.seat_available_accessibility,
                    seatNumber
                )
                isEnabled = !occupied
                minimumWidth = dp(48)
                minimumHeight = dp(48)
            }
            val params = GridLayout.LayoutParams().apply {
                width = dp(50)
                height = dp(50)
                setMargins(dp(3), dp(3), dp(3), dp(3))
            }
            grid.addView(seat, params)
        }

        val scrollView = ScrollView(this).apply {
            addView(grid)
            layoutParams = ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                dp(400)
            )
        }
        val dialog = AlertDialog.Builder(this)
            .setTitle(R.string.seat_map_title)
            .setView(scrollView)
            .setNegativeButton(android.R.string.cancel, null)
            .create()
        for (index in 0 until grid.childCount) {
            grid.getChildAt(index).setOnClickListener { view ->
                val seatNumber = (view as MaterialButton).text.toString().toInt()
                dialog.dismiss()
                reserveSeat(trip, seatNumber)
            }
        }
        dialog.show()
    }

    private fun reserveSeat(trip: PassengerTrip, seatNumber: Int) {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.reserveSeat(token, trip.tripId, seatNumber)
                .onSuccess { reservation ->
                    loadTrips()
                    showPaymentTimerDialog(trip, reservation)
                }
                .onFailure { error ->
                    showError(error)
                    loadTrips()
                }
        }
    }

    private fun showPaymentTimerDialog(trip: PassengerTrip, reservation: ReservationResponse) {
        val layout = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(20), dp(16), dp(20), dp(16))
        }

        val tvDetails = TextView(this).apply {
            text = "Trip: ${trip.origin} to ${trip.destination}\n" +
                "Bus Plate Number: ${reservation.plateNumber ?: "N/A"}\n" +
                "Seat Number: ${reservation.seatNumber}\n" +
                "Total Price: ETB ${formatFare(reservation.totalAmount)}"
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
            text = "Your seat is held for 1 minute while you complete payment. If not paid within 1 minute, the hold expires and the seat is released to other passengers."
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
                        "1 minute payment window expired. Held seat released.",
                        Snackbar.LENGTH_LONG
                    ).show()
                    loadTrips()
                }
            }
        }

        dialog = AlertDialog.Builder(this)
            .setTitle("Complete Payment (1-Min Hold)")
            .setView(layout)
            .setCancelable(false)
            .setNegativeButton("Cancel Hold") { _, _ ->
                if (!isCompleted) {
                    isCompleted = true
                    countDownTimer.cancel()
                    submitSimulatedPayment(reservation, succeeded = false)
                }
            }
            .setPositiveButton("Pay Now (Simulate)") { _, _ ->
                if (!isCompleted) {
                    isCompleted = true
                    countDownTimer.cancel()
                    submitSimulatedPayment(reservation, succeeded = true)
                }
            }
            .create()

        dialog.show()
        countDownTimer.start()
    }

    private fun submitSimulatedPayment(reservation: ReservationResponse, succeeded: Boolean) {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.simulatePayment(token, reservation.reservationId, succeeded)
                .onSuccess { result ->
                    if (result.status == "Paid") {
                        AlertDialog.Builder(this@PassengerDashboardActivity)
                            .setTitle("Booking & Ticket Confirmed!")
                            .setMessage(
                                "Unique Ticket ID: ${result.ticketNumber}\n" +
                                    "Bus Plate Number: ${result.plateNumber ?: "ET-B-10001"}\n" +
                                    "Seat Number: ${result.seatNumber}\n" +
                                    "Seats Bought: 1 seat\n" +
                                    "Total Payment Amount: ETB ${formatFare(result.totalAmount)}"
                            )
                            .setPositiveButton("View in My Tickets") { d, _ ->
                                d.dismiss()
                                findViewById<BottomNavigationView>(R.id.bottomNavPassenger).selectedItemId = R.id.nav_passenger_tickets
                            }
                            .show()
                    } else {
                        Snackbar.make(
                            findViewById(R.id.passengerRoot),
                            "Payment failed; seat released.",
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
            cardElevation = dp(1).toFloat()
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
        content.addView(label("Ticket ID: ${ticket.ticketNumber}", 17, true))
        content.addView(label("Route: ${ticket.origin} to ${ticket.destination}", 15))
        content.addView(label("Bus Plate Number: ${ticket.plateNumber} (${ticket.busName})", 14))
        content.addView(label("Seat Number: ${ticket.seatNumber} · Seats Bought: ${ticket.seatsBought}", 14))
        content.addView(label("Total Paid: ETB ${formatFare(ticket.totalAmount)}", 15, true))
        content.addView(label("Departure: ${formatDeparture(ticket.departureTime)}", 13))

        val deleteButton = MaterialButton(this).apply {
            text = "Delete / Cancel Ticket"
            isAllCaps = false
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
        val parser = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ssXXX", Locale.US)
        val date = parser.parse(value, ParsePosition(0)) ?: return value
        return SimpleDateFormat("EEE, MMM d 'at' h:mm a", Locale.getDefault()).format(date)
    }

    private fun formatFare(value: Double) = String.format(Locale.US, "%.2f", value)

    private fun dp(value: Int) = (value * resources.displayMetrics.density).toInt()
}

package com.busbooking.mobile

import android.app.AlertDialog
import android.content.Intent
import android.os.Bundle
import android.view.View
import android.view.ViewGroup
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
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.ReservationResponse
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import java.text.ParsePosition
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import kotlinx.coroutines.launch

class PassengerDashboardActivity : AppCompatActivity() {
    private val repository = BookingRepository()
    private val session get() = AuthSessionStore.session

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

        findViewById<MaterialButton>(R.id.btnPassengerLogout).setOnClickListener { signOut() }
        findViewById<MaterialButton>(R.id.btnSavePassengerProfile).setOnClickListener { saveProfile() }
        findViewById<TextView>(R.id.tvPassengerGreeting).text = getString(
            R.string.greeting_format,
            session?.fullName.orEmpty()
        )
        loadProfile()
        loadTrips()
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
                .onSuccess(::renderTrips)
                .onFailure(::showError)
            progress.visibility = View.GONE
        }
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
            radius = dp(18).toFloat()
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
            setPadding(dp(18), dp(16), dp(18), dp(16))
        }
        content.addView(label("${trip.origin} to ${trip.destination}", 19, true))
        content.addView(label(
            "${trip.busName} · ${trip.busLevel} · Status: ${trip.status}",
            14,
            bold = true
        ))
        if (!trip.delayReason.isNullOrBlank()) {
            content.addView(label(getString(R.string.delay_reason_format, trip.delayReason), 13))
        }
        content.addView(label(
            "${formatDeparture(trip.departureTime)} · ETB ${formatFare(trip.fare)}",
            14
        ))
        content.addView(label(
            getString(R.string.seats_available_format, trip.seatsAvailable),
            15,
            true
        ))
        content.addView(label(
            "Driver: ${trip.driverName}\nPhone: ${trip.driverPhone}",
            14
        ))
        val isCompleted = trip.status.equals("Completed", ignoreCase = true)
        val bookButton = MaterialButton(this).apply {
            text = if (isCompleted) getString(R.string.trip_completed) else getString(R.string.select_seat)
            isAllCaps = false
            isEnabled = trip.seatsAvailable > 0 && !isCompleted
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
                width = dp(52)
                height = dp(52)
                setMargins(dp(3), dp(3), dp(3), dp(3))
            }
            grid.addView(seat, params)
        }

        val scrollView = ScrollView(this).apply {
            addView(grid)
            layoutParams = ViewGroup.LayoutParams(
                ViewGroup.LayoutParams.MATCH_PARENT,
                dp(420)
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
                    showPaymentDialog(reservation)
                }
                .onFailure { error ->
                    showError(error)
                    loadTrips()
                }
        }
    }

    private fun showPaymentDialog(reservation: ReservationResponse) {
        AlertDialog.Builder(this)
            .setTitle(R.string.simulate_payment_title)
            .setMessage(R.string.payment_hold_note)
            .setNegativeButton(R.string.simulate_payment_failure) { _, _ ->
                submitSimulatedPayment(reservation, succeeded = false)
            }
            .setPositiveButton(R.string.simulate_payment_success) { _, _ ->
                submitSimulatedPayment(reservation, succeeded = true)
            }
            .show()
    }

    private fun submitSimulatedPayment(reservation: ReservationResponse, succeeded: Boolean) {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.simulatePayment(token, reservation.reservationId, succeeded)
                .onSuccess { result ->
                    val message = if (result.status == "Paid") {
                        getString(R.string.payment_succeeded_format, result.ticketNumber.orEmpty())
                    } else {
                        getString(R.string.payment_failed_released)
                    }
                    Snackbar.make(findViewById(R.id.passengerRoot), message, Snackbar.LENGTH_LONG).show()
                    loadTrips()
                }
                .onFailure { error ->
                    showError(error)
                    loadTrips()
                }
        }
    }

    private fun saveProfile() {
        val token = session?.accessToken ?: return signOut()
        val name = findViewById<TextInputEditText>(R.id.etPassengerName).text?.toString().orEmpty()
        val phone = findViewById<TextInputEditText>(R.id.etPassengerPhone).text?.toString().orEmpty()
        lifecycleScope.launch {
            repository.updateProfile(token, name, phone)
                .onSuccess {
                    Snackbar.make(
                        findViewById(R.id.passengerRoot),
                        R.string.profile_saved,
                        Snackbar.LENGTH_LONG
                    ).show()
                }
                .onFailure(::showError)
        }
    }

    private fun signOut() {
        AuthSessionStore.clear()
        startActivity(Intent(this, MainActivity::class.java))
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
            params.topMargin = dp(6)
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

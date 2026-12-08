package com.busbooking.mobile

import android.app.DatePickerDialog
import android.app.TimePickerDialog
import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.LinearLayout
import android.widget.ProgressBar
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
import com.busbooking.mobile.model.DriverTrip
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import java.text.SimpleDateFormat
import java.text.ParsePosition
import java.util.Calendar
import java.util.Date
import java.util.Locale
import kotlinx.coroutines.launch

class DriverDashboardActivity : AppCompatActivity() {
    private val repository = BookingRepository()
    private val session get() = AuthSessionStore.session

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_driver_dashboard)
        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.driverRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        if (session?.role != "Driver") {
            signOut()
            return
        }

        findViewById<MaterialButton>(R.id.btnDriverLogout).setOnClickListener { signOut() }
        findViewById<MaterialButton>(R.id.btnCreateTrip).setOnClickListener { chooseDepartureTime() }
        findViewById<MaterialButton>(R.id.btnSaveDriverProfile).setOnClickListener { saveProfile() }
        findViewById<TextView>(R.id.tvDriverGreeting).text = getString(
            R.string.greeting_format,
            session?.fullName.orEmpty()
        )
        loadDashboard()
    }

    private fun loadDashboard() {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.driverProgress)
        progress.visibility = View.VISIBLE
        lifecycleScope.launch {
            repository.getDriverDashboard(token)
                .onSuccess(::renderDashboard)
                .onFailure(::showError)
            progress.visibility = View.GONE
        }
    }

    private fun renderDashboard(dashboard: DriverDashboard) {
        val assignment = dashboard.assignment
        findViewById<TextView>(R.id.tvDriverAssignment).text = getString(
            R.string.driver_assignment_format,
            assignment.busName,
            assignment.busModel,
            assignment.busLevel,
            assignment.seatCapacity,
            assignment.origin,
            assignment.destination,
            formatFare(assignment.basePrice)
        )
        findViewById<TextInputEditText>(R.id.etTripFare)
            .setText(formatFare(assignment.basePrice))
        findViewById<TextInputEditText>(R.id.etDriverName).setText(dashboard.profile.fullName)
        findViewById<TextInputEditText>(R.id.etDriverEmail).setText(dashboard.profile.email)
        findViewById<TextInputEditText>(R.id.etDriverPhone).setText(dashboard.profile.phoneNumber)

        val tripList = findViewById<LinearLayout>(R.id.driverTripList)
        tripList.removeAllViews()
        findViewById<TextView>(R.id.tvDriverEmptyTrips).visibility =
            if (dashboard.trips.isEmpty()) View.VISIBLE else View.GONE
        dashboard.trips.forEach { trip -> tripList.addView(createTripCard(trip)) }
    }

    private fun createTripCard(trip: DriverTrip): View {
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
        content.addView(label("${trip.origin} to ${trip.destination}", 18, true))
        content.addView(label("${trip.busName} · ${trip.busLevel} · ${trip.status}", 14))
        content.addView(label(
            "${formatDeparture(trip.departureTime)} · ETB ${formatFare(trip.fare)}",
            14
        ))
        content.addView(label(
            "${trip.seatsAvailable} of ${trip.seatCapacity} seats available",
            15,
            true
        ))
        content.addView(label("Paid passengers (${trip.passengers.size})", 14, true))
        if (trip.passengers.isEmpty()) {
            content.addView(label(getString(R.string.no_paid_passengers), 13))
        } else {
            trip.passengers.forEach { passenger ->
                content.addView(label(
                    "Seat ${passenger.seatNumber}: ${passenger.fullName}\n" +
                        "${passenger.phoneNumber} · Ticket ${passenger.ticketNumber}",
                    14
                ))
            }
        }

        val deleteButton = MaterialButton(this).apply {
            text = getString(R.string.delete_trip)
            isAllCaps = false
            setOnClickListener { confirmDeleteTrip(trip) }
        }
        content.addView(deleteButton)
        card.addView(content)
        return card
    }

    private fun chooseDepartureTime() {
        val initial = Calendar.getInstance().apply {
            add(Calendar.DAY_OF_MONTH, 1)
            set(Calendar.HOUR_OF_DAY, 8)
            set(Calendar.MINUTE, 0)
        }
        DatePickerDialog(
            this,
            { _, year, month, day ->
                val departure = Calendar.getInstance().apply {
                    set(Calendar.YEAR, year)
                    set(Calendar.MONTH, month)
                    set(Calendar.DAY_OF_MONTH, day)
                    set(Calendar.SECOND, 0)
                    set(Calendar.MILLISECOND, 0)
                }
                TimePickerDialog(
                    this,
                    { _, hour, minute ->
                        departure.set(Calendar.HOUR_OF_DAY, hour)
                        departure.set(Calendar.MINUTE, minute)
                        createTrip(departure.time)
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

    private fun createTrip(departure: Date) {
        val token = session?.accessToken ?: return signOut()
        val fare = findViewById<TextInputEditText>(R.id.etTripFare).text
            ?.toString()
            ?.trim()
            ?.toDoubleOrNull()
        if (fare == null || fare < 0) {
            Snackbar.make(findViewById(R.id.driverRoot), R.string.invalid_fare, Snackbar.LENGTH_LONG)
                .show()
            return
        }

        val request = CreateTripRequest(
            departureTime = SimpleDateFormat(
                "yyyy-MM-dd'T'HH:mm:ssXXX",
                Locale.US
            ).format(departure),
            fare = fare
        )
        lifecycleScope.launch {
            repository.createTrip(token, request)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.driverRoot), R.string.trip_created, Snackbar.LENGTH_LONG)
                        .show()
                    loadDashboard()
                }
                .onFailure(::showError)
        }
    }

    private fun confirmDeleteTrip(trip: DriverTrip) {
        AlertDialog.Builder(this)
            .setTitle(R.string.delete_trip_title)
            .setMessage(R.string.delete_trip_confirmation)
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton(R.string.delete_trip) { _, _ -> deleteTrip(trip.tripId) }
            .show()
    }

    private fun deleteTrip(tripId: String) {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.deleteTrip(token, tripId)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.driverRoot), R.string.trip_deleted, Snackbar.LENGTH_LONG)
                        .show()
                    loadDashboard()
                }
                .onFailure(::showError)
        }
    }

    private fun saveProfile() {
        val token = session?.accessToken ?: return signOut()
        val name = findViewById<TextInputEditText>(R.id.etDriverName).text?.toString().orEmpty()
        val phone = findViewById<TextInputEditText>(R.id.etDriverPhone).text?.toString().orEmpty()
        lifecycleScope.launch {
            repository.updateProfile(token, name, phone)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.driverRoot), R.string.profile_saved, Snackbar.LENGTH_LONG)
                        .show()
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

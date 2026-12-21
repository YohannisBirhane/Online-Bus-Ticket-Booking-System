package com.busbooking.mobile

import android.app.DatePickerDialog
import android.app.TimePickerDialog
import android.content.Intent
import android.os.Bundle
import android.view.View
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
import com.busbooking.mobile.model.DriverTrip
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
import kotlinx.coroutines.launch

class DriverDashboardActivity : AppCompatActivity() {
    private val repository = BookingRepository()
    private val session get() = AuthSessionStore.session

    private var startCalendar: Calendar? = null
    private var endCalendar: Calendar? = null
    private var currentDashboard: DriverDashboard? = null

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

        setupBottomNavigation()
        findViewById<MaterialButton>(R.id.btnDriverLogout).setOnClickListener { signOut() }
        findViewById<MaterialButton>(R.id.btnPickStartTime).setOnClickListener { pickTime(isStart = true) }
        findViewById<MaterialButton>(R.id.btnPickEndTime).setOnClickListener { pickTime(isStart = false) }
        findViewById<MaterialButton>(R.id.btnSubmitTrip).setOnClickListener { submitTrip() }
        findViewById<MaterialButton>(R.id.btnSaveDriverProfile).setOnClickListener { saveProfile() }
        findViewById<MaterialButton>(R.id.btnChangeDriverPassword).setOnClickListener { changePassword() }

        loadDashboard()
    }

    private fun setupBottomNavigation() {
        val bottomNav = findViewById<BottomNavigationView>(R.id.bottomNavDriver)
        val tripTab = findViewById<View>(R.id.scrollDriverTripTab)
        val profileTab = findViewById<View>(R.id.scrollDriverProfileTab)
        val headerTitle = findViewById<TextView>(R.id.tvDriverHeaderTitle)

        bottomNav.setOnItemSelectedListener { item ->
            when (item.itemId) {
                R.id.nav_driver_trips -> {
                    tripTab.visibility = View.VISIBLE
                    profileTab.visibility = View.GONE
                    headerTitle.text = "Driver Workspace"
                    true
                }
                R.id.nav_driver_profile -> {
                    tripTab.visibility = View.GONE
                    profileTab.visibility = View.VISIBLE
                    headerTitle.text = "Profile & Settings"
                    true
                }
                else -> false
            }
        }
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
        currentDashboard = dashboard
        val assignment = dashboard.assignment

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

        // Enforce 1 Active Trip Limit
        val hasActiveTrip = dashboard.trips.any { it.status == "Scheduled" }
        val btnSubmit = findViewById<MaterialButton>(R.id.btnSubmitTrip)
        val btnStart = findViewById<MaterialButton>(R.id.btnPickStartTime)
        val btnEnd = findViewById<MaterialButton>(R.id.btnPickEndTime)
        val tvNotice = findViewById<TextView>(R.id.tvOneTripLimitNotice)

        if (hasActiveTrip) {
            btnSubmit.isEnabled = false
            btnStart.isEnabled = false
            btnEnd.isEnabled = false
            tvNotice.text = "You already have an active scheduled trip (Limit: 1 active trip). Delete or complete it to schedule another."
            tvNotice.setTextColor(getColor(R.color.ink_muted))
        } else {
            btnSubmit.isEnabled = true
            btnStart.isEnabled = true
            btnEnd.isEnabled = true
            tvNotice.text = "Select Departure & Arrival Times"
            tvNotice.setTextColor(getColor(R.color.ink))
        }

        // Render Trip List
        val tripList = findViewById<LinearLayout>(R.id.driverTripList)
        tripList.removeAllViews()
        findViewById<TextView>(R.id.tvDriverEmptyTrips).visibility =
            if (dashboard.trips.isEmpty()) View.VISIBLE else View.GONE
        dashboard.trips.forEach { trip -> tripList.addView(createTripCard(trip)) }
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
                    "• Seat ${passenger.seatNumber}: ${passenger.passengerName} (${passenger.phoneNumber})\n" +
                        "  Ticket: ${passenger.ticketNumber} · Total Bought: ${passenger.totalTicketsForPassenger}",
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
            .setMessage("All seats for this trip have been sold out. Are you sure you want to delete and complete this trip record?")
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton("Delete Trip") { _, _ -> deleteTrip(trip.tripId) }
            .show()
    }

    private fun deleteTrip(tripId: String) {
        val token = session?.accessToken ?: return signOut()
        lifecycleScope.launch {
            repository.deleteTrip(token, tripId)
                .onSuccess {
                    Snackbar.make(findViewById(R.id.driverRoot), "Trip deleted. You can now schedule another trip.", Snackbar.LENGTH_LONG)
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
        AuthSessionStore.clear()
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
        val parser = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ssXXX", Locale.US)
        val date = parser.parse(value, ParsePosition(0)) ?: return value
        return SimpleDateFormat("EEE, MMM d 'at' h:mm a", Locale.getDefault()).format(date)
    }

    private fun formatFare(value: Double) = String.format(Locale.US, "%.2f", value)

    private fun dp(value: Int) = (value * resources.displayMetrics.density).toInt()
}

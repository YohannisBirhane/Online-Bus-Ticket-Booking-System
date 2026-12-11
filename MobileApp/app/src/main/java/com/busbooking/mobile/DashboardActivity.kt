package com.busbooking.mobile

import android.os.Bundle
import android.view.View
import android.widget.LinearLayout
import android.widget.TextView
import androidx.appcompat.app.AppCompatActivity
import androidx.lifecycle.lifecycleScope
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import com.busbooking.mobile.data.UserRepository
import com.busbooking.mobile.model.CreateDriverTripRequest
import com.busbooking.mobile.model.DriverWorkspaceResponse
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.dialog.MaterialAlertDialogBuilder
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout
import java.time.LocalDateTime
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException
import kotlinx.coroutines.launch

class DashboardActivity : AppCompatActivity() {
    private val userRepository = UserRepository()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_dashboard)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.dashboardRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        val fullName = intent.getStringExtra(EXTRA_FULL_NAME).orEmpty()
        val roleName = intent.getStringExtra(EXTRA_ROLE_NAME).orEmpty()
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
        }

        findViewById<MaterialButton>(R.id.btnLogout).setOnClickListener {
            finish()
        }
    }

    private fun setupDriverWorkspace() {
        findViewById<MaterialButton>(R.id.btnRefreshDriverWorkspace).setOnClickListener {
            loadDriverWorkspace()
        }
        findViewById<MaterialButton>(R.id.btnCreateDriverTrip).setOnClickListener {
            createDriverTrip()
        }
        loadDriverWorkspace()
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
        val departure = parseLocalTime(
            findViewById<TextInputEditText>(R.id.etDriverDeparture).text?.toString().orEmpty()
        )
        val arrival = parseLocalTime(
            findViewById<TextInputEditText>(R.id.etDriverArrival).text?.toString().orEmpty()
        )
        if (departure == null || arrival == null) {
            val message = getString(R.string.driver_trip_time_invalid)
            departureLayout.error = if (departure == null) message else null
            arrivalLayout.error = if (arrival == null) message else null
            return
        }
        departureLayout.error = null
        arrivalLayout.error = null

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
                CreateDriverTripRequest(departure.toString(), arrival.toString())
            ).onSuccess {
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

    private fun parseLocalTime(value: String): java.time.OffsetDateTime? {
        return try {
            LocalDateTime.parse(value.trim(), DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm"))
                .atZone(ZoneId.systemDefault())
                .toOffsetDateTime()
        } catch (_: DateTimeParseException) {
            null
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

    private fun showMessage(message: String) {
        Snackbar.make(findViewById(R.id.dashboardRoot), message, Snackbar.LENGTH_LONG).show()
    }

    companion object {
        const val EXTRA_USER_ID = "com.busbooking.mobile.extra.USER_ID"
        const val EXTRA_FULL_NAME = "com.busbooking.mobile.extra.FULL_NAME"
        const val EXTRA_ROLE_NAME = "com.busbooking.mobile.extra.ROLE_NAME"
    }
}

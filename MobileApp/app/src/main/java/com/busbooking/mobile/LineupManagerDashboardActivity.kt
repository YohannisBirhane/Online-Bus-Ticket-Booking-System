package com.busbooking.mobile

import android.app.AlertDialog
import android.content.Intent
import android.content.res.ColorStateList
import android.os.Bundle
import android.view.View
import android.widget.ArrayAdapter
import android.widget.AutoCompleteTextView
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.busbooking.mobile.model.LineupEntryResponse
import com.busbooking.mobile.model.LineupManagerDashboardResponse
import com.busbooking.mobile.model.RouteLineupGroupResponse
import com.busbooking.mobile.model.RouteOptionResponse
import com.busbooking.mobile.model.StationDriverOptionResponse
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.snackbar.Snackbar
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

class LineupManagerDashboardActivity : com.busbooking.mobile.ui.base.BaseNetworkActivity() {

    private val repository = BookingRepository()
    private val session get() = AuthSessionStore.session

    private var drivers: List<StationDriverOptionResponse> = emptyList()
    private var routes: List<RouteOptionResponse> = emptyList()
    private var selectedDriverId: String? = null
    private var selectedRouteId: Long? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_lineup_manager_dashboard)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.lineupManagerRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        if (!session?.role.equals("LineupManager", ignoreCase = true)) {
            signOut()
            return
        }

        findViewById<MaterialButton>(R.id.btnLineupLogout).setOnClickListener { signOut() }
        findViewById<MaterialButton>(R.id.btnLineupRefresh).setOnClickListener { loadDashboard(showLoading = true) }
        findViewById<MaterialButton>(R.id.btnAddDriverToLineup).setOnClickListener { checkInDriver() }

        loadDashboard(showLoading = true)
        startPolling()
    }

    private fun startPolling() {
        lifecycleScope.launch {
            while (isActive) {
                delay(15_000)
                loadDashboard(showLoading = false)
            }
        }
    }

    private fun loadDashboard(showLoading: Boolean) {
        val token = session?.accessToken ?: return signOut()
        val progress = findViewById<ProgressBar>(R.id.lineupManagerProgress)
        if (showLoading) progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            repository.getLineupManagerDashboard(token)
                .onSuccess(::renderDashboard)
                .onFailure { if (showLoading) showError(it) }
            if (showLoading) progress.visibility = View.GONE
        }
    }

    private fun renderDashboard(dashboard: LineupManagerDashboardResponse) {
        findViewById<TextView>(R.id.tvLineupManagerGreeting).text =
            "Hello, ${dashboard.profile.fullName} · Manage driver station arrivals & route queues"

        drivers = dashboard.drivers
        routes = dashboard.routes

        val driverLabels = drivers.map { d ->
            val statusTag = when {
                d.inLineup -> " [In Lineup #${d.lineupPosition}]"
                d.hasActiveTrip -> " [Active Trip]"
                else -> ""
            }
            "${d.fullName} (${d.plateNumber})$statusTag"
        }
        val actvDriver = findViewById<AutoCompleteTextView>(R.id.actvSelectDriver)
        actvDriver.setAdapter(ArrayAdapter(this, android.R.layout.simple_dropdown_item_1line, driverLabels))
        actvDriver.setOnItemClickListener { _, _, position, _ ->
            val picked = drivers[position]
            selectedDriverId = picked.driverId
            // Pre-select the driver's current route as default suggestion
            val routeIdx = routes.indexOfFirst { it.routeId == picked.currentRouteId }
            if (routeIdx >= 0) {
                selectedRouteId = routes[routeIdx].routeId
                findViewById<AutoCompleteTextView>(R.id.actvSelectRoute)
                    .setText(routes[routeIdx].routeName, false)
            }
        }

        val routeLabels = routes.map { it.routeName }
        val actvRoute = findViewById<AutoCompleteTextView>(R.id.actvSelectRoute)
        actvRoute.setAdapter(ArrayAdapter(this, android.R.layout.simple_dropdown_item_1line, routeLabels))
        actvRoute.setOnItemClickListener { _, _, position, _ ->
            selectedRouteId = routes[position].routeId
        }

        val container = findViewById<LinearLayout>(R.id.lineupGroupsContainer)
        container.removeAllViews()
        dashboard.routeLineups.forEach { group ->
            container.addView(createRouteLineupCard(group))
        }
    }

    private fun checkInDriver() {
        val token = session?.accessToken ?: return signOut()
        val driverId = selectedDriverId
        val routeId = selectedRouteId

        if (driverId.isNullOrBlank() || routeId == null) {
            Snackbar.make(
                findViewById(R.id.lineupManagerRoot),
                "Select both the driver and their route first.",
                Snackbar.LENGTH_LONG
            ).show()
            return
        }

        val btn = findViewById<MaterialButton>(R.id.btnAddDriverToLineup)
        val progress = findViewById<ProgressBar>(R.id.lineupManagerProgress)
        btn.isEnabled = false
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            repository.checkInDriverToLineup(token, driverId, routeId)
                .onSuccess { updated ->
                    selectedDriverId = null
                    findViewById<AutoCompleteTextView>(R.id.actvSelectDriver).setText("", false)
                    renderDashboard(updated)
                    Snackbar.make(
                        findViewById(R.id.lineupManagerRoot),
                        "Driver added to route lineup and notified!",
                        Snackbar.LENGTH_LONG
                    ).show()
                }
                .onFailure(::showError)
            progress.visibility = View.GONE
            btn.isEnabled = true
        }
    }

    private fun createRouteLineupCard(group: RouteLineupGroupResponse): View {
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

        content.addView(label(group.routeName, 17, true, getColor(R.color.ink)))

        val activeBadgeText = if (group.hasActiveTrip) {
            "Active Trip Owner: ${group.activeDriverName ?: "Assigned"} (Trip Posted)"
        } else if (group.activeDriverName != null) {
            "Active Driver (#1): ${group.activeDriverName} (Ready to post trip)"
        } else {
            "No active trip or driver in lineup yet"
        }
        content.addView(label(
            activeBadgeText,
            13,
            true,
            getColor(if (group.hasActiveTrip || group.activeDriverName != null) R.color.brand_teal else R.color.ink_muted)
        ))

        if (group.queue.isEmpty()) {
            content.addView(label("Lineup is empty for this route.", 13, false, getColor(R.color.ink_muted)))
        } else {
            group.queue.forEach { entry ->
                content.addView(createLineupRow(entry))
            }
        }

        card.addView(content)
        return card
    }

    private fun createLineupRow(entry: LineupEntryResponse): View {
        val row = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = android.view.Gravity.CENTER_VERTICAL
            setPadding(0, dp(8), 0, dp(4))
        }

        val info = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            layoutParams = LinearLayout.LayoutParams(0, LinearLayout.LayoutParams.WRAP_CONTENT, 1f)
        }

        val badge = if (entry.status.equals("Active", ignoreCase = true) && entry.queuePosition == 1) {
            "#1 ACTIVE"
        } else {
            "#${entry.queuePosition} WAITING (${entry.queuePosition - 1} ahead)"
        }
        val tripTag = if (entry.hasActiveTrip) " · Trip Active" else ""

        info.addView(label(
            "$badge — ${entry.driverName}",
            14,
            true,
            getColor(if (entry.queuePosition == 1) R.color.brand_teal else R.color.ink)
        ))
        info.addView(label(
            "${entry.busName} (${entry.plateNumber}) · ${entry.driverPhone}$tripTag",
            12,
            false,
            getColor(R.color.ink_muted)
        ))
        row.addView(info)

        if (!entry.hasActiveTrip) {
            val removeBtn = MaterialButton(this, null, com.google.android.material.R.attr.materialButtonOutlinedStyle).apply {
                text = "Remove"
                isAllCaps = false
                textSize = 12f
                setTextColor(getColor(R.color.danger_red))
                strokeColor = ColorStateList.valueOf(getColor(R.color.danger_red))
                setOnClickListener { confirmRemove(entry) }
            }
            row.addView(removeBtn)
        }

        return row
    }

    private fun confirmRemove(entry: LineupEntryResponse) {
        AlertDialog.Builder(this)
            .setTitle("Remove Driver from Lineup")
            .setMessage("Remove ${entry.driverName} from ${entry.routeName} (#${entry.queuePosition})? Remaining drivers will move forward automatically.")
            .setNegativeButton(android.R.string.cancel, null)
            .setPositiveButton("Remove") { _, _ ->
                val token = session?.accessToken ?: return@setPositiveButton
                lifecycleScope.launch {
                    repository.removeDriverFromLineup(token, entry.lineupId)
                        .onSuccess { updated ->
                            renderDashboard(updated)
                            Snackbar.make(
                                findViewById(R.id.lineupManagerRoot),
                                "Driver removed and lineup updated.",
                                Snackbar.LENGTH_LONG
                            ).show()
                        }
                        .onFailure(::showError)
                }
            }
            .show()
    }

    private fun signOut() {
        AuthSessionStore.clear(applicationContext)
        val intent = Intent(this, MainActivity::class.java)
        intent.flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
        startActivity(intent)
        finish()
    }

    private fun showError(error: Throwable) {
        Snackbar.make(
            findViewById(R.id.lineupManagerRoot),
            error.localizedMessage ?: getString(R.string.request_failed),
            Snackbar.LENGTH_LONG
        ).show()
    }

    private fun label(text: String, size: Int, bold: Boolean, color: Int) =
        TextView(this).apply {
            this.text = text
            textSize = size.toFloat()
            setTextColor(color)
            if (bold) setTypeface(typeface, android.graphics.Typeface.BOLD)
            val params = LinearLayout.LayoutParams(
                LinearLayout.LayoutParams.MATCH_PARENT,
                LinearLayout.LayoutParams.WRAP_CONTENT
            )
            params.topMargin = dp(3)
            layoutParams = params
        }

    private fun dp(value: Int) = (value * resources.displayMetrics.density).toInt()
}

package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.ImageButton
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.widget.doAfterTextChanged
import androidx.recyclerview.widget.LinearLayoutManager
import androidx.recyclerview.widget.RecyclerView
import com.busbooking.mobile.adapter.PassengerManifestAdapter
import com.busbooking.mobile.model.PassengerManifestEntry
import com.google.android.material.tabs.TabLayout
import com.google.android.material.textfield.TextInputEditText
import com.google.gson.Gson
import com.google.gson.reflect.TypeToken
import java.text.ParsePosition
import java.text.SimpleDateFormat
import java.util.Locale

class PassengerManifestActivity : AppCompatActivity() {

    private val fullPassengerList = mutableListOf<PassengerManifestEntry>()
    private var currentSearchQuery: String = ""
    private var currentFilterTab: Int = TAB_ALL

    private lateinit var adapter: PassengerManifestAdapter
    private lateinit var tabLayout: TabLayout
    private lateinit var tvEmptyState: TextView
    private var tripId: String? = null

    private val scannerLauncher =
        registerForActivityResult(androidx.activity.result.contract.ActivityResultContracts.StartActivityForResult()) { result ->
            if (result.resultCode == RESULT_OK) {
                val boardedTicket = result.data?.getStringExtra(TicketScannerActivity.EXTRA_BOARDED_TICKET)
                if (!boardedTicket.isNullOrBlank()) {
                    val idx = fullPassengerList.indexOfFirst {
                        it.ticketNumber.equals(boardedTicket, ignoreCase = true)
                    }
                    if (idx != -1) {
                        fullPassengerList[idx] = fullPassengerList[idx].copy(isBoarded = true)
                        applyFilterAndSearch()
                    }
                }
            }
        }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_passenger_manifest)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.manifestRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        tripId = intent.getStringExtra(EXTRA_TRIP_ID)
        val tripRoute = intent.getStringExtra(EXTRA_TRIP_ROUTE).orEmpty()
        val departureTime = intent.getStringExtra(EXTRA_DEPARTURE_TIME).orEmpty()
        val passengersJson = intent.getStringExtra(EXTRA_PASSENGERS_JSON).orEmpty()

        if (passengersJson.isNotBlank()) {
            val type = object : TypeToken<List<PassengerManifestEntry>>() {}.type
            val parsedList: List<PassengerManifestEntry>? = Gson().fromJson(passengersJson, type)
            if (parsedList != null) {
                fullPassengerList.addAll(parsedList)
            }
        }

        findViewById<ImageButton>(R.id.btnBack).setOnClickListener {
            finish()
        }

        findViewById<com.google.android.material.button.MaterialButton>(R.id.btnScanQR).setOnClickListener {
            val intent = Intent(this, TicketScannerActivity::class.java).apply {
                putExtra(TicketScannerActivity.EXTRA_TRIP_ID, tripId)
                putExtra(TicketScannerActivity.EXTRA_PASSENGERS_JSON, Gson().toJson(fullPassengerList))
            }
            scannerLauncher.launch(intent)
        }

        findViewById<TextView>(R.id.tvTripRouteHeader).text = tripRoute
        findViewById<TextView>(R.id.tvTripDepartureHeader).text = formatDeparture(departureTime)

        tvEmptyState = findViewById(R.id.tvEmptyPassengers)
        tabLayout = findViewById(R.id.tabLayoutFilter)

        adapter = PassengerManifestAdapter { clickedPassenger ->
            toggleBoardedStatus(clickedPassenger)
        }

        val rvPassengers = findViewById<RecyclerView>(R.id.rvPassengers)
        rvPassengers.layoutManager = LinearLayoutManager(this)
        rvPassengers.adapter = adapter

        findViewById<TextInputEditText>(R.id.etSearchPassenger).doAfterTextChanged { text ->
            currentSearchQuery = text?.toString()?.trim().orEmpty()
            applyFilterAndSearch()
        }

        tabLayout.addOnTabSelectedListener(object : TabLayout.OnTabSelectedListener {
            override fun onTabSelected(tab: TabLayout.Tab?) {
                currentFilterTab = tab?.position ?: TAB_ALL
                applyFilterAndSearch()
            }

            override fun onTabUnselected(tab: TabLayout.Tab?) {}
            override fun onTabReselected(tab: TabLayout.Tab?) {}
        })

        applyFilterAndSearch()
    }

    private fun toggleBoardedStatus(passenger: PassengerManifestEntry) {
        val index = fullPassengerList.indexOfFirst {
            it.ticketNumber == passenger.ticketNumber && it.seatNumber == passenger.seatNumber
        }
        if (index != -1) {
            val existing = fullPassengerList[index]
            fullPassengerList[index] = existing.copy(isBoarded = !existing.isBoarded)
            applyFilterAndSearch()
        }
    }

    private fun applyFilterAndSearch() {
        val totalCount = fullPassengerList.size
        val boardedCount = fullPassengerList.count { it.isBoarded }
        val pendingCount = totalCount - boardedCount

        tabLayout.getTabAt(TAB_ALL)?.text = getString(R.string.filter_tab_all, totalCount)
        tabLayout.getTabAt(TAB_BOARDED)?.text = getString(R.string.filter_tab_boarded, boardedCount)
        tabLayout.getTabAt(TAB_PENDING)?.text = getString(R.string.filter_tab_pending, pendingCount)

        val filteredByTab = when (currentFilterTab) {
            TAB_BOARDED -> fullPassengerList.filter { it.isBoarded }
            TAB_PENDING -> fullPassengerList.filter { !it.isBoarded }
            else -> fullPassengerList
        }

        val finalFilteredList = if (currentSearchQuery.isBlank()) {
            filteredByTab
        } else {
            filteredByTab.filter { passenger ->
                passenger.fullName.contains(currentSearchQuery, ignoreCase = true) ||
                    passenger.phoneNumber.contains(currentSearchQuery, ignoreCase = true) ||
                    passenger.ticketNumber.contains(currentSearchQuery, ignoreCase = true)
            }
        }

        adapter.submitList(finalFilteredList)
        tvEmptyState.visibility = if (finalFilteredList.isEmpty()) View.VISIBLE else View.GONE
    }

    private fun formatDeparture(value: String): String {
        if (value.isBlank()) return ""
        val parser = SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ssXXX", Locale.US)
        val date = parser.parse(value, ParsePosition(0)) ?: return value
        return SimpleDateFormat("EEE, MMM d 'at' h:mm a", Locale.getDefault()).format(date)
    }

    companion object {
        const val EXTRA_TRIP_ID = "extra_trip_id"
        const val EXTRA_TRIP_ROUTE = "extra_trip_route"
        const val EXTRA_DEPARTURE_TIME = "extra_departure_time"
        const val EXTRA_PASSENGERS_JSON = "extra_passengers_json"

        const val TAB_ALL = 0
        const val TAB_BOARDED = 1
        const val TAB_PENDING = 2
    }
}

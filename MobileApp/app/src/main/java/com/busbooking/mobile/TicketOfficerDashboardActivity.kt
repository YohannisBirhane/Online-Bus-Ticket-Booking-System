package com.busbooking.mobile

import android.app.AlertDialog
import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.ProgressBar
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.core.content.ContextCompat
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.busbooking.mobile.model.TicketVerificationResponse
import com.busbooking.mobile.ui.base.BaseNetworkActivity
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import kotlinx.coroutines.launch

class TicketOfficerDashboardActivity : BaseNetworkActivity() {

    private val repository = BookingRepository()
    private val session get() = AuthSessionStore.session
    private val recentChecks = mutableListOf<TicketVerificationResponse>()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_ticket_officer_dashboard)

        AuthSessionStore.init(applicationContext)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.ticketOfficerRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        if (!session?.role.equals("Ticket Officer", ignoreCase = true)) {
            signOut()
            return
        }

        findViewById<TextView>(R.id.tvTicketOfficerGreeting).text =
            "Hello, ${session?.fullName.orEmpty()} · Fill a Ticket ID or scan QR to verify passenger boarding"

        findViewById<MaterialButton>(R.id.btnTicketOfficerLogout).setOnClickListener { signOut() }
        findViewById<MaterialButton>(R.id.btnVerifyOfficerTicket).setOnClickListener { verifyManualTicketId() }
        findViewById<MaterialButton>(R.id.btnOpenOfficerQrScanner).setOnClickListener {
            startActivity(Intent(this, TicketScannerActivity::class.java))
        }
    }

    private fun verifyManualTicketId() {
        val token = session?.accessToken ?: return signOut()
        val input = findViewById<TextInputEditText>(R.id.etOfficerTicketId)
        val ticketCode = input.text?.toString()?.trim().orEmpty()
        if (ticketCode.isBlank()) {
            Snackbar.make(
                findViewById(R.id.ticketOfficerRoot),
                "Enter the Ticket ID first before scanning.",
                Snackbar.LENGTH_LONG
            ).show()
            return
        }

        val btn = findViewById<MaterialButton>(R.id.btnVerifyOfficerTicket)
        val progress = findViewById<ProgressBar>(R.id.ticketOfficerProgress)
        btn.isEnabled = false
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            repository.verifyOfficerTicket(token, ticketCode, null)
                .onSuccess { response ->
                    if (response.valid) {
                        input.setText("")
                    }
                    recentChecks.add(0, response)
                    renderHistory()
                    showTicketVerificationDialog(response)
                }
                .onFailure(::showError)
            progress.visibility = View.GONE
            btn.isEnabled = true
        }
    }

    private fun showTicketVerificationDialog(response: TicketVerificationResponse) {
        val dialogView = layoutInflater.inflate(R.layout.dialog_verification_result, null)
        val dialog = AlertDialog.Builder(this)
            .setView(dialogView)
            .setCancelable(true)
            .create()
        dialog.window?.setBackgroundDrawableResource(android.R.color.transparent)

        val ivResultIcon = dialogView.findViewById<ImageView>(R.id.ivResultIcon)
        val tvResultTitle = dialogView.findViewById<TextView>(R.id.tvResultTitle)
        val tvResultMessage = dialogView.findViewById<TextView>(R.id.tvResultMessage)
        val cardPassengerDetails = dialogView.findViewById<MaterialCardView>(R.id.cardPassengerDetails)
        val tvResultPassengerName = dialogView.findViewById<TextView>(R.id.tvResultPassengerName)
        val tvResultSeatNumber = dialogView.findViewById<TextView>(R.id.tvResultSeatNumber)
        val tvResultTicketNumber = dialogView.findViewById<TextView>(R.id.tvResultTicketNumber)
        val btnConfirmBoarding = dialogView.findViewById<MaterialButton>(R.id.btnConfirmBoarding)
        val btnCloseModal = dialogView.findViewById<MaterialButton>(R.id.btnCloseModal)

        when (response.status) {
            TicketScannerActivity.STATUS_VALID -> {
                ivResultIcon.setImageResource(R.drawable.ic_check_circle)
                tvResultTitle.text = "Valid Ticket — Scanned"
                tvResultTitle.setTextColor(ContextCompat.getColor(this, R.color.brand_teal))
                tvResultMessage.text = response.message
                btnConfirmBoarding.visibility = View.VISIBLE
                btnConfirmBoarding.text = "Done (Status: Scanned)"
                btnCloseModal.visibility = View.GONE
            }
            TicketScannerActivity.STATUS_ALREADY_BOARDED -> {
                ivResultIcon.setImageResource(R.drawable.ic_warning_circle)
                tvResultTitle.text = "Already Scanned — Entry Denied"
                tvResultTitle.setTextColor(ContextCompat.getColor(this, R.color.brand_coral))
                tvResultMessage.text = response.message
                btnConfirmBoarding.visibility = View.GONE
                btnCloseModal.text = "Close"
            }
            else -> {
                ivResultIcon.setImageResource(R.drawable.ic_error_circle)
                tvResultTitle.text = getString(R.string.title_invalid_ticket)
                tvResultTitle.setTextColor(ContextCompat.getColor(this, R.color.danger_red))
                tvResultMessage.text = response.message
                btnConfirmBoarding.visibility = View.GONE
                btnCloseModal.text = "Close"
            }
        }

        if (!response.passengerName.isNullOrBlank()) {
            cardPassengerDetails.visibility = View.VISIBLE
            tvResultPassengerName.text = response.passengerName
            tvResultSeatNumber.text = getString(R.string.seat_number_format, response.seatNumber ?: 0)
            tvResultTicketNumber.text = getString(R.string.ticket_number_format, response.ticketNumber)
        } else {
            cardPassengerDetails.visibility = View.GONE
        }

        btnConfirmBoarding.setOnClickListener { dialog.dismiss() }
        btnCloseModal.setOnClickListener { dialog.dismiss() }
        dialog.show()
    }

    private fun renderHistory() {
        val list = findViewById<LinearLayout>(R.id.officerVerificationHistoryList)
        val empty = findViewById<TextView>(R.id.tvEmptyOfficerHistory)
        list.removeAllViews()
        empty.visibility = if (recentChecks.isEmpty()) View.VISIBLE else View.GONE

        recentChecks.take(15).forEach { item ->
            val borderColor = when (item.status) {
                TicketScannerActivity.STATUS_VALID -> getColor(R.color.brand_teal)
                TicketScannerActivity.STATUS_ALREADY_BOARDED -> getColor(R.color.brand_coral)
                else -> getColor(R.color.danger_red)
            }
            val card = MaterialCardView(this).apply {
                radius = dp(14).toFloat()
                cardElevation = dp(1).toFloat()
                strokeWidth = dp(1)
                setStrokeColor(borderColor)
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
            val statusLabel = when (item.status) {
                TicketScannerActivity.STATUS_VALID -> "SCANNED (VALID)"
                TicketScannerActivity.STATUS_ALREADY_BOARDED -> "REJECTED (ALREADY SCANNED)"
                else -> "INVALID"
            }
            content.addView(label("$statusLabel · ${item.ticketNumber}", 14, true, borderColor))
            if (!item.passengerName.isNullOrBlank()) {
                content.addView(label("${item.passengerName} · Seat ${item.seatNumber ?: 0}", 13, false, getColor(R.color.ink)))
            }
            content.addView(label(item.message, 12, false, getColor(R.color.ink_muted)))
            card.addView(content)
            list.addView(card)
        }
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
            findViewById(R.id.ticketOfficerRoot),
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
            params.topMargin = dp(2)
            layoutParams = params
        }

    private fun dp(value: Int) = (value * resources.displayMetrics.density).toInt()
}

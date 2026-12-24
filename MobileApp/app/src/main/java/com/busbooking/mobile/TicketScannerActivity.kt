package com.busbooking.mobile

import android.Manifest
import android.annotation.SuppressLint
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Bundle
import android.view.View
import android.view.inputmethod.InputMethodManager
import android.widget.ImageButton
import android.widget.ImageView
import android.widget.ProgressBar
import android.widget.TextView
import android.widget.Toast
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.Preview
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.view.PreviewView
import androidx.core.content.ContextCompat
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.busbooking.mobile.model.PassengerManifestEntry
import com.busbooking.mobile.model.TicketVerificationResponse
import com.google.android.material.button.MaterialButton
import com.google.android.material.card.MaterialCardView
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import com.google.gson.Gson
import com.google.gson.reflect.TypeToken
import com.google.mlkit.vision.barcode.BarcodeScanning
import com.google.mlkit.vision.common.InputImage
import java.util.concurrent.ExecutorService
import java.util.concurrent.Executors
import kotlinx.coroutines.launch

class TicketScannerActivity : AppCompatActivity() {

    private val repository = BookingRepository()
    private val session get() = AuthSessionStore.session

    private lateinit var cameraExecutor: ExecutorService
    private lateinit var viewFinder: PreviewView
    private lateinit var verifyProgress: ProgressBar
    private lateinit var etManualTicketCode: TextInputEditText

    private var tripId: String? = null
    private var passengersList: MutableList<PassengerManifestEntry> = mutableListOf()
    private var isProcessingScan = false

    private val requestCameraPermissionLauncher =
        registerForActivityResult(ActivityResultContracts.RequestPermission()) { isGranted ->
            if (isGranted) {
                startCamera()
            } else {
                Toast.makeText(this, R.string.camera_permission_required, Toast.LENGTH_LONG).show()
            }
        }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_ticket_scanner)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.scannerRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        tripId = intent.getStringExtra(EXTRA_TRIP_ID)
        val passengersJson = intent.getStringExtra(EXTRA_PASSENGERS_JSON).orEmpty()
        if (passengersJson.isNotBlank()) {
            val type = object : TypeToken<List<PassengerManifestEntry>>() {}.type
            val list: List<PassengerManifestEntry>? = Gson().fromJson(passengersJson, type)
            if (list != null) {
                passengersList.addAll(list)
            }
        }

        viewFinder = findViewById(R.id.viewFinder)
        verifyProgress = findViewById(R.id.verifyProgress)
        etManualTicketCode = findViewById(R.id.etManualTicketCode)

        findViewById<ImageButton>(R.id.btnScannerBack).setOnClickListener {
            finish()
        }

        findViewById<MaterialButton>(R.id.btnVerifyManualCode).setOnClickListener {
            val code = etManualTicketCode.text?.toString()?.trim().orEmpty()
            if (code.isBlank()) {
                Snackbar.make(findViewById(R.id.scannerRoot), R.string.manual_ticket_hint, Snackbar.LENGTH_SHORT).show()
            } else {
                hideKeyboard()
                processTicketVerification(code)
            }
        }

        cameraExecutor = Executors.newSingleThreadExecutor()

        if (checkCameraPermission()) {
            startCamera()
        } else {
            requestCameraPermissionLauncher.launch(Manifest.permission.CAMERA)
        }
    }

    private fun checkCameraPermission(): Boolean {
        return ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED
    }

    private fun startCamera() {
        val cameraProviderFuture = ProcessCameraProvider.getInstance(this)
        cameraProviderFuture.addListener({
            val cameraProvider: ProcessCameraProvider = cameraProviderFuture.get()
            val preview = Preview.Builder().build().also {
                it.surfaceProvider = viewFinder.surfaceProvider
            }

            val barcodeScanner = BarcodeScanning.getClient()
            @SuppressLint("UnsafeOptInUsageError")
            val imageAnalysis = ImageAnalysis.Builder()
                .setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST)
                .build()

            imageAnalysis.setAnalyzer(cameraExecutor) { imageProxy ->
                val mediaImage = imageProxy.image
                if (mediaImage != null && !isProcessingScan) {
                    val inputImage = InputImage.fromMediaImage(mediaImage, imageProxy.imageInfo.rotationDegrees)
                    barcodeScanner.process(inputImage)
                        .addOnSuccessListener { barcodes ->
                            for (barcode in barcodes) {
                                val rawValue: String? = barcode.rawValue
                                if (!rawValue.isNullOrBlank() && !isProcessingScan) {
                                    isProcessingScan = true
                                    runOnUiThread {
                                        processTicketVerification(rawValue)
                                    }
                                    break
                                }
                            }
                        }
                        .addOnCompleteListener {
                            imageProxy.close()
                        }
                } else {
                    imageProxy.close()
                }
            }

            val cameraSelector = CameraSelector.DEFAULT_BACK_CAMERA

            try {
                cameraProvider.unbindAll()
                cameraProvider.bindToLifecycle(
                    this,
                    cameraSelector,
                    preview,
                    imageAnalysis
                )
            } catch (exc: Exception) {
                // Log or ignore
            }
        }, ContextCompat.getMainExecutor(this))
    }

    private fun processTicketVerification(rawTicketCode: String) {
        val cleanTicketCode = extractTicketCode(rawTicketCode)
        val token = session?.accessToken.orEmpty()
        verifyProgress.visibility = View.VISIBLE

        lifecycleScope.launch {
            if (token.isNotBlank()) {
                val isTicketOfficer = session?.role.equals("Ticket Officer", ignoreCase = true)
                val result = if (isTicketOfficer) {
                    repository.verifyOfficerTicket(token, cleanTicketCode, tripId)
                } else {
                    repository.verifyTicket(token, cleanTicketCode, tripId)
                }
                result
                    .onSuccess { response ->
                        verifyProgress.visibility = View.GONE
                        showVerificationModal(response)
                    }
                    .onFailure { error ->
                        verifyProgress.visibility = View.GONE
                        showVerificationModal(
                            TicketVerificationResponse(
                                valid = false,
                                status = STATUS_INVALID,
                                message = error.localizedMessage ?: getString(R.string.msg_invalid_ticket),
                                ticketNumber = cleanTicketCode,
                                alreadyBoarded = false
                            )
                        )
                    }
            } else {
                verifyProgress.visibility = View.GONE
                val fallbackResponse = evaluateLocalManifest(cleanTicketCode)
                showVerificationModal(fallbackResponse)
            }
        }
    }

    private fun extractTicketCode(rawInput: String): String {
        return if (rawInput.startsWith("{") && rawInput.contains("ticketNumber")) {
            try {
                val json = Gson().fromJson(rawInput, Map::class.java)
                json["ticketNumber"]?.toString() ?: rawInput
            } catch (e: Exception) {
                rawInput
            }
        } else {
            rawInput
        }
    }

    private fun evaluateLocalManifest(ticketCode: String): TicketVerificationResponse {
        val match = passengersList.find { it.ticketNumber.equals(ticketCode, ignoreCase = true) }
        return if (match != null) {
            if (match.isBoarded) {
                TicketVerificationResponse(
                    valid = false,
                    status = STATUS_ALREADY_BOARDED,
                    message = getString(R.string.msg_already_boarded),
                    ticketNumber = match.ticketNumber,
                    passengerName = match.fullName,
                    seatNumber = match.seatNumber.toIntOrNull(),
                    tripId = tripId,
                    alreadyBoarded = true
                )
            } else {
                TicketVerificationResponse(
                    valid = true,
                    status = STATUS_VALID,
                    message = getString(R.string.msg_valid_ticket),
                    ticketNumber = match.ticketNumber,
                    passengerName = match.fullName,
                    seatNumber = match.seatNumber.toIntOrNull(),
                    tripId = tripId,
                    alreadyBoarded = false
                )
            }
        } else {
            TicketVerificationResponse(
                valid = false,
                status = STATUS_INVALID,
                message = getString(R.string.msg_invalid_ticket),
                ticketNumber = ticketCode,
                alreadyBoarded = false
            )
        }
    }

    private fun showVerificationModal(response: TicketVerificationResponse) {
        val dialogView = layoutInflater.inflate(R.layout.dialog_verification_result, null)
        val dialog = AlertDialog.Builder(this)
            .setView(dialogView)
            .setCancelable(false)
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
            STATUS_VALID -> {
                ivResultIcon.setImageResource(R.drawable.ic_check_circle)
                tvResultTitle.text = "Valid Ticket — Marked Scanned"
                tvResultTitle.setTextColor(ContextCompat.getColor(this, R.color.brand_teal))
                tvResultMessage.text = response.message
                btnConfirmBoarding.visibility = View.VISIBLE
                btnConfirmBoarding.text = "Done (Status: Scanned)"
                btnCloseModal.text = getString(R.string.action_scan_next)
            }
            STATUS_ALREADY_BOARDED -> {
                ivResultIcon.setImageResource(R.drawable.ic_warning_circle)
                tvResultTitle.text = "Already Scanned — Entry Denied"
                tvResultTitle.setTextColor(ContextCompat.getColor(this, R.color.brand_coral))
                tvResultMessage.text = response.message
                btnConfirmBoarding.visibility = View.GONE
                btnCloseModal.text = getString(R.string.action_scan_next)
            }
            else -> {
                ivResultIcon.setImageResource(R.drawable.ic_error_circle)
                tvResultTitle.text = getString(R.string.title_invalid_ticket)
                tvResultTitle.setTextColor(ContextCompat.getColor(this, R.color.danger_red))
                tvResultMessage.text = response.message
                btnConfirmBoarding.visibility = View.GONE
                btnCloseModal.text = getString(R.string.action_scan_next)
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

        btnConfirmBoarding.setOnClickListener {
            confirmBoarding(response.ticketNumber)
            dialog.dismiss()
        }

        btnCloseModal.setOnClickListener {
            dialog.dismiss()
            isProcessingScan = false
        }

        dialog.show()
    }

    private fun confirmBoarding(ticketNumber: String) {
        val resultIntent = Intent().apply {
            putExtra(EXTRA_BOARDED_TICKET, ticketNumber)
        }
        setResult(RESULT_OK, resultIntent)

        // Update local passenger list item
        val idx = passengersList.indexOfFirst { it.ticketNumber.equals(ticketNumber, ignoreCase = true) }
        if (idx != -1) {
            passengersList[idx] = passengersList[idx].copy(isBoarded = true)
        }

        Toast.makeText(
            this,
            getString(R.string.status_boarded) + ": " + ticketNumber,
            Toast.LENGTH_SHORT
        ).show()

        isProcessingScan = false
    }

    private fun hideKeyboard() {
        val view = currentFocus
        if (view != null) {
            val imm = getSystemService(INPUT_METHOD_SERVICE) as InputMethodManager
            imm.hideSoftInputFromWindow(view.windowToken, 0)
        }
    }

    override fun onDestroy() {
        super.onDestroy()
        cameraExecutor.shutdown()
    }

    companion object {
        const val EXTRA_TRIP_ID = "extra_trip_id"
        const val EXTRA_PASSENGERS_JSON = "extra_passengers_json"
        const val EXTRA_BOARDED_TICKET = "extra_boarded_ticket"

        const val STATUS_VALID = "VALID"
        const val STATUS_ALREADY_BOARDED = "ALREADY_BOARDED"
        const val STATUS_INVALID = "INVALID"
    }
}

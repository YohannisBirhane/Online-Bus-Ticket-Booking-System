package com.busbooking.mobile

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.net.Uri
import android.os.Bundle
import android.util.Base64
import android.view.View
import android.widget.ImageView
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.widget.doAfterTextChanged
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.UserRepository
import com.busbooking.mobile.model.ChangePasswordRequest
import com.busbooking.mobile.model.UpdateUserProfileRequest
import com.google.android.material.button.MaterialButton
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout
import java.io.ByteArrayOutputStream
import java.io.IOException
import kotlinx.coroutines.launch

class ProfileActivity : AppCompatActivity() {
    private val userRepository = UserRepository()
    private var userId: String? = null
    private var roleName: String = ""
    private var profileImage: String? = null

    private val photoPicker = registerForActivityResult(ActivityResultContracts.GetContent()) { uri ->
        if (uri != null) {
            try {
                profileImage = encodeProfileImage(uri)
                displayProfileImage(profileImage)
                updatePhotoButtons()
            } catch (exception: IOException) {
                showMessage(getString(R.string.profile_photo_error))
            } catch (exception: IllegalArgumentException) {
                showMessage(getString(R.string.profile_photo_error))
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_profile)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.profileRoot)) { v, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        userId = intent.getStringExtra(DashboardActivity.EXTRA_USER_ID)
        roleName = intent.getStringExtra(DashboardActivity.EXTRA_ROLE_NAME).orEmpty()
        if (userId.isNullOrBlank()) {
            showMessage(getString(R.string.profile_load_error))
            finish()
            return
        }

        findViewById<TextView>(R.id.tvProfileRoleBadge).text =
            roleName.replaceFirstChar { it.uppercase() }
        findViewById<MaterialButton>(R.id.btnSaveProfile).isEnabled = false

        val isDriver = roleName.equals("driver", ignoreCase = true)
        if (isDriver) {
            findViewById<View>(R.id.photoActionRow).visibility = View.GONE
            findViewById<View>(R.id.tvDriverPhotoNote).visibility = View.VISIBLE
        }

        findViewById<MaterialButton>(R.id.btnChooseProfilePhoto).setOnClickListener {
            photoPicker.launch("image/*")
        }
        findViewById<MaterialButton>(R.id.btnRemoveProfilePhoto).setOnClickListener {
            profileImage = null
            displayProfileImage(null)
            updatePhotoButtons()
        }
        findViewById<MaterialButton>(R.id.btnSaveProfile).setOnClickListener { saveProfile() }
        findViewById<MaterialButton>(R.id.btnChangePassword).setOnClickListener { changePassword() }
        findViewById<MaterialButton>(R.id.btnProfileDone).setOnClickListener {
            setResult(RESULT_OK)
            finish()
        }

        clearErrorsOnEdit()
        loadProfile()
    }

    private fun clearErrorsOnEdit() {
        listOf(
            R.id.etProfileFullName to R.id.tilProfileFullName,
            R.id.etProfileEmail to R.id.tilProfileEmail,
            R.id.etProfilePhone to R.id.tilProfilePhone,
            R.id.etProfileCurrentPassword to R.id.tilProfileCurrentPassword,
            R.id.etPasswordCurrent to R.id.tilPasswordCurrent,
            R.id.etPasswordNew to R.id.tilPasswordNew,
            R.id.etPasswordConfirm to R.id.tilPasswordConfirm
        ).forEach { (editId, layoutId) ->
            findViewById<TextInputEditText>(editId).doAfterTextChanged {
                findViewById<TextInputLayout>(layoutId).error = null
            }
        }
    }

    private fun updatePhotoButtons() {
        val isDriver = roleName.equals("driver", ignoreCase = true)
        if (isDriver) return
        findViewById<View>(R.id.btnRemoveProfilePhoto).visibility =
            if (profileImage.isNullOrBlank()) View.GONE else View.VISIBLE
    }

    private fun loadProfile() {
        val id = userId ?: return
        lifecycleScope.launch {
            userRepository.getProfile(id)
                .onSuccess { profile ->
                    roleName = profile.roleName
                    findViewById<TextView>(R.id.tvProfileRoleBadge).text = profile.roleName
                    findViewById<TextInputEditText>(R.id.etProfileFullName).setText(profile.fullName)
                    findViewById<TextInputEditText>(R.id.etProfileEmail).setText(profile.email)
                    findViewById<TextInputEditText>(R.id.etProfilePhone).setText(profile.phoneNumber)
                    profileImage = profile.profileImage
                    displayProfileImage(profileImage)
                    updatePhotoButtons()

                    val assignment = profile.driverAssignment
                    if (assignment != null) {
                        findViewById<View>(R.id.cardDriverInfo).visibility = View.VISIBLE
                        val busLabel = assignment.busName?.takeIf(String::isNotBlank)
                            ?: assignment.busPlateNumber
                        findViewById<TextView>(R.id.tvDriverAssignmentProfile).text =
                            "Route: ${assignment.origin} → ${assignment.destination}\n" +
                                "Bus: $busLabel (${assignment.busPlateNumber}) · ${assignment.busLevel}\n" +
                                "Seat Capacity: ${assignment.seatCapacity} seats\n" +
                                "Fare per Seat: ETB ${"%.2f".format(assignment.pricePerSeat)}\n" +
                                "License: ${assignment.licenseNumber} (Expires: ${assignment.licenseExpiry?.take(10) ?: "N/A"})"
                    }

                    findViewById<MaterialButton>(R.id.btnSaveProfile).isEnabled = true
                }
                .onFailure { showMessage(it.localizedMessage ?: getString(R.string.profile_load_error)) }
        }
    }

    private fun saveProfile() {
        val id = userId ?: return
        val fullName = findViewById<TextInputEditText>(R.id.etProfileFullName).text?.toString()?.trim().orEmpty()
        val email = findViewById<TextInputEditText>(R.id.etProfileEmail).text?.toString()?.trim().orEmpty()
        val phone = findViewById<TextInputEditText>(R.id.etProfilePhone).text?.toString()?.trim().orEmpty()
        val currentPassword =
            findViewById<TextInputEditText>(R.id.etProfileCurrentPassword).text?.toString().orEmpty()

        var hasError = false
        if (fullName.length < 2) {
            findViewById<TextInputLayout>(R.id.tilProfileFullName).error = "Enter at least 2 characters."
            hasError = true
        }
        if (email.isBlank() || !email.contains("@")) {
            findViewById<TextInputLayout>(R.id.tilProfileEmail).error = "Enter a valid email."
            hasError = true
        }
        if (phone.isBlank()) {
            findViewById<TextInputLayout>(R.id.tilProfilePhone).error = "Enter a valid phone number."
            hasError = true
        }
        if (currentPassword.isBlank()) {
            findViewById<TextInputLayout>(R.id.tilProfileCurrentPassword).error = "Required to save changes."
            hasError = true
        }
        if (hasError) return

        val button = findViewById<MaterialButton>(R.id.btnSaveProfile)
        button.isEnabled = false
        lifecycleScope.launch {
            userRepository.updateProfile(
                id,
                UpdateUserProfileRequest(fullName, email, phone, profileImage, currentPassword)
            ).onSuccess { updated ->
                findViewById<TextInputEditText>(R.id.etProfilePhone).setText(updated.phoneNumber)
                findViewById<TextInputEditText>(R.id.etProfileCurrentPassword).text?.clear()
                profileImage = updated.profileImage
                displayProfileImage(profileImage)
                updatePhotoButtons()
                setResult(RESULT_OK)
                showMessage(getString(R.string.profile_saved))
            }.onFailure {
                showMessage(it.localizedMessage ?: getString(R.string.profile_save_error))
            }
            button.isEnabled = true
        }
    }

    private fun changePassword() {
        val id = userId ?: return
        val currentPassword = findViewById<TextInputEditText>(R.id.etPasswordCurrent).text?.toString().orEmpty()
        val newPassword = findViewById<TextInputEditText>(R.id.etPasswordNew).text?.toString().orEmpty()
        val confirmation = findViewById<TextInputEditText>(R.id.etPasswordConfirm).text?.toString().orEmpty()

        var hasError = false
        if (currentPassword.isBlank()) {
            findViewById<TextInputLayout>(R.id.tilPasswordCurrent).error = "Enter current password."
            hasError = true
        }
        if (newPassword.length < 8 || !newPassword.any(Char::isLetter) || !newPassword.any(Char::isDigit)) {
            findViewById<TextInputLayout>(R.id.tilPasswordNew).error = getString(R.string.password_guidance)
            hasError = true
        }
        if (newPassword != confirmation) {
            findViewById<TextInputLayout>(R.id.tilPasswordConfirm).error = getString(R.string.passwords_do_not_match)
            hasError = true
        }
        if (hasError) return

        val button = findViewById<MaterialButton>(R.id.btnChangePassword)
        button.isEnabled = false
        lifecycleScope.launch {
            userRepository.changePassword(id, ChangePasswordRequest(currentPassword, newPassword))
                .onSuccess {
                    findViewById<TextInputEditText>(R.id.etPasswordCurrent).text?.clear()
                    findViewById<TextInputEditText>(R.id.etPasswordNew).text?.clear()
                    findViewById<TextInputEditText>(R.id.etPasswordConfirm).text?.clear()
                    showMessage(getString(R.string.profile_password_changed))
                }
                .onFailure { showMessage(it.localizedMessage ?: getString(R.string.profile_password_error)) }
            button.isEnabled = true
        }
    }

    @Throws(IOException::class)
    private fun encodeProfileImage(uri: Uri): String {
        val bounds = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        contentResolver.openInputStream(uri)?.use { BitmapFactory.decodeStream(it, null, bounds) }
            ?: throw IOException("The selected picture could not be opened.")
        if (bounds.outWidth <= 0 || bounds.outHeight <= 0) {
            throw IOException("The selected picture is not a supported image.")
        }

        val sampleSize = maxOf(1, maxOf(bounds.outWidth, bounds.outHeight) / 1000)
        val options = BitmapFactory.Options().apply { inSampleSize = sampleSize }
        var bitmap = contentResolver.openInputStream(uri)?.use {
            BitmapFactory.decodeStream(it, null, options)
        } ?: throw IOException("The selected picture could not be decoded.")

        var encoded: ByteArray
        do {
            val output = ByteArrayOutputStream()
            if (!bitmap.compress(Bitmap.CompressFormat.JPEG, 82, output)) {
                throw IOException("The selected picture could not be compressed.")
            }
            encoded = output.toByteArray()
            if (encoded.size > MAX_PROFILE_IMAGE_BYTES) {
                val scaled = Bitmap.createScaledBitmap(
                    bitmap,
                    maxOf(1, bitmap.width * 3 / 4),
                    maxOf(1, bitmap.height * 3 / 4),
                    true
                )
                if (scaled !== bitmap) bitmap.recycle()
                bitmap = scaled
            }
        } while (encoded.size > MAX_PROFILE_IMAGE_BYTES && bitmap.width > 200 && bitmap.height > 200)

        if (encoded.size > MAX_PROFILE_IMAGE_BYTES) {
            throw IOException("Choose a smaller profile picture.")
        }
        return "data:image/jpeg;base64," + Base64.encodeToString(encoded, Base64.NO_WRAP)
    }

    private fun displayProfileImage(value: String?) {
        val imageView = findViewById<ImageView>(R.id.profilePhoto)
        if (value.isNullOrBlank()) {
            imageView.setImageResource(R.drawable.app_logo)
            return
        }

        val encoded = value.substringAfter(',', "")
        if (encoded.isBlank()) {
            imageView.setImageResource(R.drawable.app_logo)
            return
        }
        val imageBytes = Base64.decode(encoded, Base64.DEFAULT)
        val decoded = BitmapFactory.decodeByteArray(imageBytes, 0, imageBytes.size)
        if (decoded != null) {
            imageView.setImageBitmap(decoded)
        } else {
            imageView.setImageResource(R.drawable.app_logo)
        }
    }

    private fun showMessage(message: String) {
        val root = findViewById<View>(R.id.profileRoot) ?: return
        Snackbar.make(root, message, Snackbar.LENGTH_LONG).show()
    }

    companion object {
        private const val MAX_PROFILE_IMAGE_BYTES = 450_000
    }
}

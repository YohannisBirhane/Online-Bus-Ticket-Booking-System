package com.busbooking.mobile

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.net.Uri
import android.os.Bundle
import android.util.Base64
import android.view.View
import android.widget.ImageView
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.UserRepository
import com.busbooking.mobile.model.ChangePasswordRequest
import com.busbooking.mobile.model.UpdateUserProfileRequest
import com.google.android.material.button.MaterialButton
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import java.io.ByteArrayOutputStream
import java.io.IOException
import kotlinx.coroutines.launch

class ProfileActivity : AppCompatActivity() {
    private val userRepository = UserRepository()
    private var userId: String? = null
    private var profileImage: String? = null

    private val photoPicker = registerForActivityResult(ActivityResultContracts.GetContent()) { uri ->
        if (uri != null) {
            try {
                profileImage = encodeProfileImage(uri)
                displayProfileImage(profileImage)
            } catch (exception: IOException) {
                showMessage(getString(R.string.profile_photo_error))
            } catch (exception: IllegalArgumentException) {
                showMessage(getString(R.string.profile_photo_error))
            }
        }
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_profile)

        userId = intent.getStringExtra(DashboardActivity.EXTRA_USER_ID)
        if (userId.isNullOrBlank()) {
            showMessage(getString(R.string.profile_load_error))
            finish()
            return
        }
        findViewById<MaterialButton>(R.id.btnSaveProfile).isEnabled = false
        if (intent.getStringExtra(DashboardActivity.EXTRA_ROLE_NAME)
                .equals("driver", ignoreCase = true)
        ) {
            findViewById<MaterialButton>(R.id.btnChooseProfilePhoto).visibility = View.GONE
        }

        findViewById<MaterialButton>(R.id.btnChooseProfilePhoto).setOnClickListener {
            photoPicker.launch("image/*")
        }
        findViewById<MaterialButton>(R.id.btnSaveProfile).setOnClickListener { saveProfile() }
        findViewById<MaterialButton>(R.id.btnChangePassword).setOnClickListener { changePassword() }
        findViewById<MaterialButton>(R.id.btnProfileDone).setOnClickListener {
            setResult(RESULT_OK)
            finish()
        }
        loadProfile()
    }

    private fun loadProfile() {
        val id = userId ?: return
        lifecycleScope.launch {
            userRepository.getProfile(id)
                .onSuccess { profile ->
                    findViewById<TextInputEditText>(R.id.etProfileFullName).setText(profile.fullName)
                    findViewById<TextInputEditText>(R.id.etProfileEmail).setText(profile.email)
                    findViewById<TextInputEditText>(R.id.etProfilePhone).setText(profile.phoneNumber)
                    profileImage = profile.profileImage
                    displayProfileImage(profileImage)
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

        if (fullName.length < 2 || email.isBlank() || phone.isBlank() || currentPassword.isBlank()) {
            showMessage(getString(R.string.profile_required_fields))
            return
        }

        val button = findViewById<MaterialButton>(R.id.btnSaveProfile)
        button.isEnabled = false
        lifecycleScope.launch {
            userRepository.updateProfile(
                id,
                UpdateUserProfileRequest(fullName, email, phone, profileImage, currentPassword)
            ).onSuccess {
                findViewById<TextInputEditText>(R.id.etProfileCurrentPassword).text?.clear()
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
        if (currentPassword.isBlank() || newPassword.isBlank() || confirmation.isBlank()) {
            showMessage(getString(R.string.profile_password_required))
            return
        }
        if (newPassword != confirmation) {
            showMessage(getString(R.string.passwords_do_not_match))
            return
        }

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

        val sampleSize = maxOf(1, maxOf(bounds.outWidth, bounds.outHeight) / 1200)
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
        } while (encoded.size > MAX_PROFILE_IMAGE_BYTES && bitmap.width > 240 && bitmap.height > 240)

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
        val imageBytes = Base64.decode(encoded, Base64.DEFAULT)
        imageView.setImageBitmap(BitmapFactory.decodeByteArray(imageBytes, 0, imageBytes.size))
    }

    private fun showMessage(message: String) {
        val root = findViewById<View>(R.id.profileRoot) ?: return
        Snackbar.make(root, message, Snackbar.LENGTH_LONG).show()
    }

    companion object {
        private const val MAX_PROFILE_IMAGE_BYTES = 450_000
    }
}

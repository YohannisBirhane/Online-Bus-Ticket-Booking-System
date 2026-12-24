package com.busbooking.mobile

import android.os.Bundle
import android.view.View
import android.widget.ProgressBar
import android.widget.Toast
import androidx.activity.enableEdgeToEdge
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.UserRepository
import com.busbooking.mobile.security.SecurityUtils
import com.busbooking.mobile.ui.base.BaseNetworkActivity
import com.google.android.material.button.MaterialButton
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import kotlinx.coroutines.launch

class ForgotPasswordActivity : BaseNetworkActivity() {

    companion object {
        const val EXTRA_EMAIL = "extra_email"
    }

    private val userRepository = UserRepository()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_forgot_password)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.forgotPasswordRoot)) { v, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        val etEmail = findViewById<TextInputEditText>(R.id.etResetEmail)
        intent.getStringExtra(EXTRA_EMAIL)?.takeIf { it.isNotBlank() }?.let {
            etEmail.setText(it)
        }

        val codeSection = findViewById<View>(R.id.layoutResetCodeSection)
        val btnToggleHaveCode = findViewById<MaterialButton>(R.id.btnToggleHaveCode)

        btnToggleHaveCode.setOnClickListener {
            codeSection.visibility = View.VISIBLE
            btnToggleHaveCode.visibility = View.GONE
        }

        findViewById<MaterialButton>(R.id.btnSendResetCode).setOnClickListener {
            sendResetCode()
        }

        findViewById<MaterialButton>(R.id.btnConfirmResetPassword).setOnClickListener {
            confirmResetPassword()
        }

        findViewById<MaterialButton>(R.id.btnBackToLogin).setOnClickListener {
            finish()
        }
    }

    private fun sendResetCode() {
        val email = SecurityUtils.sanitizeInput(
            findViewById<TextInputEditText>(R.id.etResetEmail).text?.toString().orEmpty()
        )
        if (email.isBlank() || !android.util.Patterns.EMAIL_ADDRESS.matcher(email).matches()) {
            Snackbar.make(findViewById(R.id.forgotPasswordRoot), "Enter a valid email address.", Snackbar.LENGTH_LONG).show()
            return
        }

        val sendBtn = findViewById<MaterialButton>(R.id.btnSendResetCode)
        val progress = findViewById<ProgressBar>(R.id.resetProgress)
        sendBtn.isEnabled = false
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            userRepository.requestPasswordReset(email)
                .onSuccess { response ->
                    findViewById<View>(R.id.layoutResetCodeSection).visibility = View.VISIBLE
                    findViewById<View>(R.id.btnToggleHaveCode).visibility = View.GONE
                    Snackbar.make(findViewById(R.id.forgotPasswordRoot), response.message, Snackbar.LENGTH_LONG).show()
                }
                .onFailure { error ->
                    Snackbar.make(
                        findViewById(R.id.forgotPasswordRoot),
                        error.localizedMessage ?: getString(R.string.request_failed),
                        Snackbar.LENGTH_LONG
                    ).show()
                }
            progress.visibility = View.GONE
            sendBtn.isEnabled = true
        }
    }

    private fun confirmResetPassword() {
        val email = SecurityUtils.sanitizeInput(
            findViewById<TextInputEditText>(R.id.etResetEmail).text?.toString().orEmpty()
        )
        val code = SecurityUtils.sanitizeInput(
            findViewById<TextInputEditText>(R.id.etResetCode).text?.toString().orEmpty()
        )
        val newPassword = findViewById<TextInputEditText>(R.id.etResetNewPassword).text?.toString().orEmpty()
        val confirmPassword = findViewById<TextInputEditText>(R.id.etResetConfirmPassword).text?.toString().orEmpty()

        if (code.length != 6 || !code.all(Char::isDigit)) {
            Snackbar.make(findViewById(R.id.forgotPasswordRoot), "Enter the 6-digit verification code.", Snackbar.LENGTH_LONG).show()
            return
        }
        if (newPassword.length < 8 || !newPassword.any(Char::isLetter) || !newPassword.any(Char::isDigit)) {
            Snackbar.make(findViewById(R.id.forgotPasswordRoot), getString(R.string.password_guidance), Snackbar.LENGTH_LONG).show()
            return
        }
        if (newPassword != confirmPassword) {
            Snackbar.make(findViewById(R.id.forgotPasswordRoot), "Passwords do not match.", Snackbar.LENGTH_LONG).show()
            return
        }

        val confirmBtn = findViewById<MaterialButton>(R.id.btnConfirmResetPassword)
        val progress = findViewById<ProgressBar>(R.id.resetProgress)
        confirmBtn.isEnabled = false
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            userRepository.resetPasswordWithCode(email, code, newPassword, confirmPassword)
                .onSuccess { response ->
                    Toast.makeText(this@ForgotPasswordActivity, response.message, Toast.LENGTH_LONG).show()
                    finish()
                }
                .onFailure { error ->
                    Snackbar.make(
                        findViewById(R.id.forgotPasswordRoot),
                        error.localizedMessage ?: getString(R.string.request_failed),
                        Snackbar.LENGTH_LONG
                    ).show()
                }
            progress.visibility = View.GONE
            confirmBtn.isEnabled = true
        }
    }
}

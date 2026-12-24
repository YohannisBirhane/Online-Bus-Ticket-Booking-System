package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.ProgressBar
import androidx.activity.enableEdgeToEdge
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.UserRepository
import com.busbooking.mobile.security.SecurityUtils
import com.busbooking.mobile.ui.base.BaseNetworkActivity
import com.google.android.material.button.MaterialButton
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import kotlinx.coroutines.launch

class LoginActivity : BaseNetworkActivity() {

    private val userRepository = UserRepository()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_login)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.loginRoot)) { v, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        findViewById<MaterialButton>(R.id.btnLogin).setOnClickListener {
            signIn()
        }

        findViewById<MaterialButton>(R.id.btnForgotPassword).setOnClickListener {
            val email = findViewById<TextInputEditText>(R.id.etLoginEmail).text?.toString()?.trim().orEmpty()
            val intent = Intent(this, ForgotPasswordActivity::class.java).apply {
                if (email.isNotEmpty()) putExtra(ForgotPasswordActivity.EXTRA_EMAIL, email)
            }
            startActivity(intent)
        }

        findViewById<MaterialButton>(R.id.btnOpenSignUp).setOnClickListener {
            startActivity(Intent(this, SignUpActivity::class.java))
        }
    }

    private fun signIn() {
        val emailInput = findViewById<TextInputEditText>(R.id.etLoginEmail)
        val passwordInput = findViewById<TextInputEditText>(R.id.etLoginPassword)
        val rawEmail = emailInput.text?.toString().orEmpty()
        val rawPassword = passwordInput.text?.toString().orEmpty()
        val loginButton = findViewById<MaterialButton>(R.id.btnLogin)
        val progress = findViewById<ProgressBar>(R.id.loginProgress)

        val email = SecurityUtils.sanitizeInput(rawEmail)
        val password = SecurityUtils.sanitizeInput(rawPassword)

        if (email.isBlank() || password.isBlank()) {
            Snackbar.make(findViewById(R.id.loginRoot), R.string.login_required, Snackbar.LENGTH_LONG).show()
            return
        }

        loginButton.isEnabled = false
        progress.visibility = View.VISIBLE
        lifecycleScope.launch {
            userRepository.login(email, password)
                .onSuccess { response ->
                    val returnedRole = response.role.orEmpty()

                    if (!AuthSessionStore.save(response, applicationContext)) {
                        Snackbar.make(
                            findViewById(R.id.loginRoot),
                            R.string.login_invalid_response,
                            Snackbar.LENGTH_LONG
                        ).show()
                        progress.visibility = View.GONE
                        loginButton.isEnabled = true
                        return@onSuccess
                    }

                    // Auto-detect returned role and launch corresponding dashboard
                    when (returnedRole.lowercase()) {
                        "driver" -> {
                            val intent = Intent(this@LoginActivity, DriverDashboardActivity::class.java)
                            intent.flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
                            startActivity(intent)
                            finish()
                        }
                        "passenger" -> {
                            val intent = Intent(this@LoginActivity, PassengerDashboardActivity::class.java)
                            intent.flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
                            startActivity(intent)
                            finish()
                        }
                        "lineupmanager" -> {
                            val intent = Intent(this@LoginActivity, LineupManagerDashboardActivity::class.java)
                            intent.flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
                            startActivity(intent)
                            finish()
                        }
                        "ticket officer" -> {
                            val intent = Intent(this@LoginActivity, TicketOfficerDashboardActivity::class.java)
                            intent.flags = Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_CLEAR_TASK
                            startActivity(intent)
                            finish()
                        }
                        else -> {
                            AuthSessionStore.clear(applicationContext)
                            Snackbar.make(
                                findViewById(R.id.loginRoot),
                                R.string.admin_mobile_unavailable,
                                Snackbar.LENGTH_LONG
                            ).show()
                        }
                    }
                }
                .onFailure { error ->
                    // Vulnerability protection: show sanitized anti-enumeration error
                    val errorMessage = error.localizedMessage?.takeIf(String::isNotBlank)
                        ?: SecurityUtils.GENERIC_LOGIN_ERROR
                    Snackbar.make(
                        findViewById(R.id.loginRoot),
                        errorMessage,
                        Snackbar.LENGTH_LONG
                    ).show()
                }
            progress.visibility = View.GONE
            loginButton.isEnabled = true
        }
    }
}

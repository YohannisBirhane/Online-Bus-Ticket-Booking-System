package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.ProgressBar
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.google.android.material.button.MaterialButton
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import kotlinx.coroutines.launch

class LoginActivity : AppCompatActivity() {

    companion object {
        const val EXTRA_TARGET_ROLE = "extra_target_role"
    }

    private val bookingRepository = BookingRepository()
    private var targetRole: String = "Passenger"

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_login)

        targetRole = intent.getStringExtra(EXTRA_TARGET_ROLE) ?: "Passenger"

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.loginRoot)) { v, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        val headerText = findViewById<TextView>(R.id.tvLoginRoleHeader)
        val subtitleText = findViewById<TextView>(R.id.tvLoginRoleSubtitle)
        val signupLayout = findViewById<View>(R.id.layoutPassengerSignup)

        if (targetRole.equals("Driver", ignoreCase = true)) {
            headerText.text = "Driver Login"
            subtitleText.text = "Sign in to access your assigned bus and route management"
            signupLayout.visibility = View.GONE
        } else if (targetRole.equals("LineupManager", ignoreCase = true)) {
            headerText.text = "Lineup Manager Login"
            subtitleText.text = "Sign in to manage station arrivals and driver route lineups"
            signupLayout.visibility = View.GONE
        } else {
            headerText.text = "Passenger Login"
            subtitleText.text = "Sign in to search trips and book tickets starting from Debre Berhan"
            signupLayout.visibility = View.VISIBLE
        }

        findViewById<MaterialButton>(R.id.btnLogin).setOnClickListener {
            signIn()
        }

        findViewById<MaterialButton>(R.id.btnOpenSignUp).setOnClickListener {
            startActivity(Intent(this, SignUpActivity::class.java))
        }
    }

    private fun signIn() {
        val emailInput = findViewById<TextInputEditText>(R.id.etLoginEmail)
        val passwordInput = findViewById<TextInputEditText>(R.id.etLoginPassword)
        val email = emailInput.text?.toString()?.trim().orEmpty()
        val password = passwordInput.text?.toString().orEmpty()
        val loginButton = findViewById<MaterialButton>(R.id.btnLogin)
        val progress = findViewById<ProgressBar>(R.id.loginProgress)

        if (email.isBlank() || password.isBlank()) {
            Snackbar.make(findViewById(R.id.loginRoot), R.string.login_required, Snackbar.LENGTH_LONG).show()
            return
        }

        loginButton.isEnabled = false
        progress.visibility = View.VISIBLE
        lifecycleScope.launch {
            bookingRepository.login(email, password)
                .onSuccess { response ->
                    val returnedRole = response.role.orEmpty()
                    if (!returnedRole.equals(targetRole, ignoreCase = true)) {
                        Snackbar.make(
                            findViewById(R.id.loginRoot),
                            "This login is for $targetRole accounts only. You logged in as a $returnedRole.",
                            Snackbar.LENGTH_LONG
                        ).show()
                        progress.visibility = View.GONE
                        loginButton.isEnabled = true
                        return@onSuccess
                    }

                    if (!AuthSessionStore.save(response)) {
                        Snackbar.make(
                            findViewById(R.id.loginRoot),
                            R.string.login_invalid_response,
                            Snackbar.LENGTH_LONG
                        ).show()
                        progress.visibility = View.GONE
                        loginButton.isEnabled = true
                        return@onSuccess
                    }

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
                        else -> {
                            AuthSessionStore.clear()
                            Snackbar.make(
                                findViewById(R.id.loginRoot),
                                R.string.admin_mobile_unavailable,
                                Snackbar.LENGTH_LONG
                            ).show()
                        }
                    }
                }
                .onFailure { error ->
                    Snackbar.make(
                        findViewById(R.id.loginRoot),
                        error.localizedMessage ?: getString(R.string.login_failed),
                        Snackbar.LENGTH_LONG
                    ).show()
                }
            progress.visibility = View.GONE
            loginButton.isEnabled = true
        }
    }
}

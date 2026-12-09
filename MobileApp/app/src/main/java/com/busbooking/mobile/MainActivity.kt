package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.ProgressBar
import androidx.activity.enableEdgeToEdge
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.widget.doAfterTextChanged
import androidx.lifecycle.lifecycleScope
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.busbooking.mobile.viewmodel.LoginField
import com.busbooking.mobile.viewmodel.LoginFormValidator
import com.google.android.material.button.MaterialButton
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout
import kotlinx.coroutines.launch

class MainActivity : AppCompatActivity() {

    private val bookingRepository = BookingRepository()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_main)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.main)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        val emailLayout = findViewById<TextInputLayout>(R.id.tilLoginEmail)
        val passwordLayout = findViewById<TextInputLayout>(R.id.tilLoginPassword)
        findViewById<TextInputEditText>(R.id.etLoginEmail).doAfterTextChanged {
            emailLayout.error = null
        }
        findViewById<TextInputEditText>(R.id.etLoginPassword).doAfterTextChanged {
            passwordLayout.error = null
        }

        findViewById<MaterialButton>(R.id.btnLogin).setOnClickListener {
            signIn()
        }

        findViewById<MaterialButton>(R.id.btnOpenSignUp).setOnClickListener {
            startActivity(Intent(this, SignUpActivity::class.java))
        }
    }

    private fun signIn() {
        val email = findViewById<TextInputEditText>(R.id.etLoginEmail).text?.toString()?.trim().orEmpty()
        val password = findViewById<TextInputEditText>(R.id.etLoginPassword).text?.toString().orEmpty()
        val fieldErrors = LoginFormValidator.validate(email, password)
        if (fieldErrors.isNotEmpty()) {
            showFieldErrors(fieldErrors)
            return
        }

        val loginButton = findViewById<MaterialButton>(R.id.btnLogin)
        val progress = findViewById<ProgressBar>(R.id.loginProgress)
        loginButton.isEnabled = false
        progress.visibility = View.VISIBLE

        lifecycleScope.launch {
            bookingRepository.login(email.lowercase(), password)
                .onSuccess { response ->
                    if (!AuthSessionStore.save(response)) {
                        Snackbar.make(
                            findViewById(R.id.main),
                            R.string.login_invalid_response,
                            Snackbar.LENGTH_LONG
                        ).show()
                        return@onSuccess
                    }

                    when (response.role?.lowercase()) {
                        "driver" -> {
                            startActivity(Intent(this@MainActivity, DriverDashboardActivity::class.java))
                            finish()
                        }
                        "passenger" -> {
                            startActivity(Intent(this@MainActivity, PassengerDashboardActivity::class.java))
                            finish()
                        }
                        else -> {
                            AuthSessionStore.clear()
                            Snackbar.make(
                                findViewById(R.id.main),
                                R.string.admin_mobile_unavailable,
                                Snackbar.LENGTH_LONG
                            ).show()
                        }
                    }
                }
                .onFailure { error ->
                    Snackbar.make(
                        findViewById(R.id.main),
                        error.localizedMessage ?: getString(R.string.login_failed),
                        Snackbar.LENGTH_LONG
                    ).show()
                }
            progress.visibility = View.GONE
            loginButton.isEnabled = true
        }
    }

    private fun showFieldErrors(errors: Map<LoginField, String>) {
        val targets = mapOf(
            LoginField.EMAIL to R.id.tilLoginEmail,
            LoginField.PASSWORD to R.id.tilLoginPassword
        )
        errors.forEach { (field, message) ->
            findViewById<TextInputLayout>(targets.getValue(field)).error = message
        }
        errors.keys.firstOrNull()?.let { field ->
            findViewById<TextInputLayout>(targets.getValue(field)).requestFocus()
        }
    }
}

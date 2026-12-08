package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import android.view.View
<<<<<<< Updated upstream
import android.widget.ProgressBar
=======
import androidx.lifecycle.lifecycleScope
>>>>>>> Stashed changes
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
<<<<<<< Updated upstream
import androidx.core.widget.doAfterTextChanged
import com.busbooking.mobile.viewmodel.LoginField
import com.busbooking.mobile.viewmodel.LoginState
import com.busbooking.mobile.viewmodel.LoginViewModel
import com.google.android.material.button.MaterialButton
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout

class MainActivity : AppCompatActivity() {
    private val viewModel: LoginViewModel by viewModels()
=======
import com.busbooking.mobile.data.AuthSessionStore
import com.busbooking.mobile.data.BookingRepository
import com.google.android.material.button.MaterialButton
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import kotlinx.coroutines.launch

class MainActivity : AppCompatActivity() {
    private val bookingRepository = BookingRepository()
>>>>>>> Stashed changes

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_main)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.main)) { v, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

<<<<<<< Updated upstream
        findViewById<TextInputEditText>(R.id.etLoginEmail).doAfterTextChanged {
            findViewById<TextInputLayout>(R.id.tilLoginEmail).error = null
        }
        findViewById<TextInputEditText>(R.id.etLoginPassword).doAfterTextChanged {
            findViewById<TextInputLayout>(R.id.tilLoginPassword).error = null
        }

        findViewById<MaterialButton>(R.id.btnLogin).setOnClickListener {
            viewModel.login(
                email = findViewById<TextInputEditText>(R.id.etLoginEmail).text?.toString().orEmpty(),
                password = findViewById<TextInputEditText>(R.id.etLoginPassword).text?.toString().orEmpty()
            )
=======
        findViewById<MaterialButton>(R.id.btnLogin).setOnClickListener {
            signIn()
>>>>>>> Stashed changes
        }

        findViewById<MaterialButton>(R.id.btnOpenSignUp).setOnClickListener {
            startActivity(Intent(this, SignUpActivity::class.java))
        }

        observeLoginState()
    }

    private fun observeLoginState() {
        val progressBar = findViewById<ProgressBar>(R.id.loginProgressBar)
        val loginButton = findViewById<MaterialButton>(R.id.btnLogin)

        viewModel.loginState.observe(this) { state ->
            progressBar.visibility = if (state is LoginState.Loading) View.VISIBLE else View.GONE
            loginButton.isEnabled = state !is LoginState.Loading

            when (state) {
                is LoginState.Idle, is LoginState.Loading -> Unit
                is LoginState.Invalid -> showFieldErrors(state.fieldErrors)
                is LoginState.Error -> Snackbar.make(
                    findViewById(R.id.main),
                    state.message,
                    Snackbar.LENGTH_LONG
                ).show()
                is LoginState.Success -> {
                    val dashboard = Intent(this, DashboardActivity::class.java)
                        .putExtra(DashboardActivity.EXTRA_FULL_NAME, state.response.fullName.orEmpty())
                        .putExtra(DashboardActivity.EXTRA_ROLE_NAME, state.response.roleName.orEmpty())
                    startActivity(dashboard)
                    finish()
                }
            }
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

    private fun signIn() {
        val emailInput = findViewById<TextInputEditText>(R.id.etLoginEmail)
        val passwordInput = findViewById<TextInputEditText>(R.id.etLoginPassword)
        val email = emailInput.text?.toString()?.trim().orEmpty()
        val password = passwordInput.text?.toString().orEmpty()
        val loginButton = findViewById<MaterialButton>(R.id.btnLogin)
        val progress = findViewById<View>(R.id.loginProgress)

        if (email.isBlank() || password.isBlank()) {
            Snackbar.make(findViewById(R.id.main), R.string.login_required, Snackbar.LENGTH_LONG).show()
            return
        }

        loginButton.isEnabled = false
        progress.visibility = View.VISIBLE
        lifecycleScope.launch {
            bookingRepository.login(email, password)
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
                        "driver" -> startActivity(Intent(this@MainActivity, DriverDashboardActivity::class.java))
                        "passenger" -> startActivity(
                            Intent(this@MainActivity, PassengerDashboardActivity::class.java)
                        )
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
}

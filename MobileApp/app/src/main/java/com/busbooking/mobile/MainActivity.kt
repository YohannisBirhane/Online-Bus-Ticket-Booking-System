package com.busbooking.mobile

import android.content.Intent
import android.os.Bundle
import android.view.View
import android.widget.ProgressBar
import android.widget.TextView
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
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

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContentView(R.layout.activity_main)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.main)) { v, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        val expectedRole = intent.getStringExtra(EXTRA_EXPECTED_ROLE)
        if (expectedRole == null ||
            (expectedRole != ROLE_PASSENGER && expectedRole != ROLE_DRIVER)
        ) {
            finish()
            return
        }
        val roleLabel = if (expectedRole == ROLE_DRIVER) "Driver" else "Passenger"
        findViewById<TextView>(R.id.tvLoginTitle).text = getString(R.string.role_login_title, roleLabel)
        findViewById<TextView>(R.id.tvLoginSubtitle).text = getString(R.string.role_login_subtitle, roleLabel)
        findViewById<View>(R.id.tvNoAccountPrompt).visibility =
            if (expectedRole == ROLE_PASSENGER) View.VISIBLE else View.GONE
        findViewById<MaterialButton>(R.id.btnOpenSignUp).visibility =
            if (expectedRole == ROLE_PASSENGER) View.VISIBLE else View.GONE

        findViewById<TextInputEditText>(R.id.etLoginEmail).doAfterTextChanged {
            findViewById<TextInputLayout>(R.id.tilLoginEmail).error = null
        }
        findViewById<TextInputEditText>(R.id.etLoginPassword).doAfterTextChanged {
            findViewById<TextInputLayout>(R.id.tilLoginPassword).error = null
        }

        findViewById<MaterialButton>(R.id.btnLogin).setOnClickListener {
            viewModel.login(
                email = findViewById<TextInputEditText>(R.id.etLoginEmail).text?.toString().orEmpty(),
                password = findViewById<TextInputEditText>(R.id.etLoginPassword).text?.toString().orEmpty(),
                roleName = expectedRole
            )
        }

        findViewById<MaterialButton>(R.id.btnOpenSignUp).setOnClickListener {
            startActivity(Intent(this, SignUpActivity::class.java))
        }

        observeLoginState()
    }

    private fun observeLoginState() {
        val expectedRole = intent.getStringExtra(EXTRA_EXPECTED_ROLE).orEmpty()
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
                    if (!state.response.roleName.equals(expectedRole, ignoreCase = true)) {
                        Snackbar.make(
                            findViewById(R.id.main),
                            R.string.login_wrong_role,
                            Snackbar.LENGTH_LONG
                        ).show()
                        return@observe
                    }
                    val dashboard = Intent(this, DashboardActivity::class.java)
                        .putExtra(DashboardActivity.EXTRA_USER_ID, state.response.userId)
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

    companion object {
        const val EXTRA_EXPECTED_ROLE = "com.busbooking.mobile.extra.EXPECTED_ROLE"
        const val ROLE_PASSENGER = "Passenger"
        const val ROLE_DRIVER = "Driver"
    }
}

package com.busbooking.mobile

import android.os.Bundle
import android.view.View
import android.widget.ProgressBar
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.widget.doAfterTextChanged
import androidx.core.view.WindowInsetsCompat
import com.busbooking.mobile.viewmodel.SignUpField
import com.busbooking.mobile.viewmodel.SignUpState
import com.busbooking.mobile.viewmodel.SignUpViewModel
import com.google.android.material.button.MaterialButton
import com.google.android.material.snackbar.Snackbar
import com.google.android.material.textfield.TextInputEditText
import com.google.android.material.textfield.TextInputLayout

class SignUpActivity : AppCompatActivity() {

    private val viewModel: SignUpViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_signup)

        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.signupRoot)) { view, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            view.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        setupInputErrorClearing()
        setupListeners()
        observeViewModel()
    }

    private fun setupInputErrorClearing() {
        val inputs = listOf(
            R.id.etFullName to R.id.tilFullName,
            R.id.etEmail to R.id.tilEmail,
            R.id.etPhone to R.id.tilPhone,
            R.id.etPassword to R.id.tilPassword,
            R.id.etConfirmPassword to R.id.tilConfirmPassword
        )
        inputs.forEach { (inputId, layoutId) ->
            findViewById<TextInputEditText>(inputId).doAfterTextChanged {
                findViewById<TextInputLayout>(layoutId).error = null
            }
        }
    }

    private fun setupListeners() {
        findViewById<MaterialButton>(R.id.btnSignUp).setOnClickListener {
            viewModel.registerPassenger(
                fullName = findViewById<TextInputEditText>(R.id.etFullName).text?.toString().orEmpty(),
                email = findViewById<TextInputEditText>(R.id.etEmail).text?.toString().orEmpty(),
                phone = findViewById<TextInputEditText>(R.id.etPhone).text?.toString().orEmpty(),
                password = findViewById<TextInputEditText>(R.id.etPassword).text?.toString().orEmpty(),
                confirmPassword = findViewById<TextInputEditText>(R.id.etConfirmPassword).text?.toString().orEmpty()
            )
        }

        findViewById<View>(R.id.tvLoginLink).setOnClickListener {
            finish()
        }
    }

    private fun observeViewModel() {
        val progressBar = findViewById<ProgressBar>(R.id.progressBar)
        val signUpButton = findViewById<MaterialButton>(R.id.btnSignUp)

        viewModel.signUpState.observe(this) { state ->
            progressBar.visibility = if (state is SignUpState.Loading) View.VISIBLE else View.GONE
            signUpButton.isEnabled = state !is SignUpState.Loading

            when (state) {
                is SignUpState.Idle, is SignUpState.Loading -> Unit
                is SignUpState.Invalid -> showFieldErrors(state.fieldErrors)
                is SignUpState.Success -> {
                    Snackbar.make(
                        findViewById(R.id.signupRoot),
                        state.response.message,
                        Snackbar.LENGTH_LONG
                    ).show()
                    finish()
                }
                is SignUpState.Error -> Snackbar.make(
                    findViewById(R.id.signupRoot),
                    state.message,
                    Snackbar.LENGTH_LONG
                ).show()
            }
        }
    }

    private fun showFieldErrors(errors: Map<SignUpField, String>) {
        val targets = mapOf(
            SignUpField.FULL_NAME to R.id.tilFullName,
            SignUpField.EMAIL to R.id.tilEmail,
            SignUpField.PHONE to R.id.tilPhone,
            SignUpField.PASSWORD to R.id.tilPassword,
            SignUpField.CONFIRM_PASSWORD to R.id.tilConfirmPassword
        )
        errors.forEach { (field, message) ->
            findViewById<TextInputLayout>(targets.getValue(field)).error = message
        }
        targets[errors.keys.firstOrNull()]?.let { findViewById<TextInputLayout>(it).requestFocus() }
    }
}

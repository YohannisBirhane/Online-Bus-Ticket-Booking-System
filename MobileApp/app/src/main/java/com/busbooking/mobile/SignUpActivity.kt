package com.busbooking.mobile

import android.os.Bundle
import android.view.View
import android.widget.ArrayAdapter
import android.widget.ProgressBar
import android.widget.Spinner
import android.widget.TextView
import android.widget.Toast
import androidx.activity.viewModels
import androidx.appcompat.app.AppCompatActivity
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import com.busbooking.mobile.viewmodel.SignUpState
import com.busbooking.mobile.viewmodel.SignUpViewModel
import com.google.android.material.button.MaterialButton
import com.google.android.material.textfield.TextInputEditText

class SignUpActivity : AppCompatActivity() {

    private val viewModel: SignUpViewModel by viewModels()

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_signup)

        // Edge-to-edge support matching MainActivity
        ViewCompat.setOnApplyWindowInsetsListener(findViewById(R.id.signupRoot)) { v, insets ->
            val systemBars = insets.getInsets(WindowInsetsCompat.Type.systemBars())
            v.setPadding(systemBars.left, systemBars.top, systemBars.right, systemBars.bottom)
            insets
        }

        setupGenderSpinner()
        setupListeners()
        observeViewModel()
    }

    private fun setupGenderSpinner() {
        val spinner: Spinner = findViewById(R.id.spinnerGender)
        val genders = arrayOf("Select Gender", "Male", "Female", "Other")
        val adapter = ArrayAdapter(this, android.R.layout.simple_spinner_item, genders)
        adapter.setDropDownViewResource(android.R.layout.simple_spinner_dropdown_item)
        spinner.adapter = adapter
    }

    private fun setupListeners() {
        val etFullName = findViewById<TextInputEditText>(R.id.etFullName)
        val etEmail = findViewById<TextInputEditText>(R.id.etEmail)
        val etPhone = findViewById<TextInputEditText>(R.id.etPhone)
        val spinnerGender = findViewById<Spinner>(R.id.spinnerGender)
        val etPassword = findViewById<TextInputEditText>(R.id.etPassword)
        val etConfirmPassword = findViewById<TextInputEditText>(R.id.etConfirmPassword)
        val btnSignUp = findViewById<MaterialButton>(R.id.btnSignUp)
        val tvLoginLink = findViewById<TextView>(R.id.tvLoginLink)

        btnSignUp.setOnClickListener {
            val fullName = etFullName.text.toString().trim()
            val email = etEmail.text.toString().trim()
            val phone = etPhone.text.toString().trim()
            val selectedGenderIndex = spinnerGender.selectedItemPosition
            val gender = if (selectedGenderIndex > 0) spinnerGender.selectedItem.toString() else ""
            val password = etPassword.text.toString()
            val confirmPassword = etConfirmPassword.text.toString()

            viewModel.registerPassenger(fullName, email, phone, gender, password, confirmPassword)
        }

        tvLoginLink.setOnClickListener {
            // Navigate back to login or main activity
            finish()
        }
    }

    private fun observeViewModel() {
        val progressBar = findViewById<ProgressBar>(R.id.progressBar)
        val btnSignUp = findViewById<MaterialButton>(R.id.btnSignUp)

        viewModel.signUpState.observe(this) { state ->
            when (state) {
                is SignUpState.Idle -> {
                    progressBar.visibility = View.GONE
                    btnSignUp.isEnabled = true
                }
                is SignUpState.Loading -> {
                    progressBar.visibility = View.VISIBLE
                    btnSignUp.isEnabled = false
                }
                is SignUpState.Success -> {
                    progressBar.visibility = View.GONE
                    btnSignUp.isEnabled = true
                    Toast.makeText(this, "Passenger account created successfully!", Toast.LENGTH_LONG).show()
                    finish()
                }
                is SignUpState.Error -> {
                    progressBar.visibility = View.GONE
                    btnSignUp.isEnabled = true
                    Toast.makeText(this, state.message, Toast.LENGTH_LONG).show()
                }
            }
        }
    }
}

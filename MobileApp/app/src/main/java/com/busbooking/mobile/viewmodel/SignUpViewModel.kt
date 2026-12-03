package com.busbooking.mobile.viewmodel

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.busbooking.mobile.data.UserRepository
import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.User
import kotlinx.coroutines.launch

sealed class SignUpState {
    object Idle : SignUpState()
    object Loading : SignUpState()
    data class Success(val response: SignUpResponse) : SignUpState()
    data class Error(val message: String) : SignUpState()
}

class SignUpViewModel(private val userRepository: UserRepository = UserRepository()) : ViewModel() {

    private val _signUpState = MutableLiveData<SignUpState>(SignUpState.Idle)
    val signUpState: LiveData<SignUpState> = _signUpState

    fun registerPassenger(
        fullName: String,
        email: String,
        phone: String,
        gender: String,
        pass: String,
        confirmPass: String
    ) {
        // Validation
        if (fullName.isBlank() || email.isBlank() || phone.isBlank() || gender.isBlank() || pass.isBlank()) {
            _signUpState.value = SignUpState.Error("Please fill in all required fields")
            return
        }

        if (!android.util.Patterns.EMAIL_ADDRESS.matcher(email).matches()) {
            _signUpState.value = SignUpState.Error("Please enter a valid email address")
            return
        }

        if (pass.length < 6) {
            _signUpState.value = SignUpState.Error("Password must be at least 6 characters long")
            return
        }

        if (pass != confirmPass) {
            _signUpState.value = SignUpState.Error("Passwords do not match")
            return
        }

        _signUpState.value = SignUpState.Loading

        viewModelScope.launch {
            val user = User(
                fullName = fullName,
                email = email,
                password = pass,
                phoneNumber = phone,
                gender = gender,
                role = "passenger",
                profileImage = null // Profile image is not necessary in signup; added after login
            )

            val result = userRepository.registerPassenger(user)
            if (result.isSuccess) {
                _signUpState.value = SignUpState.Success(result.getOrNull()!!)
            } else {
                val errorMsg = result.exceptionOrNull()?.localizedMessage ?: "Registration failed. Please check backend connection."
                _signUpState.value = SignUpState.Error(errorMsg)
            }
        }
    }
}

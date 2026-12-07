package com.busbooking.mobile.viewmodel

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.busbooking.mobile.data.UserRepository
import com.busbooking.mobile.model.PassengerSignUpRequest
import com.busbooking.mobile.model.SignUpResponse
import kotlinx.coroutines.launch

sealed class SignUpState {
    object Idle : SignUpState()
    object Loading : SignUpState()
    data class Success(val response: SignUpResponse) : SignUpState()
    data class Error(val message: String) : SignUpState()
    data class Invalid(val fieldErrors: Map<SignUpField, String>) : SignUpState()
}

class SignUpViewModel(private val userRepository: UserRepository = UserRepository()) : ViewModel() {

    private val _signUpState = MutableLiveData<SignUpState>(SignUpState.Idle)
    val signUpState: LiveData<SignUpState> = _signUpState

    fun registerPassenger(
        fullName: String,
        email: String,
        phone: String,
        password: String,
        confirmPassword: String
    ) {
        val fieldErrors = SignUpFormValidator.validate(
            fullName = fullName,
            email = email,
            phone = phone,
            password = password,
            confirmPassword = confirmPassword
        )
        if (fieldErrors.isNotEmpty()) {
            _signUpState.value = SignUpState.Invalid(fieldErrors)
            return
        }

        _signUpState.value = SignUpState.Loading

        viewModelScope.launch {
            val request = PassengerSignUpRequest(
                fullName = fullName.trim(),
                email = email.trim().lowercase(),
                password = password,
                phoneNumber = SignUpFormValidator.normalizePhone(phone)
            )

            userRepository.registerPassenger(request)
                .onSuccess { response ->
                    _signUpState.value = SignUpState.Success(response)
                }
                .onFailure { error ->
                    _signUpState.value = SignUpState.Error(
                        error.localizedMessage ?: "Registration failed."
                    )
            }
        }
    }
}

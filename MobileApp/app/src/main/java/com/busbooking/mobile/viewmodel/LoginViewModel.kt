package com.busbooking.mobile.viewmodel

import androidx.lifecycle.LiveData
import androidx.lifecycle.MutableLiveData
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.busbooking.mobile.data.UserRepository
import com.busbooking.mobile.model.LoginResponse
import kotlinx.coroutines.launch

sealed class LoginState {
    object Idle : LoginState()
    object Loading : LoginState()
    data class Invalid(val fieldErrors: Map<LoginField, String>) : LoginState()
    data class Success(val response: LoginResponse) : LoginState()
    data class Error(val message: String) : LoginState()
}

class LoginViewModel(private val userRepository: UserRepository = UserRepository()) : ViewModel() {

    private val _loginState = MutableLiveData<LoginState>(LoginState.Idle)
    val loginState: LiveData<LoginState> = _loginState

    fun login(email: String, password: String, roleName: String) {
        val fieldErrors = LoginFormValidator.validate(email, password)
        if (fieldErrors.isNotEmpty()) {
            _loginState.value = LoginState.Invalid(fieldErrors)
            return
        }

        _loginState.value = LoginState.Loading
        viewModelScope.launch {
            userRepository.login(email.trim().lowercase(), password, roleName)
                .onSuccess { response -> _loginState.value = LoginState.Success(response) }
                .onFailure { error ->
                    _loginState.value = LoginState.Error(
                        error.localizedMessage ?: "Login failed. Please try again."
                    )
                }
        }
    }
}

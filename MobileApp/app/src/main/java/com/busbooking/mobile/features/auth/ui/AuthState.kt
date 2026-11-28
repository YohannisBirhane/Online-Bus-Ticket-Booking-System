package com.busbooking.mobile.features.auth.ui

import com.busbooking.mobile.core.util.UserRole

data class AuthUiState(
    val emailInput: String = "",
    val passwordInput: String = "",
    val fullNameInput: String = "",
    val phoneInput: String = "",
    val isLoading: Boolean = false,
    val errorMessage: String? = null,
    val authenticatedRole: UserRole? = null
)

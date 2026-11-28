package com.busbooking.mobile.features.auth.domain.model

import com.busbooking.mobile.core.util.UserRole

data class AuthSession(
    val token: String,
    val userId: String,
    val fullName: String,
    val email: String,
    val role: UserRole
)

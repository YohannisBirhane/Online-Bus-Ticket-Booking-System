package com.busbooking.mobile.core.model

/**
 * Represents the authenticated user's active session across the mobile app.
 */
data class UserSession(
    val token: String,
    val userId: String,
    val fullName: String,
    val email: String,
    val phone: String,
    val role: UserRole
)

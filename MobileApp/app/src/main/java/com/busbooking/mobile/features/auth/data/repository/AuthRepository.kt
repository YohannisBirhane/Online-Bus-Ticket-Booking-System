package com.busbooking.mobile.features.auth.data.repository

import com.busbooking.mobile.core.model.UserSession
import com.busbooking.mobile.core.network.NetworkResult

/**
 * Repository contract consumed by Login and Register ViewModels.
 */
interface AuthRepository {
    suspend fun login(email: String, password: String): NetworkResult<UserSession>
    suspend fun register(
        fullName: String,
        email: String,
        phone: String,
        password: String
    ): NetworkResult<UserSession>
    suspend fun logout(): NetworkResult<Unit>
    fun getCurrentSession(): UserSession?
    fun isLoggedIn(): Boolean
}

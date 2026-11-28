package com.busbooking.mobile.features.auth.data.repository

import com.busbooking.mobile.core.network.NetworkResult
import com.busbooking.mobile.features.auth.domain.model.AuthSession
import kotlinx.coroutines.flow.StateFlow

interface AuthRepository {
    val currentSession: StateFlow<AuthSession?>

    suspend fun login(email: String, password: String): NetworkResult<AuthSession>

    suspend fun register(
        fullName: String,
        email: String,
        phone: String,
        password: String
    ): NetworkResult<AuthSession>

    suspend fun logout(): NetworkResult<Unit>
}

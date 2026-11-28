package com.busbooking.mobile.features.auth.data.repository

import com.busbooking.mobile.core.network.ApiClient
import com.busbooking.mobile.core.network.NetworkResult
import com.busbooking.mobile.core.util.UserRole
import com.busbooking.mobile.features.auth.data.model.LoginRequest
import com.busbooking.mobile.features.auth.data.model.RegisterRequest
import com.busbooking.mobile.features.auth.data.remote.AuthApiService
import com.busbooking.mobile.features.auth.domain.model.AuthSession
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import java.io.IOException

class AuthRepositoryImpl(
    private val apiService: AuthApiService = ApiClient.createService()
) : AuthRepository {

    private val _currentSession = MutableStateFlow<AuthSession?>(null)
    override val currentSession: StateFlow<AuthSession?> = _currentSession.asStateFlow()

    init {
        // Wire current token into ApiClient for automated Bearer header injection
        ApiClient.setTokenProvider { _currentSession.value?.token }
    }

    override suspend fun login(email: String, password: String): NetworkResult<AuthSession> {
        return try {
            val response = apiService.login(LoginRequest(email.trim(), password))
            if (response.isSuccessful && response.body() != null) {
                val body = response.body()!!
                val user = body.user
                if (user == null || body.token.isNullOrBlank()) {
                    return NetworkResult.Error("Incomplete response from server")
                }
                val role = UserRole.fromString(user.role)
                val session = AuthSession(
                    token = body.token,
                    userId = user.id,
                    fullName = user.fullName,
                    email = user.email,
                    role = role
                )
                _currentSession.value = session
                NetworkResult.Success(session)
            } else {
                val errorMessage = response.errorBody()?.string()?.ifBlank { null }
                    ?: "Login failed with code ${response.code()}"
                NetworkResult.Error(errorMessage, response.code())
            }
        } catch (e: IOException) {
            NetworkResult.Error("Network error: Unable to connect to backend server. Please verify network connectivity.")
        } catch (e: Exception) {
            NetworkResult.Error(e.localizedMessage ?: "An unexpected error occurred during login")
        }
    }

    override suspend fun register(
        fullName: String,
        email: String,
        phone: String,
        password: String
    ): NetworkResult<AuthSession> {
        return try {
            val request = RegisterRequest(
                fullName = fullName.trim(),
                email = email.trim(),
                phone = phone.trim(),
                password = password
            )
            val response = apiService.register(request)
            if (response.isSuccessful && response.body() != null) {
                val body = response.body()!!
                val user = body.user
                if (user == null || body.token.isNullOrBlank()) {
                    return NetworkResult.Error("Incomplete registration response")
                }
                val session = AuthSession(
                    token = body.token,
                    userId = user.id,
                    fullName = user.fullName,
                    email = user.email,
                    role = UserRole.fromString(user.role)
                )
                _currentSession.value = session
                NetworkResult.Success(session)
            } else {
                val errorMessage = response.errorBody()?.string()?.ifBlank { null }
                    ?: "Registration failed with code ${response.code()}"
                NetworkResult.Error(errorMessage, response.code())
            }
        } catch (e: IOException) {
            NetworkResult.Error("Network error: Unable to connect to backend server. Please verify network connectivity.")
        } catch (e: Exception) {
            NetworkResult.Error(e.localizedMessage ?: "An unexpected error occurred during registration")
        }
    }

    override suspend fun logout(): NetworkResult<Unit> {
        return try {
            apiService.logout()
            _currentSession.value = null
            NetworkResult.Success(Unit)
        } catch (e: Exception) {
            _currentSession.value = null
            NetworkResult.Success(Unit)
        }
    }
}

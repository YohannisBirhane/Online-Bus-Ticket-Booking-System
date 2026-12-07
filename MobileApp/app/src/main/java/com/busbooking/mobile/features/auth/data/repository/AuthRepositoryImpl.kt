package com.busbooking.mobile.features.auth.data.repository

import android.content.Context
import com.busbooking.mobile.core.model.UserRole
import com.busbooking.mobile.core.model.UserSession
import com.busbooking.mobile.core.network.ApiClient
import com.busbooking.mobile.core.network.NetworkResult
import com.busbooking.mobile.core.session.SessionManager
import com.busbooking.mobile.core.session.SharedPreferencesSessionManager
import com.busbooking.mobile.features.auth.data.model.AuthResponse
import com.busbooking.mobile.features.auth.data.model.LoginRequest
import com.busbooking.mobile.features.auth.data.model.RegisterRequest
import com.busbooking.mobile.features.auth.data.remote.AuthApiService
import kotlinx.coroutines.delay
import retrofit2.Response
import java.io.IOException

/**
 * Handles remote authentication, mobile role enforcement, and local session persistence.
 * Set [useMockAuth] to true when testing Login/Register UI without a running backend.
 */
class AuthRepositoryImpl(
    private val sessionManager: SessionManager,
    private val apiService: AuthApiService = ApiClient.createService(),
    private val useMockAuth: Boolean = false
) : AuthRepository {

    constructor(
        context: Context,
        useMockAuth: Boolean = false
    ) : this(
        sessionManager = SharedPreferencesSessionManager(context),
        useMockAuth = useMockAuth
    )

    init {
        ApiClient.bindSessionManager(sessionManager)
    }

    override suspend fun login(email: String, password: String): NetworkResult<UserSession> {
        val cleanEmail = email.trim()
        if (useMockAuth) {
            return performMockLogin(cleanEmail, password)
        }
        return executeAuthCall("login") {
            apiService.login(LoginRequest(email = cleanEmail, password = password))
        }
    }

    override suspend fun register(
        fullName: String,
        email: String,
        phone: String,
        password: String
    ): NetworkResult<UserSession> {
        val cleanName = fullName.trim()
        val cleanEmail = email.trim()
        val cleanPhone = phone.trim()

        if (useMockAuth) {
            return performMockRegister(cleanName, cleanEmail, cleanPhone)
        }
        return executeAuthCall("registration") {
            apiService.register(
                RegisterRequest(
                    fullName = cleanName,
                    email = cleanEmail,
                    phone = cleanPhone,
                    password = password
                )
            )
        }
    }

    override suspend fun logout(): NetworkResult<Unit> {
        try {
            if (!useMockAuth) {
                apiService.logout()
            }
        } catch (_: Exception) {
            // Clear local session even if remote revocation fails.
        } finally {
            sessionManager.clearSession()
        }
        return NetworkResult.Success(Unit)
    }

    override fun getCurrentSession(): UserSession? = sessionManager.getSession()

    override fun isLoggedIn(): Boolean = sessionManager.isLoggedIn()

    private suspend fun executeAuthCall(
        operationName: String,
        call: suspend () -> Response<AuthResponse>
    ): NetworkResult<UserSession> {
        return try {
            val response = call()
            if (!response.isSuccessful) {
                val errorMessage = response.errorBody()?.string()?.ifBlank { null }
                    ?: "Server error during $operationName (HTTP ${response.code()})"
                return NetworkResult.Error(errorMessage, response.code())
            }

            val body = response.body()
            val user = body?.user
            if (body == null || user == null || body.token.isNullOrBlank()) {
                return NetworkResult.Error("Incomplete response from server")
            }

            val role = UserRole.fromString(user.role)
            if (!role.isMobileSupported) {
                return NetworkResult.Error("Mobile app access is restricted to Passengers and Drivers.")
            }

            val session = UserSession(
                token = body.token,
                userId = user.id,
                fullName = user.fullName,
                email = user.email,
                phone = user.phone.orEmpty(),
                role = role
            )
            sessionManager.saveSession(session)
            NetworkResult.Success(session)
        } catch (_: IOException) {
            NetworkResult.Error("Network error: Unable to reach the server. Check your connection.")
        } catch (e: Exception) {
            NetworkResult.Error(e.localizedMessage ?: "Unexpected error during $operationName")
        }
    }

    private suspend fun performMockLogin(email: String, password: String): NetworkResult<UserSession> {
        delay(300)
        if (password.length < 4) {
            return NetworkResult.Error("Invalid email or password", 401)
        }

        val session = when (email.lowercase()) {
            "driver@bus.et" -> UserSession(
                token = "mock-driver-jwt-token",
                userId = "DRV-001",
                fullName = "Bekele Tadesse",
                email = email,
                phone = "+251911000222",
                role = UserRole.DRIVER
            )
            "admin@bus.et", "officer@bus.et" -> {
                return NetworkResult.Error("Mobile app access is restricted to Passengers and Drivers.", 403)
            }
            else -> UserSession(
                token = "mock-passenger-jwt-token",
                userId = "PSG-001",
                fullName = "Abebe Kebede",
                email = email,
                phone = "+251911234567",
                role = UserRole.PASSENGER
            )
        }
        sessionManager.saveSession(session)
        return NetworkResult.Success(session)
    }

    private suspend fun performMockRegister(
        fullName: String,
        email: String,
        phone: String
    ): NetworkResult<UserSession> {
        delay(300)
        val session = UserSession(
            token = "mock-passenger-jwt-token",
            userId = "PSG-NEW",
            fullName = fullName,
            email = email,
            phone = phone,
            role = UserRole.PASSENGER
        )
        sessionManager.saveSession(session)
        return NetworkResult.Success(session)
    }
}

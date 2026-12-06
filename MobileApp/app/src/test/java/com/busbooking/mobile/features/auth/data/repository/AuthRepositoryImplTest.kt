package com.busbooking.mobile.features.auth.data.repository

import com.busbooking.mobile.core.model.UserRole
import com.busbooking.mobile.core.model.UserSession
import com.busbooking.mobile.core.network.NetworkResult
import com.busbooking.mobile.core.session.SessionManager
import com.busbooking.mobile.features.auth.data.model.AuthResponse
import com.busbooking.mobile.features.auth.data.model.LoginRequest
import com.busbooking.mobile.features.auth.data.model.RegisterRequest
import com.busbooking.mobile.features.auth.data.model.UserDto
import com.busbooking.mobile.features.auth.data.remote.AuthApiService
import kotlinx.coroutines.runBlocking
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.ResponseBody.Companion.toResponseBody
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import retrofit2.Response
import java.io.IOException

class AuthRepositoryImplTest {

    private lateinit var sessionManager: FakeSessionManager
    private lateinit var apiService: FakeAuthApiService

    @Before
    fun setup() {
        sessionManager = FakeSessionManager()
        apiService = FakeAuthApiService()
    }

    @Test
    fun `login succeeds for passenger and persists session`() = runBlocking {
        apiService.loginResult = Response.success(
            AuthResponse(
                token = "jwt-123",
                user = UserDto("U1", "Abebe Kebede", "abebe@bus.et", "+251911234567", "Passenger")
            )
        )
        val repository = AuthRepositoryImpl(sessionManager, apiService)

        val result = repository.login(" abebe@bus.et ", "secret123")

        assertTrue(result is NetworkResult.Success)
        val session = (result as NetworkResult.Success).data
        assertEquals(UserRole.PASSENGER, session.role)
        assertEquals("jwt-123", sessionManager.getToken())
        assertTrue(repository.isLoggedIn())
        assertEquals("abebe@bus.et", apiService.lastLoginRequest?.email)
    }

    @Test
    fun `login rejects desktop-only roles without saving session`() = runBlocking {
        apiService.loginResult = Response.success(
            AuthResponse(
                token = "jwt-admin",
                user = UserDto("A1", "System Admin", "admin@bus.et", null, "Admin")
            )
        )
        val repository = AuthRepositoryImpl(sessionManager, apiService)

        val result = repository.login("admin@bus.et", "secret123")

        assertTrue(result is NetworkResult.Error)
        assertFalse(repository.isLoggedIn())
        assertNull(sessionManager.getSession())
    }

    @Test
    fun `login returns error on HTTP failure and IOException`() = runBlocking {
        apiService.loginResult = Response.error(
            401,
            "Invalid credentials".toResponseBody("text/plain".toMediaType())
        )
        val repository = AuthRepositoryImpl(sessionManager, apiService)

        val httpFailure = repository.login("user@bus.et", "wrong")
        assertTrue(httpFailure is NetworkResult.Error)
        assertEquals(401, (httpFailure as NetworkResult.Error).code)

        apiService.throwOnLogin = IOException("Connection refused")
        val networkFailure = repository.login("user@bus.et", "wrong")
        assertTrue(networkFailure is NetworkResult.Error)
    }

    @Test
    fun `register saves passenger session on success`() = runBlocking {
        apiService.registerResult = Response.success(
            AuthResponse(
                token = "jwt-reg",
                user = UserDto("U2", "Hana Bekele", "hana@bus.et", "+251922334455", "Passenger")
            )
        )
        val repository = AuthRepositoryImpl(sessionManager, apiService)

        val result = repository.register("Hana Bekele", "hana@bus.et", "+251922334455", "pass123")

        assertTrue(result is NetworkResult.Success)
        assertEquals("jwt-reg", sessionManager.getToken())
        assertEquals(UserRole.PASSENGER, repository.getCurrentSession()?.role)
    }

    @Test
    fun `logout clears local session even if remote call throws`() = runBlocking {
        sessionManager.saveSession(
            UserSession("jwt-123", "U1", "Abebe", "abebe@bus.et", "+251911234567", UserRole.PASSENGER)
        )
        apiService.throwOnLogout = IOException("Timeout")
        val repository = AuthRepositoryImpl(sessionManager, apiService)

        val result = repository.logout()

        assertTrue(result is NetworkResult.Success)
        assertFalse(repository.isLoggedIn())
        assertNull(sessionManager.getToken())
    }

    @Test
    fun `mock mode supports driver and passenger and blocks admin`() = runBlocking {
        val repository = AuthRepositoryImpl(sessionManager, apiService, useMockAuth = true)

        val driverResult = repository.login("driver@bus.et", "1234")
        assertTrue(driverResult is NetworkResult.Success)
        assertEquals(UserRole.DRIVER, (driverResult as NetworkResult.Success).data.role)

        val adminResult = repository.login("admin@bus.et", "1234")
        assertTrue(adminResult is NetworkResult.Error)
        assertEquals(403, (adminResult as NetworkResult.Error).code)
    }

    private class FakeSessionManager : SessionManager {
        private var current: UserSession? = null

        override fun saveSession(session: UserSession) {
            current = session
        }

        override fun getSession(): UserSession? = current
        override fun getToken(): String? = current?.token
        override fun isLoggedIn(): Boolean = current != null
        override fun clearSession() {
            current = null
        }
    }

    private class FakeAuthApiService : AuthApiService {
        var loginResult: Response<AuthResponse> = Response.success(AuthResponse(null, null))
        var registerResult: Response<AuthResponse> = Response.success(AuthResponse(null, null))
        var throwOnLogin: Throwable? = null
        var throwOnLogout: Throwable? = null
        var lastLoginRequest: LoginRequest? = null

        override suspend fun login(request: LoginRequest): Response<AuthResponse> {
            lastLoginRequest = request
            throwOnLogin?.let { throw it }
            return loginResult
        }

        override suspend fun register(request: RegisterRequest): Response<AuthResponse> {
            return registerResult
        }

        override suspend fun getProfile(): Response<UserDto> {
            throw UnsupportedOperationException("Not used in test")
        }

        override suspend fun logout(): Response<Unit> {
            throwOnLogout?.let { throw it }
            return Response.success(Unit)
        }
    }
}

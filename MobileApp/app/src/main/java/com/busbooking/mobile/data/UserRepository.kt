package com.busbooking.mobile.data

import com.busbooking.mobile.model.LoginRequest
import com.busbooking.mobile.model.LoginResponse
import com.busbooking.mobile.model.PassengerSignUpRequest
import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.security.SecurityUtils
import com.google.gson.Gson
import com.google.gson.JsonParseException
import java.io.IOException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import retrofit2.Response

class UserRepository(private val apiService: ApiService = ApiService.create()) {
    private val gson = Gson()

    suspend fun registerPassenger(request: PassengerSignUpRequest): Result<SignUpResponse> {
        return withContext(Dispatchers.IO) {
            try {
                val response: Response<SignUpResponse> = apiService.registerPassenger(request)
                val body = response.body()
                if (response.isSuccessful && body != null && body.success) {
                    Result.success(body)
                } else {
                    Result.failure(apiFailure(response, body?.message, "Registration failed"))
                }
            } catch (e: IOException) {
                Result.failure(connectionFailure(e))
            } catch (e: JsonParseException) {
                Result.failure(IllegalStateException("The signup API returned an invalid response.", e))
            }
        }
    }

    suspend fun login(email: String, password: String): Result<LoginResponse> {
        val cleanEmail = SecurityUtils.sanitizeInput(email)
        val cleanPassword = SecurityUtils.sanitizeInput(password)

        return withContext(Dispatchers.IO) {
            try {
                val response = apiService.login(LoginRequest(cleanEmail, cleanPassword))
                val body = response.body()
                if (response.isSuccessful && body != null && body.success) {
                    Result.success(body)
                } else {
                    // Anti-enumeration security: return generic login error message
                    Result.failure(IllegalStateException(SecurityUtils.GENERIC_LOGIN_ERROR))
                }
            } catch (e: IOException) {
                Result.failure(connectionFailure(e))
            } catch (e: JsonParseException) {
                Result.failure(IllegalStateException("The login API returned an invalid response.", e))
            }
        }
    }

    private fun apiFailure(
        response: Response<*>,
        bodyMessage: String?,
        fallback: String
    ): IllegalStateException {
        val errorMessage = response.errorBody()?.use { errorBody ->
            try {
                gson.fromJson(errorBody.charStream(), ApiErrorResponse::class.java)?.message
            } catch (_: JsonParseException) {
                null
            }
        }
        return IllegalStateException(
            errorMessage?.takeIf(String::isNotBlank)
                ?: bodyMessage?.takeIf(String::isNotBlank)
                ?: "$fallback (HTTP ${response.code()})."
        )
    }

    private fun connectionFailure(cause: IOException) = IllegalStateException(
        "Can't reach the PC API. Start it and run adb reverse tcp:5000 tcp:5000.",
        cause
    )

    private data class ApiErrorResponse(val message: String?)
}

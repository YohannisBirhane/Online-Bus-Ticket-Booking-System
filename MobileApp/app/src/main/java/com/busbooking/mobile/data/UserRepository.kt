package com.busbooking.mobile.data

import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.PassengerSignUpRequest
import com.google.gson.Gson
import com.google.gson.JsonParseException
import java.io.IOException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import retrofit2.Response

class UserRepository(private val apiService: ApiService = ApiService.create()) {

    suspend fun registerPassenger(request: PassengerSignUpRequest): Result<SignUpResponse> {
        return withContext(Dispatchers.IO) {
            try {
                val response: Response<SignUpResponse> = apiService.registerPassenger(request)
                val body = response.body()
                if (response.isSuccessful && body != null && body.success) {
                    Result.success(body)
                } else {
                    val errorMessage = response.errorBody()?.use { errorBody ->
                        try {
                            Gson().fromJson(errorBody.charStream(), SignUpResponse::class.java)?.message
                        } catch (_: JsonParseException) {
                            null
                        }
                    }
                    Result.failure(
                        IllegalStateException(
                            errorMessage?.takeIf(String::isNotBlank)
                                ?: body?.message?.takeIf(String::isNotBlank)
                                ?: "Registration failed (HTTP ${response.code()})."
                        )
                    )
                }
            } catch (e: IOException) {
                Result.failure(
                    IllegalStateException(
                        "Can't reach the signup API. Start the PC API and run adb reverse tcp:5000 tcp:5000.",
                        e
                    )
                )
            } catch (e: JsonParseException) {
                Result.failure(IllegalStateException("The signup API returned an invalid response.", e))
            }
        }
    }
}

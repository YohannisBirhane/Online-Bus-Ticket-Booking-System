package com.busbooking.mobile.data

import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.User
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import retrofit2.Response

class UserRepository(private val apiService: ApiService = ApiService.create()) {

    suspend fun registerPassenger(user: User): Result<SignUpResponse> {
        return withContext(Dispatchers.IO) {
            try {
                val response: Response<SignUpResponse> = apiService.registerPassenger(user)
                if (response.isSuccessful && response.body() != null) {
                    Result.success(response.body()!!)
                } else {
                    val errorMsg = response.errorBody()?.string() ?: "Registration failed"
                    Result.failure(Exception(errorMsg))
                }
            } catch (e: Exception) {
                // If backend is not running yet during development/testing,
                // we can also handle simulation or return failure with clear message.
                Result.failure(e)
            }
        }
    }
}

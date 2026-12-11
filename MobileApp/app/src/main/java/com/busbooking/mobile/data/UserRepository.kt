package com.busbooking.mobile.data

import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.CreateDriverTripRequest
import com.busbooking.mobile.model.CreateDriverTripResponse
import com.busbooking.mobile.model.DriverWorkspaceResponse
import com.busbooking.mobile.model.PassengerSignUpRequest
import com.busbooking.mobile.model.LoginRequest
import com.busbooking.mobile.model.LoginResponse
import com.busbooking.mobile.model.ChangePasswordRequest
import com.busbooking.mobile.model.CreateSeatHoldRequest
import com.busbooking.mobile.model.PassengerRoute
import com.busbooking.mobile.model.PassengerTicket
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.SeatHold
import com.busbooking.mobile.model.SimulatedPaymentResponse
import com.busbooking.mobile.model.UpdateUserProfileRequest
import com.busbooking.mobile.model.UserProfile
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

    suspend fun login(email: String, password: String, roleName: String): Result<LoginResponse> {
        return withContext(Dispatchers.IO) {
            try {
                val response = apiService.login(LoginRequest(email, password, roleName))
                val body = response.body()
                if (response.isSuccessful && body != null && body.success) {
                    Result.success(body)
                } else {
                    Result.failure(apiFailure(response, body?.message, "Login failed"))
                }
            } catch (e: IOException) {
                Result.failure(connectionFailure(e))
            } catch (e: JsonParseException) {
                Result.failure(IllegalStateException("The login API returned an invalid response.", e))
            }
        }
    }

    suspend fun getDriverWorkspace(userId: String): Result<DriverWorkspaceResponse> {
        return withContext(Dispatchers.IO) {
            try {
                val response = apiService.getDriverWorkspace(userId)
                val body = response.body()
                if (response.isSuccessful && body != null) {
                    Result.success(body)
                } else {
                    Result.failure(apiFailure(response, null, "Could not load driver workspace"))
                }
            } catch (e: IOException) {
                Result.failure(connectionFailure(e))
            } catch (e: JsonParseException) {
                Result.failure(IllegalStateException("The driver API returned an invalid response.", e))
            }
        }
    }

    suspend fun createDriverTrip(
        userId: String,
        request: CreateDriverTripRequest
    ): Result<CreateDriverTripResponse> {
        return withContext(Dispatchers.IO) {
            try {
                val response = apiService.createDriverTrip(userId, request)
                val body = response.body()
                if (response.isSuccessful && body != null) {
                    Result.success(body)
                } else {
                    Result.failure(apiFailure(response, null, "Could not create trip"))
                }
            } catch (e: IOException) {
                Result.failure(connectionFailure(e))
            } catch (e: JsonParseException) {
                Result.failure(IllegalStateException("The driver API returned an invalid response.", e))
            }
        }
    }

    suspend fun archiveDriverTrip(userId: String, tripId: Long): Result<Unit> {
        return withContext(Dispatchers.IO) {
            try {
                val response = apiService.archiveDriverTrip(userId, tripId)
                if (response.isSuccessful) {
                    Result.success(Unit)
                } else {
                    Result.failure(apiFailure(response, null, "Could not remove trip"))
                }
            } catch (e: IOException) {
                Result.failure(connectionFailure(e))
            } catch (e: JsonParseException) {
                Result.failure(IllegalStateException("The driver API returned an invalid response.", e))
            }
        }
    }

    suspend fun getProfile(userId: String): Result<UserProfile> =
        request("Could not load profile") { apiService.getProfile(userId) }

    suspend fun updateProfile(
        userId: String,
        profile: UpdateUserProfileRequest
    ): Result<Unit> = requestUnit("Could not update profile") {
        apiService.updateProfile(userId, profile)
    }

    suspend fun changePassword(
        userId: String,
        request: ChangePasswordRequest
    ): Result<Unit> = requestUnit("Could not change password") {
        apiService.changePassword(userId, request)
    }

    suspend fun getPassengerRoutes(passengerId: String): Result<List<PassengerRoute>> =
        request("Could not load routes") { apiService.getPassengerRoutes(passengerId) }

    suspend fun searchPassengerTrips(
        passengerId: String,
        routeId: Long?
    ): Result<List<PassengerTrip>> = request("Could not search trips") {
        apiService.searchPassengerTrips(passengerId, routeId)
    }

    suspend fun createSeatHold(
        passengerId: String,
        tripId: Long,
        seatCount: Int
    ): Result<SeatHold> = request("Could not reserve seats") {
        apiService.createSeatHold(passengerId, tripId, CreateSeatHoldRequest(seatCount))
    }

    suspend fun payForBooking(
        passengerId: String,
        bookingId: Long
    ): Result<SimulatedPaymentResponse> = request("Could not complete simulated payment") {
        apiService.payForBooking(passengerId, bookingId)
    }

    suspend fun getPassengerTickets(passengerId: String): Result<List<PassengerTicket>> =
        request("Could not load tickets") { apiService.getPassengerTickets(passengerId) }

    private suspend fun <T> request(
        fallback: String,
        call: suspend () -> Response<T>
    ): Result<T> = withContext(Dispatchers.IO) {
        try {
            val response = call()
            val body = response.body()
            if (response.isSuccessful && body != null) {
                Result.success(body)
            } else {
                Result.failure(apiFailure(response, null, fallback))
            }
        } catch (e: IOException) {
            Result.failure(connectionFailure(e))
        } catch (e: JsonParseException) {
            Result.failure(IllegalStateException("The API returned an invalid response.", e))
        }
    }

    private suspend fun requestUnit(
        fallback: String,
        call: suspend () -> Response<Unit>
    ): Result<Unit> = withContext(Dispatchers.IO) {
        try {
            val response = call()
            if (response.isSuccessful) {
                Result.success(Unit)
            } else {
                Result.failure(apiFailure(response, null, fallback))
            }
        } catch (e: IOException) {
            Result.failure(connectionFailure(e))
        } catch (e: JsonParseException) {
            Result.failure(IllegalStateException("The API returned an invalid response.", e))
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

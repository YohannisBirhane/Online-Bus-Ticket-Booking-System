package com.busbooking.mobile.data

import com.busbooking.mobile.model.ChangePasswordRequest
import com.busbooking.mobile.model.CompletePaymentRequest
import com.busbooking.mobile.model.CreateDriverTripRequest
import com.busbooking.mobile.model.CreateDriverTripResponse
import com.busbooking.mobile.model.CreateSeatHoldRequest
import com.busbooking.mobile.model.DriverWorkspaceResponse
import com.busbooking.mobile.model.LoginRequest
import com.busbooking.mobile.model.LoginResponse
import com.busbooking.mobile.model.NotificationItem
import com.busbooking.mobile.model.PassengerRoute
import com.busbooking.mobile.model.PassengerSignUpRequest
import com.busbooking.mobile.model.PassengerTicket
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.SeatHold
import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.SimulatedPaymentResponse
import com.busbooking.mobile.model.SubmitFeedbackRequest
import com.busbooking.mobile.model.TripFeedbackItem
import com.busbooking.mobile.model.TripSeat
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

    suspend fun getDriverWorkspace(userId: String): Result<DriverWorkspaceResponse> =
        request("Could not load driver workspace") { apiService.getDriverWorkspace(userId) }

    suspend fun createDriverTrip(
        userId: String,
        requestBody: CreateDriverTripRequest
    ): Result<CreateDriverTripResponse> =
        request("Could not create trip") { apiService.createDriverTrip(userId, requestBody) }

    suspend fun archiveDriverTrip(userId: String, tripId: Long): Result<Unit> =
        requestUnit("Could not delete trip") { apiService.archiveDriverTrip(userId, tripId) }

    suspend fun getProfile(userId: String): Result<UserProfile> =
        request("Could not load profile") { apiService.getProfile(userId) }

    suspend fun updateProfile(
        userId: String,
        profile: UpdateUserProfileRequest
    ): Result<UserProfile> = request("Could not update profile") {
        apiService.updateProfile(userId, profile)
    }

    suspend fun changePassword(
        userId: String,
        requestBody: ChangePasswordRequest
    ): Result<Unit> = requestUnit("Could not change password") {
        apiService.changePassword(userId, requestBody)
    }

    suspend fun getNotifications(userId: String): Result<List<NotificationItem>> =
        request("Could not load notifications") { apiService.getNotifications(userId) }

    suspend fun markNotificationRead(userId: String, notificationId: Long): Result<Unit> =
        requestUnit("Could not update notification") {
            apiService.markNotificationRead(userId, notificationId)
        }

    suspend fun markAllNotificationsRead(userId: String): Result<Unit> =
        requestUnit("Could not mark notifications read") {
            apiService.markAllNotificationsRead(userId)
        }

    suspend fun getPassengerRoutes(passengerId: String): Result<List<PassengerRoute>> =
        request("Could not load routes") { apiService.getPassengerRoutes(passengerId) }

    suspend fun searchPassengerTrips(
        passengerId: String,
        routeId: Long?,
        query: String? = null
    ): Result<List<PassengerTrip>> = request("Could not search trips") {
        apiService.searchPassengerTrips(passengerId, routeId, query)
    }

    suspend fun getTripSeats(passengerId: String, tripId: Long): Result<List<TripSeat>> =
        request("Could not load seat map") { apiService.getTripSeats(passengerId, tripId) }

    suspend fun getActiveSeatHold(passengerId: String): Result<SeatHold?> =
        withContext(Dispatchers.IO) {
            try {
                val response = apiService.getActiveSeatHold(passengerId)
                when {
                    response.code() == 204 -> Result.success(null)
                    response.isSuccessful -> Result.success(response.body())
                    else -> Result.failure(apiFailure(response, null, "Could not check active hold"))
                }
            } catch (e: IOException) {
                Result.failure(connectionFailure(e))
            } catch (e: JsonParseException) {
                Result.failure(IllegalStateException("The API returned an invalid response.", e))
            }
        }

    suspend fun createSeatHold(
        passengerId: String,
        tripId: Long,
        seatCount: Int,
        seatNumbers: List<String>? = null
    ): Result<SeatHold> = request("Could not reserve seats") {
        apiService.createSeatHold(passengerId, tripId, CreateSeatHoldRequest(seatCount, seatNumbers))
    }

    suspend fun cancelBookingOrHold(passengerId: String, bookingId: Long): Result<Unit> =
        requestUnit("Could not cancel booking") {
            apiService.cancelBookingOrHold(passengerId, bookingId)
        }

    suspend fun payForBooking(
        passengerId: String,
        bookingId: Long,
        paymentMethod: String
    ): Result<SimulatedPaymentResponse> = request("Could not complete simulated payment") {
        apiService.payForBooking(passengerId, bookingId, CompletePaymentRequest(paymentMethod))
    }

    suspend fun getPassengerTickets(passengerId: String): Result<List<PassengerTicket>> =
        request("Could not load tickets") { apiService.getPassengerTickets(passengerId) }

    suspend fun cancelTicket(passengerId: String, ticketId: Long): Result<Unit> =
        requestUnit("Could not cancel ticket") { apiService.cancelTicket(passengerId, ticketId) }

    suspend fun submitFeedback(
        passengerId: String,
        tripId: Long,
        rating: Int,
        comment: String?
    ): Result<TripFeedbackItem> = request("Could not submit feedback") {
        apiService.submitFeedback(passengerId, tripId, SubmitFeedbackRequest(rating, comment))
    }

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

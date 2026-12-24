package com.busbooking.mobile.data

import com.busbooking.mobile.model.BatchReservationResponse
import com.busbooking.mobile.model.BatchSimulatePaymentRequest
import com.busbooking.mobile.model.ChangePasswordRequest
import com.busbooking.mobile.model.CheckInDriverRequest
import com.busbooking.mobile.model.CreateTripRequest
import com.busbooking.mobile.model.DriverDashboard
import com.busbooking.mobile.model.DriverTrip
import com.busbooking.mobile.model.FeedbackBoardResponse
import com.busbooking.mobile.model.FeedbackItemResponse
import com.busbooking.mobile.model.InitializeChapaPaymentRequest
import com.busbooking.mobile.model.InitializeChapaPaymentResponse
import com.busbooking.mobile.model.LineupManagerDashboardResponse
import com.busbooking.mobile.model.LoginRequest
import com.busbooking.mobile.model.LoginResponse
import com.busbooking.mobile.model.NotificationBoardResponse
import com.busbooking.mobile.model.PassengerTicketResponse
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.PaymentMethodOptionResponse
import com.busbooking.mobile.model.ProfileResponse
import com.busbooking.mobile.model.ProfileUpdateRequest
import com.busbooking.mobile.model.ReservationResponse
import com.busbooking.mobile.model.ReserveSeatRequest
import com.busbooking.mobile.model.ReserveSeatsBatchRequest
import com.busbooking.mobile.model.RouteOptionResponse
import com.busbooking.mobile.model.SendFeedbackRequest
import com.busbooking.mobile.model.SimulatePaymentRequest
import com.busbooking.mobile.model.TicketVerificationResponse
import com.busbooking.mobile.model.UpdateTripStatusRequest
import com.busbooking.mobile.model.VerifyChapaPaymentRequest
import com.busbooking.mobile.model.VerifyTicketRequest
import com.google.gson.JsonParseException
import com.google.gson.JsonParser
import java.io.IOException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import retrofit2.Response

class BookingRepository(private val apiService: ApiService = ApiService.create()) {

    suspend fun login(email: String, password: String): Result<LoginResponse> =
        execute { apiService.login(LoginRequest(email, password)) }

    suspend fun getRoutes(token: String): Result<List<RouteOptionResponse>> =
        execute { apiService.getRoutes(bearer(token)) }

    suspend fun getLineupManagerDashboard(token: String): Result<LineupManagerDashboardResponse> =
        execute { apiService.getLineupManagerDashboard(bearer(token)) }

    suspend fun checkInDriverToLineup(
        token: String,
        driverId: String,
        routeId: Long
    ): Result<LineupManagerDashboardResponse> = execute {
        apiService.checkInDriverToLineup(bearer(token), CheckInDriverRequest(driverId, routeId))
    }

    suspend fun removeDriverFromLineup(
        token: String,
        lineupId: Long
    ): Result<LineupManagerDashboardResponse> = execute {
        apiService.removeDriverFromLineup(bearer(token), lineupId)
    }

    suspend fun getNotifications(token: String): Result<NotificationBoardResponse> =
        execute { apiService.getNotifications(bearer(token)) }

    suspend fun markNotificationRead(token: String, notificationId: Long): Result<Unit> =
        executeUnit { apiService.markNotificationRead(bearer(token), notificationId) }

    suspend fun markAllNotificationsRead(token: String): Result<Unit> =
        executeUnit { apiService.markAllNotificationsRead(bearer(token)) }

    suspend fun deleteNotification(token: String, notificationId: Long): Result<Unit> =
        executeUnit { apiService.deleteNotification(bearer(token), notificationId) }

    suspend fun deleteAllNotifications(token: String): Result<Unit> =
        executeUnit { apiService.deleteAllNotifications(bearer(token)) }

    suspend fun getFeedbackBoard(token: String): Result<FeedbackBoardResponse> =
        execute { apiService.getFeedbackBoard(bearer(token)) }

    suspend fun sendFeedback(
        token: String,
        request: SendFeedbackRequest
    ): Result<FeedbackItemResponse> = execute {
        apiService.sendFeedback(bearer(token), request)
    }

    suspend fun getDriverDashboard(token: String): Result<DriverDashboard> =
        execute { apiService.getDriverDashboard(bearer(token)) }

    suspend fun createTrip(
        token: String,
        request: CreateTripRequest
    ): Result<Unit> = executeUnit { apiService.createTrip(bearer(token), request) }

    suspend fun deleteTrip(token: String, tripId: String): Result<Unit> =
        executeUnit { apiService.deleteTrip(bearer(token), tripId) }

    suspend fun getPassengerTrips(token: String): Result<List<PassengerTrip>> =
        execute { apiService.getPassengerTrips(bearer(token)) }

    suspend fun reserveSeat(
        token: String,
        tripId: String,
        seatNumber: Int
    ): Result<ReservationResponse> = execute {
        apiService.reserveSeat(bearer(token), tripId, ReserveSeatRequest(seatNumber))
    }

    suspend fun reserveSeatsBatch(
        token: String,
        tripId: String,
        seatNumbers: List<Int>
    ): Result<BatchReservationResponse> = execute {
        apiService.reserveSeatsBatch(bearer(token), tripId, ReserveSeatsBatchRequest(seatNumbers))
    }

    suspend fun simulatePayment(
        token: String,
        reservationId: String,
        succeeded: Boolean
    ): Result<ReservationResponse> = execute {
        apiService.simulatePayment(
            bearer(token),
            reservationId,
            SimulatePaymentRequest(succeeded)
        )
    }

    suspend fun verifyTicket(
        token: String,
        ticketNumber: String,
        tripId: String? = null
    ): Result<TicketVerificationResponse> = execute {
        apiService.verifyTicket(
            bearer(token),
            VerifyTicketRequest(ticketNumber, tripId)
        )
    }

    suspend fun verifyOfficerTicket(
        token: String,
        ticketNumber: String,
        tripId: String? = null
    ): Result<TicketVerificationResponse> = execute {
        apiService.verifyOfficerTicket(
            bearer(token),
            VerifyTicketRequest(ticketNumber, tripId)
        )
    }

    suspend fun updateTripStatus(
        token: String,
        tripId: String,
        status: String,
        delayReason: String? = null
    ): Result<DriverTrip> = execute {
        apiService.updateTripStatus(
            bearer(token),
            tripId,
            UpdateTripStatusRequest(status, delayReason)
        )
    }

    suspend fun simulatePaymentBatch(
        token: String,
        reservationIds: List<String>,
        succeeded: Boolean
    ): Result<BatchReservationResponse> = execute {
        apiService.simulatePaymentBatch(
            bearer(token),
            BatchSimulatePaymentRequest(reservationIds, succeeded)
        )
    }

    suspend fun getPaymentMethods(token: String): Result<List<PaymentMethodOptionResponse>> =
        execute { apiService.getPaymentMethods(bearer(token)) }

    suspend fun initializeChapaPayment(
        token: String,
        reservationIds: List<String>,
        paymentMethod: String? = null
    ): Result<InitializeChapaPaymentResponse> = execute {
        apiService.initializeChapaPayment(
            bearer(token),
            InitializeChapaPaymentRequest(reservationIds, paymentMethod)
        )
    }

    suspend fun verifyChapaPayment(
        token: String,
        txRef: String
    ): Result<BatchReservationResponse> = execute {
        apiService.verifyChapaPayment(
            bearer(token),
            VerifyChapaPaymentRequest(txRef)
        )
    }

    suspend fun getPassengerTickets(token: String): Result<List<PassengerTicketResponse>> =
        execute { apiService.getPassengerTickets(bearer(token)) }

    suspend fun deletePassengerTicket(token: String, ticketId: String): Result<Unit> =
        executeUnit { apiService.deletePassengerTicket(bearer(token), ticketId) }

    suspend fun getProfile(token: String): Result<ProfileResponse> =
        execute { apiService.getProfile(bearer(token)) }

    suspend fun updateProfile(
        token: String,
        fullName: String,
        phoneNumber: String,
        email: String
    ): Result<ProfileResponse> = execute {
        apiService.updateProfile(
            bearer(token),
            ProfileUpdateRequest(fullName, phoneNumber, email)
        )
    }

    suspend fun changePassword(
        token: String,
        oldPassword: String,
        newPassword: String
    ): Result<Unit> = executeUnit {
        apiService.changePassword(
            bearer(token),
            ChangePasswordRequest(oldPassword, newPassword)
        )
    }

    private suspend fun <T : Any> execute(
        action: suspend () -> Response<T>
    ): Result<T> = withContext(Dispatchers.IO) {
        try {
            val response = action()
            val body = response.body()
            if (response.isSuccessful && body != null) {
                Result.success(body)
            } else {
                Result.failure(readError(response))
            }
        } catch (error: IOException) {
            Result.failure(IllegalStateException(
                "Can't reach the booking API. Start the PC API and run adb reverse tcp:5014 tcp:5014.",
                error
            ))
        } catch (error: JsonParseException) {
            Result.failure(IllegalStateException("The booking API returned an invalid response.", error))
        }
    }

    private suspend fun <T> executeUnit(
        action: suspend () -> Response<T>
    ): Result<Unit> = withContext(Dispatchers.IO) {
        try {
            val response = action()
            if (response.isSuccessful) {
                Result.success(Unit)
            } else {
                Result.failure(readError(response))
            }
        } catch (error: IOException) {
            Result.failure(IllegalStateException(
                "Can't reach the booking API. Start the PC API and run adb reverse tcp:5014 tcp:5014.",
                error
            ))
        } catch (error: JsonParseException) {
            Result.failure(IllegalStateException("The booking API returned an invalid response.", error))
        }
    }

    private fun <T> readError(response: Response<T>): IllegalStateException {
        val message = response.errorBody()?.use { body ->
            val json = JsonParser.parseString(body.string())
            if (json.isJsonObject && json.asJsonObject.has("message")) {
                json.asJsonObject.get("message").takeIf { it.isJsonPrimitive }?.asString
            } else {
                null
            }
        }
        return IllegalStateException(
            message?.takeIf(String::isNotBlank) ?: "Request failed (HTTP ${response.code()})."
        )
    }

    private fun bearer(token: String) = "Bearer $token"
}

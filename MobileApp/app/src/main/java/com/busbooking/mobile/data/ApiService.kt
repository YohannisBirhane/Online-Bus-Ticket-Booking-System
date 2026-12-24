package com.busbooking.mobile.data

import com.busbooking.mobile.model.BasicApiResponse
import com.busbooking.mobile.model.BatchReservationResponse
import com.busbooking.mobile.model.BatchSimulatePaymentRequest
import com.busbooking.mobile.model.ChangePasswordRequest
import com.busbooking.mobile.model.CheckInDriverRequest
import com.busbooking.mobile.model.CreateTripRequest
import com.busbooking.mobile.model.DriverDashboard
import com.busbooking.mobile.model.DriverTrip
import com.busbooking.mobile.model.FeedbackBoardResponse
import com.busbooking.mobile.model.FeedbackItemResponse
import com.busbooking.mobile.model.ForgotPasswordRequest
import com.busbooking.mobile.model.InitializeChapaPaymentRequest
import com.busbooking.mobile.model.InitializeChapaPaymentResponse
import com.busbooking.mobile.model.LineupManagerDashboardResponse
import com.busbooking.mobile.model.LoginRequest
import com.busbooking.mobile.model.LoginResponse
import com.busbooking.mobile.model.NotificationBoardResponse
import com.busbooking.mobile.model.PassengerSignUpRequest
import com.busbooking.mobile.model.PassengerTicketResponse
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.PaymentMethodOptionResponse
import com.busbooking.mobile.model.ProfileResponse
import com.busbooking.mobile.model.ProfileUpdateRequest
import com.busbooking.mobile.model.ReservationResponse
import com.busbooking.mobile.model.ReserveSeatRequest
import com.busbooking.mobile.model.ReserveSeatsBatchRequest
import com.busbooking.mobile.model.ResetPasswordWithCodeRequest
import com.busbooking.mobile.model.RouteOptionResponse
import com.busbooking.mobile.model.SendFeedbackRequest
import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.SimulatePaymentRequest
import com.busbooking.mobile.model.TicketVerificationResponse
import com.busbooking.mobile.model.UpdateTripStatusRequest
import com.busbooking.mobile.model.VerifyChapaPaymentRequest
import com.busbooking.mobile.model.VerifyTicketRequest
import com.busbooking.mobile.BuildConfig
import java.io.IOException
import java.util.concurrent.TimeUnit
import okhttp3.HttpUrl.Companion.toHttpUrlOrNull
import okhttp3.Interceptor
import okhttp3.OkHttpClient
import okhttp3.Response as OkHttpResponse
import retrofit2.Response
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import retrofit2.http.Body
import retrofit2.http.DELETE
import retrofit2.http.GET
import retrofit2.http.Header
import retrofit2.http.PATCH
import retrofit2.http.POST
import retrofit2.http.PUT
import retrofit2.http.Path

interface ApiService {

    @POST("api/auth/signup")
    suspend fun registerPassenger(@Body request: PassengerSignUpRequest): Response<SignUpResponse>

    @POST("api/auth/login")
    suspend fun login(@Body request: LoginRequest): Response<LoginResponse>

    @POST("api/auth/forgot-password")
    suspend fun forgotPassword(@Body request: ForgotPasswordRequest): Response<BasicApiResponse>

    @POST("api/auth/reset-password")
    suspend fun resetPasswordWithCode(@Body request: ResetPasswordWithCodeRequest): Response<BasicApiResponse>

    @GET("api/routes")
    suspend fun getRoutes(
        @Header("Authorization") authorization: String
    ): Response<List<RouteOptionResponse>>

    @GET("api/driver/dashboard")
    suspend fun getDriverDashboard(
        @Header("Authorization") authorization: String
    ): Response<DriverDashboard>

    @POST("api/driver/trips")
    suspend fun createTrip(
        @Header("Authorization") authorization: String,
        @Body request: CreateTripRequest
    ): Response<DriverTrip>

    @DELETE("api/driver/trips/{tripId}")
    suspend fun deleteTrip(
        @Header("Authorization") authorization: String,
        @Path("tripId") tripId: String
    ): Response<Unit>

    @POST("api/driver/tickets/verify")
    suspend fun verifyTicket(
        @Header("Authorization") authorization: String,
        @Body request: VerifyTicketRequest
    ): Response<TicketVerificationResponse>

    @PATCH("api/driver/trips/{tripId}/status")
    suspend fun updateTripStatus(
        @Header("Authorization") authorization: String,
        @Path("tripId") tripId: String,
        @Body request: UpdateTripStatusRequest
    ): Response<DriverTrip>

    @GET("api/lineup/dashboard")
    suspend fun getLineupManagerDashboard(
        @Header("Authorization") authorization: String
    ): Response<LineupManagerDashboardResponse>

    @POST("api/lineup/checkin")
    suspend fun checkInDriverToLineup(
        @Header("Authorization") authorization: String,
        @Body request: CheckInDriverRequest
    ): Response<LineupManagerDashboardResponse>

    @DELETE("api/lineup/{lineupId}")
    suspend fun removeDriverFromLineup(
        @Header("Authorization") authorization: String,
        @Path("lineupId") lineupId: Long
    ): Response<LineupManagerDashboardResponse>

    @POST("api/ticket-officer/tickets/verify")
    suspend fun verifyOfficerTicket(
        @Header("Authorization") authorization: String,
        @Body request: VerifyTicketRequest
    ): Response<TicketVerificationResponse>

    @GET("api/notifications")
    suspend fun getNotifications(
        @Header("Authorization") authorization: String
    ): Response<NotificationBoardResponse>

    @PUT("api/notifications/{notificationId}/read")
    suspend fun markNotificationRead(
        @Header("Authorization") authorization: String,
        @Path("notificationId") notificationId: Long
    ): Response<Unit>

    @PUT("api/notifications/read-all")
    suspend fun markAllNotificationsRead(
        @Header("Authorization") authorization: String
    ): Response<Unit>

    @DELETE("api/notifications/{notificationId}")
    suspend fun deleteNotification(
        @Header("Authorization") authorization: String,
        @Path("notificationId") notificationId: Long
    ): Response<Unit>

    @DELETE("api/notifications")
    suspend fun deleteAllNotifications(
        @Header("Authorization") authorization: String
    ): Response<Unit>

    @GET("api/feedback")
    suspend fun getFeedbackBoard(
        @Header("Authorization") authorization: String
    ): Response<FeedbackBoardResponse>

    @POST("api/feedback")
    suspend fun sendFeedback(
        @Header("Authorization") authorization: String,
        @Body request: SendFeedbackRequest
    ): Response<FeedbackItemResponse>

    @GET("api/passenger/trips")
    suspend fun getPassengerTrips(
        @Header("Authorization") authorization: String
    ): Response<List<PassengerTrip>>

    @POST("api/passenger/trips/{tripId}/reservations")
    suspend fun reserveSeat(
        @Header("Authorization") authorization: String,
        @Path("tripId") tripId: String,
        @Body request: ReserveSeatRequest
    ): Response<ReservationResponse>

    @POST("api/passenger/trips/{tripId}/reservations/batch")
    suspend fun reserveSeatsBatch(
        @Header("Authorization") authorization: String,
        @Path("tripId") tripId: String,
        @Body request: ReserveSeatsBatchRequest
    ): Response<BatchReservationResponse>

    @POST("api/passenger/reservations/{reservationId}/simulate-payment")
    suspend fun simulatePayment(
        @Header("Authorization") authorization: String,
        @Path("reservationId") reservationId: String,
        @Body request: SimulatePaymentRequest
    ): Response<ReservationResponse>

    @POST("api/passenger/reservations/batch/simulate-payment")
    suspend fun simulatePaymentBatch(
        @Header("Authorization") authorization: String,
        @Body request: BatchSimulatePaymentRequest
    ): Response<BatchReservationResponse>

    @GET("api/passenger/payment-methods")
    suspend fun getPaymentMethods(
        @Header("Authorization") authorization: String
    ): Response<List<PaymentMethodOptionResponse>>

    @POST("api/passenger/payments/chapa/initialize")
    suspend fun initializeChapaPayment(
        @Header("Authorization") authorization: String,
        @Body request: InitializeChapaPaymentRequest
    ): Response<InitializeChapaPaymentResponse>

    @POST("api/passenger/payments/chapa/verify")
    suspend fun verifyChapaPayment(
        @Header("Authorization") authorization: String,
        @Body request: VerifyChapaPaymentRequest
    ): Response<BatchReservationResponse>

    @GET("api/passenger/tickets")
    suspend fun getPassengerTickets(
        @Header("Authorization") authorization: String
    ): Response<List<PassengerTicketResponse>>

    @DELETE("api/passenger/tickets/{ticketId}")
    suspend fun deletePassengerTicket(
        @Header("Authorization") authorization: String,
        @Path("ticketId") ticketId: String
    ): Response<Unit>

    @GET("api/profile")
    suspend fun getProfile(
        @Header("Authorization") authorization: String
    ): Response<ProfileResponse>

    @PUT("api/profile")
    suspend fun updateProfile(
        @Header("Authorization") authorization: String,
        @Body request: ProfileUpdateRequest
    ): Response<ProfileResponse>

    @PUT("api/profile/password")
    suspend fun changePassword(
        @Header("Authorization") authorization: String,
        @Body request: ChangePasswordRequest
    ): Response<Unit>

    companion object {
        private const val BASE_URL = "http://127.0.0.1:5014/"

        @Volatile
        private var activeBaseUrl: String = BASE_URL

        private val candidateBaseUrls: List<String> by lazy {
            val builtHosts = BuildConfig.FALLBACK_BASE_URLS
                .split(',')
                .map { it.trim() }
                .filter { it.isNotEmpty() }
            (listOf(BASE_URL, "http://10.0.2.2:5014/") + builtHosts).distinct()
        }

        private class EndpointFailoverInterceptor : Interceptor {
            override fun intercept(chain: Interceptor.Chain): OkHttpResponse {
                val original = chain.request()
                val preferred = activeBaseUrl
                val orderedCandidates = listOf(preferred) + candidateBaseUrls.filter { it != preferred }

                var lastError: IOException? = null
                for (baseUrl in orderedCandidates) {
                    val targetBase = baseUrl.toHttpUrlOrNull() ?: continue
                    val rewrittenUrl = original.url.newBuilder()
                        .scheme(targetBase.scheme)
                        .host(targetBase.host)
                        .port(targetBase.port)
                        .build()
                    val candidateRequest = original.newBuilder().url(rewrittenUrl).build()

                    val perAttemptChain = if (baseUrl == preferred) {
                        chain
                    } else {
                        chain.withConnectTimeout(2, TimeUnit.SECONDS)
                            .withReadTimeout(10, TimeUnit.SECONDS)
                    }

                    try {
                        val response = perAttemptChain.proceed(candidateRequest)
                        activeBaseUrl = baseUrl
                        return response
                    } catch (ex: IOException) {
                        lastError = ex
                    }
                }
                throw lastError ?: IOException("Unable to reach booking API at any endpoint.")
            }
        }

        fun create(): ApiService {
            val okHttpClient = OkHttpClient.Builder()
                .addInterceptor(EndpointFailoverInterceptor())
                .addInterceptor(com.busbooking.mobile.network.AuthInterceptor())
                .connectTimeout(5, TimeUnit.SECONDS)
                .readTimeout(30, TimeUnit.SECONDS)
                .writeTimeout(30, TimeUnit.SECONDS)
                .retryOnConnectionFailure(true)
                .build()

            val retrofit = Retrofit.Builder()
                .baseUrl(BASE_URL)
                .client(okHttpClient)
                .addConverterFactory(GsonConverterFactory.create())
                .build()
            return retrofit.create(ApiService::class.java)
        }
    }
}

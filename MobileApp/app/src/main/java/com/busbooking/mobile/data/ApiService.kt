package com.busbooking.mobile.data

import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.LoginRequest
import com.busbooking.mobile.model.LoginResponse
import com.busbooking.mobile.model.PassengerSignUpRequest
import com.busbooking.mobile.model.CreateDriverTripRequest
import com.busbooking.mobile.model.CreateDriverTripResponse
import com.busbooking.mobile.model.DriverWorkspaceResponse
import com.busbooking.mobile.model.ChangePasswordRequest
import com.busbooking.mobile.model.CreateSeatHoldRequest
import com.busbooking.mobile.model.PassengerRoute
import com.busbooking.mobile.model.PassengerTicket
import com.busbooking.mobile.model.PassengerTrip
import com.busbooking.mobile.model.SeatHold
import com.busbooking.mobile.model.SimulatedPaymentResponse
import com.busbooking.mobile.model.UpdateUserProfileRequest
import com.busbooking.mobile.model.UserProfile
import retrofit2.Response
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import retrofit2.http.Body
import retrofit2.http.DELETE
import retrofit2.http.GET
import retrofit2.http.Path
import retrofit2.http.POST
import retrofit2.http.PUT
import retrofit2.http.Query

interface ApiService {

    @POST("api/auth/signup")
    suspend fun registerPassenger(@Body request: PassengerSignUpRequest): Response<SignUpResponse>

    @POST("api/auth/login")
    suspend fun login(@Body request: LoginRequest): Response<LoginResponse>

    @GET("api/drivers/{userId}/workspace")
    suspend fun getDriverWorkspace(@Path("userId") userId: String): Response<DriverWorkspaceResponse>

    @POST("api/drivers/{userId}/trips")
    suspend fun createDriverTrip(
        @Path("userId") userId: String,
        @Body request: CreateDriverTripRequest
    ): Response<CreateDriverTripResponse>

    @DELETE("api/drivers/{userId}/trips/{tripId}")
    suspend fun archiveDriverTrip(
        @Path("userId") userId: String,
        @Path("tripId") tripId: Long
    ): Response<Unit>

    @GET("api/users/{userId}/profile")
    suspend fun getProfile(@Path("userId") userId: String): Response<UserProfile>

    @PUT("api/users/{userId}/profile")
    suspend fun updateProfile(
        @Path("userId") userId: String,
        @Body request: UpdateUserProfileRequest
    ): Response<Unit>

    @POST("api/users/{userId}/password")
    suspend fun changePassword(
        @Path("userId") userId: String,
        @Body request: ChangePasswordRequest
    ): Response<Unit>

    @GET("api/passengers/{passengerId}/routes")
    suspend fun getPassengerRoutes(
        @Path("passengerId") passengerId: String
    ): Response<List<PassengerRoute>>

    @GET("api/passengers/{passengerId}/trips")
    suspend fun searchPassengerTrips(
        @Path("passengerId") passengerId: String,
        @Query("routeId") routeId: Long?
    ): Response<List<PassengerTrip>>

    @POST("api/passengers/{passengerId}/trips/{tripId}/holds")
    suspend fun createSeatHold(
        @Path("passengerId") passengerId: String,
        @Path("tripId") tripId: Long,
        @Body request: CreateSeatHoldRequest
    ): Response<SeatHold>

    @POST("api/passengers/{passengerId}/bookings/{bookingId}/pay")
    suspend fun payForBooking(
        @Path("passengerId") passengerId: String,
        @Path("bookingId") bookingId: Long
    ): Response<SimulatedPaymentResponse>

    @GET("api/passengers/{passengerId}/tickets")
    suspend fun getPassengerTickets(
        @Path("passengerId") passengerId: String
    ): Response<List<PassengerTicket>>

    companion object {
        private const val BASE_URL = "http://127.0.0.1:5000/"

        fun create(): ApiService {
            val retrofit = Retrofit.Builder()
                .baseUrl(BASE_URL)
                .addConverterFactory(GsonConverterFactory.create())
                .build()
            return retrofit.create(ApiService::class.java)
        }
    }
}

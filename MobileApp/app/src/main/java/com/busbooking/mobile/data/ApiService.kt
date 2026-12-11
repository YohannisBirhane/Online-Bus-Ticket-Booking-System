package com.busbooking.mobile.data

import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.LoginRequest
import com.busbooking.mobile.model.LoginResponse
import com.busbooking.mobile.model.PassengerSignUpRequest
import com.busbooking.mobile.model.CreateDriverTripRequest
import com.busbooking.mobile.model.CreateDriverTripResponse
import com.busbooking.mobile.model.DriverWorkspaceResponse
import retrofit2.Response
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import retrofit2.http.Body
import retrofit2.http.DELETE
import retrofit2.http.GET
import retrofit2.http.Path
import retrofit2.http.POST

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

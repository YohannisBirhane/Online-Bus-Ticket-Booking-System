package com.busbooking.mobile.data

import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.LoginRequest
import com.busbooking.mobile.model.LoginResponse
import com.busbooking.mobile.model.PassengerSignUpRequest
import retrofit2.Response
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import retrofit2.http.Body
import retrofit2.http.POST

interface ApiService {

    @POST("api/auth/signup")
    suspend fun registerPassenger(@Body request: PassengerSignUpRequest): Response<SignUpResponse>

    @POST("api/auth/login")
    suspend fun login(@Body request: LoginRequest): Response<LoginResponse>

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

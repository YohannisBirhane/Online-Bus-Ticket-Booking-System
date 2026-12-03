package com.busbooking.mobile.data

import com.busbooking.mobile.model.SignUpResponse
import com.busbooking.mobile.model.User
import retrofit2.Response
import retrofit2.Retrofit
import retrofit2.converter.gson.GsonConverterFactory
import retrofit2.http.Body
import retrofit2.http.POST

interface ApiService {

    @POST("api/auth/signup")
    suspend fun registerPassenger(@Body user: User): Response<SignUpResponse>

    companion object {
        // Base URL for the backend API connected to SQL Server (busticket_managementdb)
        // Update this URL with your backend server IP/domain (e.g. http://10.0.2.2:5000/ for Android emulator)
        private const val BASE_URL = "http://10.0.2.2:5000/"

        fun create(): ApiService {
            val retrofit = Retrofit.Builder()
                .baseUrl(BASE_URL)
                .addConverterFactory(GsonConverterFactory.create())
                .build()
            return retrofit.create(ApiService::class.java)
        }
    }
}

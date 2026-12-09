package com.busbooking.mobile.features.auth.data.remote

import com.busbooking.mobile.features.auth.data.model.AuthResponse
import com.busbooking.mobile.features.auth.data.model.LoginRequest
import com.busbooking.mobile.features.auth.data.model.RegisterRequest
import com.busbooking.mobile.features.auth.data.model.UserDto
import retrofit2.Response
import retrofit2.http.Body
import retrofit2.http.GET
import retrofit2.http.POST

/**
 * Retrofit contract for authentication endpoints.
 */
interface AuthApiService {

    @POST("auth/login")
    suspend fun login(@Body request: LoginRequest): Response<AuthResponse>

    @POST("auth/register")
    suspend fun register(@Body request: RegisterRequest): Response<AuthResponse>

    @GET("auth/profile")
    suspend fun getProfile(): Response<UserDto>

    @POST("auth/logout")
    suspend fun logout(): Response<Unit>
}

package com.busbooking.mobile.network

import com.busbooking.mobile.data.AuthSessionStore
import okhttp3.Interceptor
import okhttp3.Response

class AuthInterceptor : Interceptor {
    override fun intercept(chain: Interceptor.Chain): Response {
        val originalRequest = chain.request()
        val requestBuilder = originalRequest.newBuilder()
            .header("Accept", "application/json")
            .header("X-Client-Platform", "Android")

        val token = AuthSessionStore.session?.accessToken
        if (!token.isNullOrBlank() && originalRequest.header("Authorization") == null) {
            requestBuilder.header("Authorization", "Bearer $token")
        }

        val response = chain.proceed(requestBuilder.build())

        // If the server rejects the token as expired/invalid (401 Unauthorized), clear the stored session
        if (response.code() == 401 && token != null) {
            AuthSessionStore.clear()
        }

        return response
    }
}

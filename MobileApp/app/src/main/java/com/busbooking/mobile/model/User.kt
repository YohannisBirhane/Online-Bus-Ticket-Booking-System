package com.busbooking.mobile.model

import com.google.gson.annotations.SerializedName

/**
 * Data model representing a passenger user matching the database user table
 * and role table (role: passenger).
 * Profile image is optional during sign up and can be updated after login.
 */
data class User(
    @SerializedName("full_name")
    val fullName: String,

    @SerializedName("email")
    val email: String,

    @SerializedName("password")
    val password: String, // Will be hashed on the server side (SQL Server / Backend API)

    @SerializedName("phone_number")
    val phoneNumber: String,

    @SerializedName("gender")
    val gender: String,

    @SerializedName("role")
    val role: String = "passenger", // Restricted to passenger role as requested

    @SerializedName("profile_image")
    val profileImage: String? = null // Optional during signup, added after login
)

data class SignUpResponse(
    @SerializedName("success")
    val success: Boolean,

    @SerializedName("message")
    val message: String,

    @SerializedName("user_id")
    val userId: Int?
)

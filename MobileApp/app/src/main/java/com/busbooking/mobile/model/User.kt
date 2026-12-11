package com.busbooking.mobile.model

import com.google.gson.annotations.SerializedName

data class PassengerSignUpRequest(
    @SerializedName("full_name")
    val fullName: String,
    @SerializedName("email")
    val email: String,
    @SerializedName("password")
    val password: String,
    @SerializedName("phone_number")
    val phoneNumber: String
)

data class SignUpResponse(
    @SerializedName("success")
    val success: Boolean,
    @SerializedName("message")
    val message: String,
    @SerializedName("user_id")
    val userId: String?
)


data class LoginRequest(
    val email: String,
    val password: String,
    val roleName: String
)

data class LoginResponse(
    val success: Boolean,
    val message: String,
    val userId: String?,
    val fullName: String?,
    val roleName: String?
)

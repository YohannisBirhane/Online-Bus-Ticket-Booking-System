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
    @SerializedName("email")
    val email: String,
    @SerializedName("password")
    val password: String
)

data class LoginResponse(
    @SerializedName("success")
    val success: Boolean,
    @SerializedName("message")
    val message: String,
    @SerializedName(value = "accessToken", alternate = ["access_token", "token"])
    val accessToken: String? = null,
    @SerializedName("expiresAt")
    val expiresAt: String? = null,
    @SerializedName(value = "userId", alternate = ["user_id"])
    val userId: String? = null,
    @SerializedName(value = "fullName", alternate = ["full_name"])
    val fullName: String? = null,
    @SerializedName("email")
    val email: String? = null,
    @SerializedName(value = "phoneNumber", alternate = ["phone_number"])
    val phoneNumber: String? = null,
    @SerializedName(value = "role", alternate = ["role_name", "roleName"])
    val role: String? = null
) {
    val roleName: String? get() = role
}

data class ForgotPasswordRequest(
    @SerializedName("email")
    val email: String
)

data class ResetPasswordWithCodeRequest(
    @SerializedName("email")
    val email: String,
    @SerializedName("code")
    val code: String,
    @SerializedName("newPassword")
    val newPassword: String,
    @SerializedName("confirmNewPassword")
    val confirmNewPassword: String
)

data class BasicApiResponse(
    @SerializedName("success")
    val success: Boolean,
    @SerializedName("message")
    val message: String
)

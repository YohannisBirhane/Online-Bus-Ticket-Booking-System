package com.busbooking.mobile.model

import com.google.gson.annotations.SerializedName

data class UserProfile(
    @SerializedName("userId") val userId: String,
    @SerializedName("roleName") val roleName: String,
    @SerializedName("fullName") val fullName: String,
    @SerializedName("email") val email: String,
    @SerializedName("phoneNumber") val phoneNumber: String,
    @SerializedName("profileImage") val profileImage: String?,
    @SerializedName("driverAssignment") val driverAssignment: DriverAssignment? = null
)

data class UpdateUserProfileRequest(
    @SerializedName("fullName") val fullName: String,
    @SerializedName("email") val email: String,
    @SerializedName("phoneNumber") val phoneNumber: String,
    @SerializedName("profileImage") val profileImage: String?,
    @SerializedName("currentPassword") val currentPassword: String
)

data class ChangePasswordRequest(
    @SerializedName("currentPassword") val currentPassword: String,
    @SerializedName("newPassword") val newPassword: String
)
